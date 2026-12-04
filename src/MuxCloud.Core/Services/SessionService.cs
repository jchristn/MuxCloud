namespace MuxCloud.Core.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Security;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Sign in and sessions: credential checks with lockout, login, refresh token rotation with reuse detection, access token
    /// and session validation, and session revocation. Owns the login failure limiter.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class SessionService
    {
        #region Public-Members

        /// <summary>
        /// Tenant and account active flags checked on sign-in, refresh, and every session validation. Invalidate an entry
        /// after changing a tenant's or account's active flag.
        /// </summary>
        public ActiveStatusCache Status { get; }

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly MuxCloudSettings _Settings;
        private readonly PasswordHasher _Hasher;
        private readonly TokenProtector _Protector;
        private readonly AuditService _Audit;
        private readonly AttemptLimiter _LoginLimiter;
        private static readonly TimeSpan _TouchInterval = TimeSpan.FromMinutes(1);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="settings">Settings.</param>
        /// <param name="protector">Token protector.</param>
        /// <param name="audit">Audit service.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public SessionService(DatabaseDriverBase db, MuxCloudSettings settings, TokenProtector protector, AuditService audit)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(protector);
            ArgumentNullException.ThrowIfNull(audit);
            _Db = db;
            _Settings = settings;
            _Protector = protector;
            _Audit = audit;
            _Hasher = new PasswordHasher { Iterations = settings.Auth.PasswordIterations };
            Status = new ActiveStatusCache(db, settings.Auth.StatusCacheSeconds);
            _LoginLimiter = new AttemptLimiter(settings.Auth.MaxLoginFailures, TimeSpan.FromSeconds(settings.Auth.LoginFailureWindowSeconds), TimeSpan.FromSeconds(settings.Auth.LockoutSeconds));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Check an email and password, applying lockout. Used by login and machine enrollment.
        /// </summary>
        /// <param name="email">Email.</param>
        /// <param name="password">Password.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="eventType">Audit event type.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>User.</returns>
        /// <exception cref="MuxCloudException">400, 401 InvalidCredentials, 403 AccountDisabled or EmailNotVerified, 429 TooManyAttempts.</exception>
        public async Task<User> AuthenticateCredentialsAsync(string? email, string? password, string sourceIp, string eventType, CancellationToken token = default)
        {
            string normalized = AccountInput.NormalizeEmail(email);
            if (normalized.Length == 0 || String.IsNullOrEmpty(password)) throw new InvalidInputException("email and password are required.") { DetailCode = "Required" };
            string emailKey = "email:" + normalized;
            if (_LoginLimiter.IsLocked(emailKey, out int retry)) throw new RateLimitedException(retry);
            User? user = await _Db.Users.ReadByEmailAsync(normalized, token).ConfigureAwait(false);
            if (user == null || !PasswordHasher.Verify(password, user.PasswordHash, user.PasswordSalt, user.PasswordIterations))
            {
                _LoginLimiter.RecordFailure(emailKey);
                await _Audit.WriteAsync(eventType, "failure", user?.TenantId, user?.Id, "user", user?.Id, sourceIp, "invalid credentials", token).ConfigureAwait(false);
                throw AuthenticationRequiredException.InvalidCredentials();
            }

            _LoginLimiter.Reset(emailKey);
            if (!user.Active || !await Status.IsActiveAsync(user.TenantId, user.AccountId, token).ConfigureAwait(false)) throw new AccessDeniedException(ErrorCodes.AccountDisabled, "This account is disabled.");
            if (_Settings.Auth.RequireEmailVerification && user.EmailVerifiedUtc == null) throw new AccessDeniedException(ErrorCodes.EmailNotVerified, "Verify your email address before signing in.");
            if (user.PasswordIterations != _Hasher.Iterations || user.PasswordAlgorithm != Constants.PasswordAlgorithm)
            {
                _Hasher.Hash(password!, out string hash, out string salt);
                user.PasswordHash = hash;
                user.PasswordSalt = salt;
                user.PasswordIterations = _Hasher.Iterations;
                user.PasswordAlgorithm = Constants.PasswordAlgorithm;
                await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
            }

            return user;
        }

        /// <summary>
        /// Clear the login failure count for a user, after a password reset or an administrative password set.
        /// </summary>
        /// <param name="user">User.</param>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public void ResetLoginFailures(User user)
        {
            ArgumentNullException.ThrowIfNull(user);
            _LoginLimiter.Reset("email:" + user.EmailNormalized);
        }

        /// <summary>
        /// Sign in and create a session.
        /// </summary>
        /// <param name="request">Login request.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="userAgent">Requester user agent.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tokens and session.</returns>
        /// <exception cref="MuxCloudException">See <see cref="AuthenticateCredentialsAsync"/>.</exception>
        public async Task<LoginResult> LoginAsync(LoginRequest request, string sourceIp, string userAgent, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            User user = await AuthenticateCredentialsAsync(request.Email, request.Password, sourceIp, "auth.login", token).ConfigureAwait(false);
            user.LastLoginUtc = DateTime.UtcNow;
            await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
            string client = String.Equals(request.Client, "mobile", StringComparison.OrdinalIgnoreCase) ? "mobile" : "web";
            LoginResult result = await IssueSessionAsync(user, client, AccountInput.Limit(request.DeviceName, 100, "deviceName"), sourceIp, userAgent, token).ConfigureAwait(false);
            await _Audit.WriteAsync("auth.login", "success", user.TenantId, user.Id, "session", result.Session.Id, sourceIp, client, token).ConfigureAwait(false);
            return result;
        }

        /// <summary>
        /// Rotate a refresh token. Presenting an already-used refresh token revokes its session.
        /// </summary>
        /// <param name="refreshToken">Refresh token.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>New tokens.</returns>
        /// <exception cref="MuxCloudException">401 InvalidToken.</exception>
        public async Task<LoginResult> RefreshAsync(string? refreshToken, string sourceIp, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(refreshToken)) throw AuthenticationRequiredException.InvalidToken("A refresh token is required.");
            string hash = SecretHash.Sha256Hex(refreshToken);
            DateTime now = DateTime.UtcNow;
            AuthSession? session = await _Db.Sessions.ReadByRefreshHashAsync(hash, token).ConfigureAwait(false);
            if (session == null)
            {
                AuthSession? reused = await _Db.Sessions.ReadByPreviousRefreshHashAsync(hash, token).ConfigureAwait(false);
                if (reused != null && reused.RevokedUtc == null)
                {
                    reused.RevokedUtc = now;
                    reused.Active = false;
                    reused.RevocationReason = "refresh token reuse";
                    await _Db.Sessions.UpdateAsync(reused, token).ConfigureAwait(false);
                    await _Audit.WriteAsync("auth.refresh", "denied", reused.TenantId, reused.UserId, "session", reused.Id, sourceIp, "refresh token reuse; session revoked", token).ConfigureAwait(false);
                }

                throw AuthenticationRequiredException.InvalidToken("The refresh token is invalid.");
            }

            if (session.RevokedUtc != null || !session.Active || session.RefreshExpiresUtc <= now) throw AuthenticationRequiredException.InvalidToken("The session has ended. Sign in again.");
            User? user = await _Db.Users.ReadAsync(session.TenantId, session.UserId, token).ConfigureAwait(false);
            if (user == null || !user.Active || !await Status.IsActiveAsync(user.TenantId, user.AccountId, token).ConfigureAwait(false)) throw AuthenticationRequiredException.InvalidToken("The session has ended. Sign in again.");
            string newRefresh = SecretHash.CreateToken(Constants.RefreshTokenPrefix);
            session.PreviousRefreshTokenHash = session.RefreshTokenHash;
            session.RefreshTokenHash = SecretHash.Sha256Hex(newRefresh);
            session.RefreshExpiresUtc = RefreshExpiry(user, now);
            session.AccessExpiresUtc = AccessExpiry(user, session, now);
            session.LastUsedUtc = now;
            await _Db.Sessions.UpdateAsync(session, token).ConfigureAwait(false);
            await _Audit.WriteAsync("auth.refresh", "success", session.TenantId, session.UserId, "session", session.Id, sourceIp, null, token).ConfigureAwait(false);
            return BuildResult(user, session, newRefresh);
        }

        /// <summary>
        /// Validate an access token.
        /// </summary>
        /// <param name="accessToken">Access token.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Principal, or null when the token is invalid, expired, or its session or user is no longer active.</returns>
        public async Task<AuthenticatedPrincipal?> ValidateAccessTokenAsync(string? accessToken, CancellationToken token = default)
        {
            AccessTokenPayload? payload = _Protector.UnprotectAccessToken(accessToken);
            DateTime now = DateTime.UtcNow;
            if (payload == null || payload.ExpiresUtc <= now) return null;
            AuthSession? session = await _Db.Sessions.ReadAsync(payload.SessionId, token).ConfigureAwait(false);
            if (session == null || session.RevokedUtc != null || !session.Active || session.UserId != payload.UserId) return null;
            User? user = await _Db.Users.ReadAsync(payload.TenantId, payload.UserId, token).ConfigureAwait(false);
            if (user == null || !user.Active || !await Status.IsActiveAsync(user.TenantId, user.AccountId, token).ConfigureAwait(false)) return null;
            if (now - session.LastUsedUtc > _TouchInterval)
            {
                session.LastUsedUtc = now;
                await _Db.Sessions.TouchAsync(session.Id, now, token).ConfigureAwait(false);
            }

            return new AuthenticatedPrincipal { User = user, Session = session };
        }

        /// <summary>
        /// Re-validate a session by identifier (WebSocket tickets).
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="userId">User.</param>
        /// <param name="sessionId">Session.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Principal, or null when the session or user is no longer active.</returns>
        public async Task<AuthenticatedPrincipal?> ValidateSessionAsync(string tenantId, string userId, string sessionId, CancellationToken token = default)
        {
            AuthSession? session = await _Db.Sessions.ReadAsync(sessionId, token).ConfigureAwait(false);
            if (session == null || session.RevokedUtc != null || !session.Active || session.UserId != userId || session.RefreshExpiresUtc <= DateTime.UtcNow) return null;
            User? user = await _Db.Users.ReadAsync(tenantId, userId, token).ConfigureAwait(false);
            if (user == null || !user.Active || !await Status.IsActiveAsync(user.TenantId, user.AccountId, token).ConfigureAwait(false)) return null;
            return new AuthenticatedPrincipal { User = user, Session = session };
        }

        /// <summary>
        /// Revoke a session and audit it (session.revoke, with the reason).
        /// </summary>
        /// <param name="session">Session.</param>
        /// <param name="reason">Reason, for example "signed out".</param>
        /// <param name="sourceIp">Requester IP, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">session is null.</exception>
        public async Task RevokeSessionAsync(AuthSession session, string reason, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(session);
            if (session.RevokedUtc != null) return;
            session.RevokedUtc = DateTime.UtcNow;
            session.Active = false;
            session.RevocationReason = reason ?? String.Empty;
            await _Db.Sessions.UpdateAsync(session, token).ConfigureAwait(false);
            await _Audit.WriteAsync("session.revoke", "success", session.TenantId, session.UserId, "session", session.Id, sourceIp, session.RevocationReason, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Revoke one of a user's sessions by identifier.
        /// </summary>
        /// <param name="user">Owner.</param>
        /// <param name="sessionId">Session.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">404 when the session is not the user's.</exception>
        public async Task RevokeSessionAsync(User user, string sessionId, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            AuthSession? session = await _Db.Sessions.ReadAsync(sessionId, token).ConfigureAwait(false);
            if (session == null || session.UserId != user.Id || session.TenantId != user.TenantId) throw new ResourceNotFoundException("Session");
            await RevokeSessionAsync(session, "revoked by user", null, token).ConfigureAwait(false);
        }

        /// <summary>
        /// A user's active sessions.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of sessions.</returns>
        public Task<PagedResult<AuthSession>> ListSessionsAsync(User user, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return _Db.Sessions.EnumerateActiveAsync(user.TenantId, user.Id, DateTime.UtcNow, query, token);
        }

        #endregion

        #region Private-Methods

        private async Task<LoginResult> IssueSessionAsync(User user, string client, string deviceName, string sourceIp, string userAgent, CancellationToken token)
        {
            DateTime now = DateTime.UtcNow;
            string refresh = SecretHash.CreateToken(Constants.RefreshTokenPrefix);
            AuthSession session = new AuthSession
            {
                TenantId = user.TenantId,
                UserId = user.Id,
                AccountId = user.AccountId,
                PrincipalType = user.IsAdmin ? "Administrator" : "User",
                AuthScheme = client == "mobile" ? "Bearer" : "Cookie",
                Client = client,
                DeviceName = deviceName,
                SourceIp = AccountInput.Truncate(sourceIp, 64),
                UserAgent = AccountInput.Truncate(userAgent, 500),
                RefreshTokenHash = SecretHash.Sha256Hex(refresh),
                RefreshExpiresUtc = RefreshExpiry(user, now),
                LastUsedUtc = now,
                CreatedUtc = now,
                LastUpdateUtc = now
            };
            session.AccessExpiresUtc = AccessExpiry(user, session, now);
            await _Db.Sessions.CreateAsync(session, token).ConfigureAwait(false);
            return BuildResult(user, session, refresh);
        }

        private LoginResult BuildResult(User user, AuthSession session, string refresh)
        {
            DateTime now = DateTime.UtcNow;
            DateTime accessExpires = session.AccessExpiresUtc;
            AccessTokenPayload payload = new AccessTokenPayload
            {
                SessionId = session.Id,
                UserId = user.Id,
                TenantId = user.TenantId,
                AccountId = user.AccountId,
                IssuedUtc = now,
                ExpiresUtc = accessExpires,
                Nonce = SecretHash.CreateToken(String.Empty, 16)
            };
            return new LoginResult
            {
                User = user,
                Session = session,
                AccessToken = _Protector.ProtectAccessToken(payload),
                AccessTokenExpiresUtc = accessExpires,
                RefreshToken = refresh,
                RefreshTokenExpiresUtc = session.RefreshExpiresUtc
            };
        }

        // System administrators get shorter access tokens and sessions (AUTH-5).
        private DateTime RefreshExpiry(User user, DateTime now)
        {
            return user.IsAdmin ? now.AddHours(_Settings.Auth.AdminSessionHours) : now.AddDays(_Settings.Auth.RefreshTokenDays);
        }

        private DateTime AccessExpiry(User user, AuthSession session, DateTime now)
        {
            DateTime expires = now.AddMinutes(user.IsAdmin ? _Settings.Auth.AdminAccessTokenMinutes : _Settings.Auth.AccessTokenMinutes);
            return expires > session.RefreshExpiresUtc ? session.RefreshExpiresUtc : expires;
        }

        #endregion
    }
}
