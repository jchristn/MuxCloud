namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Security;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Passwords: the length policy, hashing, forgot and reset by email, change by the user, and administrative set and reset.
    /// Setting a password revokes the user's sessions.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class PasswordService
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly MuxCloudSettings _Settings;
        private readonly PasswordHasher _Hasher;
        private readonly IAccountNotifier _Notifier;
        private readonly AuditService _Audit;
        private readonly SessionService _Sessions;
        private readonly OneTimeTokenService _OneTimeTokens;
        private readonly AttemptLimiter _AnonymousLimiter;
        private readonly AnonymousEmailGuard _Guard;
        private readonly AdminNotificationService _Admins;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="settings">Settings.</param>
        /// <param name="notifier">Notifier.</param>
        /// <param name="audit">Audit service.</param>
        /// <param name="sessions">Session service, whose login failure count a reset clears.</param>
        /// <param name="oneTimeTokens">One-time token service.</param>
        /// <param name="anonymousLimiter">Per-IP limiter for unauthenticated requests, shared with <see cref="SignupService"/>.</param>
        /// <param name="guard">Anonymous email limits, shared with <see cref="SignupService"/>.</param>
        /// <param name="admins">Operator notifications.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public PasswordService(DatabaseDriverBase db, MuxCloudSettings settings, IAccountNotifier notifier, AuditService audit, SessionService sessions, OneTimeTokenService oneTimeTokens, AttemptLimiter anonymousLimiter, AnonymousEmailGuard guard, AdminNotificationService admins)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(notifier);
            ArgumentNullException.ThrowIfNull(audit);
            ArgumentNullException.ThrowIfNull(sessions);
            ArgumentNullException.ThrowIfNull(oneTimeTokens);
            ArgumentNullException.ThrowIfNull(anonymousLimiter);
            ArgumentNullException.ThrowIfNull(guard);
            ArgumentNullException.ThrowIfNull(admins);
            _Db = db;
            _Settings = settings;
            _Notifier = notifier;
            _Audit = audit;
            _Sessions = sessions;
            _OneTimeTokens = oneTimeTokens;
            _AnonymousLimiter = anonymousLimiter;
            _Guard = guard;
            _Admins = admins;
            _Hasher = new PasswordHasher { Iterations = settings.Auth.PasswordIterations };
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Validate a password against the length policy.
        /// </summary>
        /// <param name="password">Password.</param>
        /// <exception cref="MuxCloudException">400 when it is too short or too long.</exception>
        public void ValidatePassword(string? password)
        {
            int min = _Settings.Auth.MinimumPasswordLength;
            if (String.IsNullOrEmpty(password) || password.Length < min) throw InvalidInputException.ForField("password", "TooShort", "password must be at least " + min + " characters.", new Dictionary<string, string> { { "min", min.ToString(System.Globalization.CultureInfo.InvariantCulture) } });
            if (password.Length > 256) throw InvalidInputException.ForField("password", "TooLong", "password must be at most 256 characters.", new Dictionary<string, string> { { "max", "256" } });
        }

        /// <summary>
        /// Hash a password onto a user (hash, salt, algorithm, and iterations) without saving the user.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="password">Password, already validated.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public void ApplyPassword(User user, string password)
        {
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(password);
            _Hasher.Hash(password, out string hash, out string salt);
            user.PasswordHash = hash;
            user.PasswordSalt = salt;
            user.PasswordIterations = _Hasher.Iterations;
            user.PasswordAlgorithm = Constants.PasswordAlgorithm;
        }

        /// <summary>
        /// Email a password reset link. Reveals nothing about whether the address exists.
        /// </summary>
        /// <param name="email">Email.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">429 when rate limited.</exception>
        public async Task ForgotPasswordAsync(string? email, string sourceIp, CancellationToken token = default)
        {
            if (!_AnonymousLimiter.TryConsume("ip:" + (sourceIp ?? String.Empty), out int retry)) throw new RateLimitedException(retry);
            _Guard.RequireRecipient(email);
            User? user = await _Db.Users.ReadByEmailAsync(AccountInput.NormalizeEmail(email), token).ConfigureAwait(false);
            if (user == null || !user.Active) return;
            if (!_Guard.TryReserveSend(OneTimeTokenPurposeEnum.PasswordReset, out _)) return;
            await SendResetLinkAsync(user, token).ConfigureAwait(false);
            await _Audit.WriteAsync("auth.password.forgot", "success", user.TenantId, user.Id, "user", user.Id, sourceIp, null, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Set a new password with a reset token. Revokes every session.
        /// </summary>
        /// <param name="value">Reset token.</param>
        /// <param name="password">New password.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>User.</returns>
        /// <exception cref="MuxCloudException">400 InvalidToken or BadRequest.</exception>
        public async Task<User> ResetPasswordAsync(string? value, string? password, CancellationToken token = default)
        {
            ValidatePassword(password);
            OneTimeToken record = await _OneTimeTokens.ConsumeAsync(value, OneTimeTokenPurposeEnum.PasswordReset, token).ConfigureAwait(false);
            User user = await _Db.Users.ReadAsync(record.UserId, token).ConfigureAwait(false) ?? throw new InvalidTokenException("The reset link is invalid or has expired.");
            SignupService.RequireWithinDeadline(user, _Settings);
            await SetPasswordAsync(user, password!, null, true, token).ConfigureAwait(false);
            if (user.EmailVerifiedUtc == null)
            {
                user.EmailVerifiedUtc = DateTime.UtcNow;
                await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
                await _Admins.VerifiedAsync(user, token).ConfigureAwait(false);
            }

            _Sessions.ResetLoginFailures(user);
            await _Audit.WriteAsync("auth.password.reset", "success", user.TenantId, user.Id, "user", user.Id, null, null, token).ConfigureAwait(false);
            return user;
        }

        /// <summary>
        /// Change a password with the current one. Revokes every other session.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="currentPassword">Current password.</param>
        /// <param name="newPassword">New password.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">400, 401 InvalidCredentials.</exception>
        public async Task ChangePasswordAsync(AuthenticatedPrincipal principal, string? currentPassword, string? newPassword, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            ValidatePassword(newPassword);
            if (!PasswordHasher.Verify(currentPassword, principal.User.PasswordHash, principal.User.PasswordSalt, principal.User.PasswordIterations)) throw AuthenticationRequiredException.InvalidCredentials();
            await SetPasswordAsync(principal.User, newPassword!, principal.Session.Id, true, token).ConfigureAwait(false);
            await _Audit.WriteAsync("account.password.change", "success", principal.TenantId, principal.User.Id, "user", principal.User.Id, null, null, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Administrative password set. Sends no email. Revokes every session of the user except
        /// <paramref name="keepSessionId"/> (the administrator's own session when they set their own password).
        /// </summary>
        /// <param name="user">User whose password is set.</param>
        /// <param name="password">New password.</param>
        /// <param name="keepSessionId">Session to keep signed in, or null to revoke all.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">400 when the password does not meet the length policy.</exception>
        public async Task AdminSetPasswordAsync(User user, string? password, string? keepSessionId, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            ValidatePassword(password);
            await SetPasswordAsync(user, password!, keepSessionId, false, token).ConfigureAwait(false);
            _Sessions.ResetLoginFailures(user);
        }

        /// <summary>
        /// Administrative password reset: emails the user the standard reset link and changes nothing else.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">409 when the user is disabled.</exception>
        public async Task AdminSendPasswordResetAsync(User user, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            if (!user.Active) throw new ConflictException("The user is disabled. Enable the user before sending a reset link.");
            await SendResetLinkAsync(user, token).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private async Task SendResetLinkAsync(User user, CancellationToken token)
        {
            string value = await _OneTimeTokens.CreateAsync(user, OneTimeTokenPurposeEnum.PasswordReset, token).ConfigureAwait(false);
            await _Notifier.SendPasswordResetAsync(user, _Settings.Server.PublicUrl + "/reset?token=" + Uri.EscapeDataString(value), token).ConfigureAwait(false);
        }

        private async Task SetPasswordAsync(User user, string password, string? keepSessionId, bool notify, CancellationToken token)
        {
            ApplyPassword(user, password);
            await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
            await _Db.Sessions.RevokeAllForUserAsync(null, user.Id, keepSessionId, "password changed", DateTime.UtcNow, token).ConfigureAwait(false);
            if (notify) await _Notifier.SendPasswordChangedAsync(user, token).ConfigureAwait(false);
        }

        #endregion
    }
}
