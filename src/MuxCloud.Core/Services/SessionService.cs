namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Security;
    using MuxCloud.Core.Settings;
    using MuxCloud.Core.Telemetry;

    /// <summary>
    /// Sign in and sessions: credential checks with lockout, login (with MFA and tenant selection steps), tenant switching,
    /// refresh token rotation with reuse detection, access token and session validation, and session revocation. Every
    /// session is bound to one tenant, and validation requires an active membership in it. Owns the login failure limiter.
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

        /// <summary>
        /// Effective permissions of members, checked on every session validation.
        /// </summary>
        public AuthorizationService Authorization { get; }

        /// <summary>
        /// MFA enrollment and code checks.
        /// </summary>
        public MfaService Mfa { get; }

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly MuxCloudSettings _Settings;
        private readonly PasswordHasher _Hasher;
        private readonly TokenProtector _Protector;
        private readonly AuditService _Audit;
        private readonly AttemptLimiter _LoginLimiter;
        private readonly OneTimeTokenService _StepTokens;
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
            Authorization = new AuthorizationService(db, settings.Auth.StatusCacheSeconds);
            Mfa = new MfaService(db, protector, audit);
            _StepTokens = new OneTimeTokenService(db);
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
            if (!user.Active) throw new AccessDeniedException(ErrorCodes.AccountDisabled, "This account is disabled.");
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
        /// Sign in. With MFA on, the result is <see cref="LoginStatus.MfaRequired"/> and a challenge token; otherwise see
        /// <see cref="CompleteSignInAsync"/>.
        /// </summary>
        /// <param name="request">Login request.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="userAgent">Requester user agent.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Outcome.</returns>
        /// <exception cref="MuxCloudException">See <see cref="AuthenticateCredentialsAsync"/> and <see cref="CompleteSignInAsync"/>.</exception>
        public Task<LoginResult> LoginAsync(LoginRequest request, string sourceIp, string userAgent, CancellationToken token = default)
        {
            return MuxCloudTelemetry.TraceAsync("auth login", () => LoginCoreAsync(request, sourceIp, userAgent, token));
        }

        private async Task<LoginResult> LoginCoreAsync(LoginRequest request, string sourceIp, string userAgent, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            User user = await AuthenticateCredentialsAsync(request.Email, request.Password, sourceIp, "auth.login", token).ConfigureAwait(false);
            if (user.MfaEnabled)
            {
                string challenge = await _StepTokens.CreateAsync(user, OneTimeTokenPurposeEnum.MfaChallenge, request.TenantId ?? String.Empty, token).ConfigureAwait(false);
                await _Audit.WriteAsync("auth.login", "mfa_required", user.TenantId, user.Id, "user", user.Id, sourceIp, null, token).ConfigureAwait(false);
                return StepResult(user, LoginStatus.MfaRequired, challenge, OneTimeTokenPurposeEnum.MfaChallenge, new List<UserTenant>());
            }

            return await CompleteSignInAsync(user, request.TenantId, request.Client, request.DeviceName, sourceIp, userAgent, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Finish an MFA sign-in with an authenticator or recovery code. A wrong code counts toward the email's lockout and
        /// leaves the challenge usable until it expires; a right one uses it up.
        /// </summary>
        /// <param name="request">Challenge token, code, client, and device name.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="userAgent">Requester user agent.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Outcome, as <see cref="CompleteSignInAsync"/>.</returns>
        /// <exception cref="MuxCloudException">400 InvalidToken or InvalidMfaCode, 429 TooManyAttempts, and see <see cref="CompleteSignInAsync"/>.</exception>
        public async Task<LoginResult> LoginMfaAsync(LoginMfaRequest request, string sourceIp, string userAgent, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            OneTimeToken challenge = await _StepTokens.PeekAsync(request.MfaToken, OneTimeTokenPurposeEnum.MfaChallenge, token).ConfigureAwait(false);
            User user = await _Db.Users.ReadAsync(challenge.UserId, token).ConfigureAwait(false) ?? throw new InvalidTokenException("The sign-in step has expired. Sign in again.");
            string emailKey = "email:" + user.EmailNormalized;
            if (_LoginLimiter.IsLocked(emailKey, out int retry)) throw new RateLimitedException(retry);
            if (!await Mfa.VerifyAsync(user, request.Code, token).ConfigureAwait(false))
            {
                _LoginLimiter.RecordFailure(emailKey);
                await _Audit.WriteAsync("auth.login.mfa", "failure", user.TenantId, user.Id, "user", user.Id, sourceIp, "invalid code", token).ConfigureAwait(false);
                throw new InvalidInputException(ErrorCodes.InvalidMfaCode, "The code is wrong or was already used.") { Field = "code" };
            }

            await _StepTokens.ConsumeAsync(request.MfaToken, OneTimeTokenPurposeEnum.MfaChallenge, token).ConfigureAwait(false);
            _LoginLimiter.Reset(emailKey);
            if (!user.Active) throw new AccessDeniedException(ErrorCodes.AccountDisabled, "This account is disabled.");
            string? tenantId = String.IsNullOrEmpty(challenge.TenantId) ? null : challenge.TenantId;
            return await CompleteSignInAsync(user, tenantId, request.Client, request.DeviceName, sourceIp, userAgent, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Pick the tenant after a <see cref="LoginStatus.TenantSelectionRequired"/> sign-in. Uses the selection token up.
        /// </summary>
        /// <param name="selectionToken">Tenant selection token.</param>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="client">web or mobile.</param>
        /// <param name="deviceName">Device name, or null.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="userAgent">Requester user agent.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Authenticated outcome.</returns>
        /// <exception cref="MuxCloudException">400 InvalidToken or Required, 403 when the user is not an active member, 403 AccountDisabled.</exception>
        public async Task<LoginResult> SelectTenantAsync(string? selectionToken, string? tenantId, string? client, string? deviceName, string sourceIp, string userAgent, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(tenantId)) throw InvalidInputException.ForField("tenantId", "Required", "tenantId is required.");
            OneTimeToken record = await _StepTokens.ConsumeAsync(selectionToken, OneTimeTokenPurposeEnum.TenantSelection, token).ConfigureAwait(false);
            User user = await _Db.Users.ReadAsync(record.UserId, token).ConfigureAwait(false) ?? throw new InvalidTokenException("The sign-in step has expired. Sign in again.");
            if (!user.Active) throw new AccessDeniedException(ErrorCodes.AccountDisabled, "This account is disabled.");
            return await CompleteSignInAsync(user, tenantId, client, deviceName, sourceIp, userAgent, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Switch a signed-in caller to another of their tenants: issues a new session there (same client and device
        /// name) and revokes the current one.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="userAgent">Requester user agent.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Authenticated outcome in the new tenant.</returns>
        /// <exception cref="MuxCloudException">400 Required, 403 when the user is not an active member, 403 AccountDisabled.</exception>
        public async Task<LoginResult> SwitchTenantAsync(AuthenticatedPrincipal principal, string? tenantId, string sourceIp, string userAgent, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            if (String.IsNullOrWhiteSpace(tenantId)) throw InvalidInputException.ForField("tenantId", "Required", "tenantId is required.");
            LoginResult result = await CompleteSignInAsync(principal.User, tenantId, principal.Session.Client, principal.Session.DeviceName, sourceIp, userAgent, token).ConfigureAwait(false);
            await RevokeSessionAsync(principal.Session, "switched tenant", sourceIp, token).ConfigureAwait(false);
            return result;
        }

        /// <summary>
        /// Finish signing in a user whose password (and code) checked out: resolve the tenant and issue a session in it.
        /// With no tenant asked for, a user with one active tenant gets a session there and a user with several gets
        /// <see cref="LoginStatus.TenantSelectionRequired"/>, their tenants, and a selection token.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="tenantId">Tenant asked for, or null.</param>
        /// <param name="client">web or mobile.</param>
        /// <param name="deviceName">Device name, or null.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="userAgent">Requester user agent.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Outcome.</returns>
        /// <exception cref="MuxCloudException">403 Forbidden when the user is not an active member of the tenant asked for, 403 AccountDisabled when the user has no active tenant or the tenant's account is disabled.</exception>
        public async Task<LoginResult> CompleteSignInAsync(User user, string? tenantId, string? client, string? deviceName, string sourceIp, string userAgent, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            List<UserTenant> tenants = await _Db.Memberships.ListTenantsAsync(user.Id, token).ConfigureAwait(false);
            UserTenant? chosen;
            if (!String.IsNullOrWhiteSpace(tenantId))
            {
                chosen = tenants.FirstOrDefault(t => t.Membership.TenantId == tenantId);
                if (chosen == null)
                {
                    await _Audit.WriteAsync("auth.login", "denied", tenantId, user.Id, "tenant", tenantId, sourceIp, "not a member", token).ConfigureAwait(false);
                    throw new AccessDeniedException("You are not a member of this tenant.") { TenantId = tenantId, ResourceId = tenantId };
                }
            }
            else if (tenants.Count == 0)
            {
                throw new AccessDeniedException(ErrorCodes.AccountDisabled, "This account is disabled.");
            }
            else if (tenants.Count == 1)
            {
                chosen = tenants[0];
            }
            else
            {
                string selection = await _StepTokens.CreateAsync(user, OneTimeTokenPurposeEnum.TenantSelection, token).ConfigureAwait(false);
                return StepResult(user, LoginStatus.TenantSelectionRequired, selection, OneTimeTokenPurposeEnum.TenantSelection, tenants);
            }

            EffectivePermissions? access = await Authorization.GetAsync(chosen.Membership.TenantId, user.Id, token).ConfigureAwait(false);
            if (access == null || !await Status.IsActiveAsync(access.TenantId, access.TenantAccountId, token).ConfigureAwait(false)) throw new AccessDeniedException(ErrorCodes.AccountDisabled, "This account is disabled.");
            user.LastLoginUtc = DateTime.UtcNow;
            await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
            string kind = String.Equals(client, "mobile", StringComparison.OrdinalIgnoreCase) ? "mobile" : "web";
            LoginResult result = await IssueSessionAsync(user, access, kind, AccountInput.Limit(deviceName, 100, "deviceName"), sourceIp, userAgent, token).ConfigureAwait(false);
            result.Tenant = chosen;
            result.Tenants = tenants;
            await _Audit.WriteAsync("auth.login", "success", access.TenantId, user.Id, "session", result.Session.Id, sourceIp, kind, token).ConfigureAwait(false);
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
        public Task<LoginResult> RefreshAsync(string? refreshToken, string sourceIp, CancellationToken token = default)
        {
            return MuxCloudTelemetry.TraceAsync("auth refresh", () => RefreshCoreAsync(refreshToken, sourceIp, token));
        }

        private async Task<LoginResult> RefreshCoreAsync(string? refreshToken, string sourceIp, CancellationToken token)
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
            User? user = await _Db.Users.ReadAsync(session.UserId, token).ConfigureAwait(false);
            EffectivePermissions? access = await ActiveAccessAsync(user, session.TenantId, token).ConfigureAwait(false);
            if (user == null || access == null) throw AuthenticationRequiredException.InvalidToken("The session has ended. Sign in again.");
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
        /// Build the principal for a live session: the user must be active and an active member of the session's active
        /// tenant.
        /// </summary>
        /// <param name="session">Session, already checked to be live.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Principal, or null.</returns>
        /// <exception cref="ArgumentNullException">session is null.</exception>
        public async Task<AuthenticatedPrincipal?> PrincipalForAsync(AuthSession session, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(session);
            User? user = await _Db.Users.ReadAsync(session.UserId, token).ConfigureAwait(false);
            EffectivePermissions? access = await ActiveAccessAsync(user, session.TenantId, token).ConfigureAwait(false);
            if (user == null || access == null) return null;
            return new AuthenticatedPrincipal { User = user, Session = session, Access = access };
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
            if (session == null || session.RevokedUtc != null || !session.Active || session.UserId != payload.UserId || session.TenantId != payload.TenantId) return null;
            AuthenticatedPrincipal? principal = await PrincipalForAsync(session, token).ConfigureAwait(false);
            if (principal == null) return null;
            if (now - session.LastUsedUtc > _TouchInterval)
            {
                session.LastUsedUtc = now;
                await _Db.Sessions.TouchAsync(session.Id, now, token).ConfigureAwait(false);
            }

            return principal;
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
            if (session == null || session.RevokedUtc != null || !session.Active || session.UserId != userId || session.TenantId != tenantId || session.RefreshExpiresUtc <= DateTime.UtcNow) return null;
            return await PrincipalForAsync(session, token).ConfigureAwait(false);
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
            if (session == null || session.UserId != user.Id) throw new ResourceNotFoundException("Session");
            await RevokeSessionAsync(session, "revoked by user", null, token).ConfigureAwait(false);
        }

        /// <summary>
        /// A user's active sessions, in every tenant.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of sessions.</returns>
        public Task<PagedResult<AuthSession>> ListSessionsAsync(User user, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return _Db.Sessions.EnumerateActiveAsync(null, user.Id, DateTime.UtcNow, query, token);
        }

        #endregion

        #region Private-Methods

        private async Task<EffectivePermissions?> ActiveAccessAsync(User? user, string tenantId, CancellationToken token)
        {
            if (user == null || !user.Active) return null;
            EffectivePermissions? access = await Authorization.GetAsync(tenantId, user.Id, token).ConfigureAwait(false);
            if (access == null || !await Status.IsActiveAsync(access.TenantId, access.TenantAccountId, token).ConfigureAwait(false)) return null;
            return access;
        }

        private static LoginResult StepResult(User user, string status, string stepToken, OneTimeTokenPurposeEnum purpose, List<UserTenant> tenants)
        {
            return new LoginResult
            {
                Status = status,
                User = user,
                Tenants = tenants,
                StepToken = stepToken,
                StepTokenExpiresUtc = DateTime.UtcNow + OneTimeTokenService.Lifetime(purpose)
            };
        }

        private async Task<LoginResult> IssueSessionAsync(User user, EffectivePermissions access, string client, string deviceName, string sourceIp, string userAgent, CancellationToken token)
        {
            DateTime now = DateTime.UtcNow;
            string refresh = SecretHash.CreateToken(Constants.RefreshTokenPrefix);
            AuthSession session = new AuthSession
            {
                TenantId = access.TenantId,
                UserId = user.Id,
                AccountId = access.TenantAccountId,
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
                TenantId = session.TenantId,
                AccountId = session.AccountId,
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
