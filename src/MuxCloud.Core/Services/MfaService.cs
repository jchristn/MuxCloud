namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Security.Cryptography;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Security;

    /// <summary>
    /// Opt-in TOTP MFA (RFC 6238) with single-use recovery codes. Enrolling and disabling need the password (step-up);
    /// a code is accepted once (the factor stores the last step used). Secrets are encrypted at rest; recovery codes are
    /// stored as SHA-256 hashes.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class MfaService
    {
        #region Public-Members

        /// <summary>
        /// Recovery codes issued per set.
        /// </summary>
        public const int RecoveryCodeCount = 10;

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly TokenProtector _Protector;
        private readonly AuditService _Audit;
        private const string _Issuer = "Mux Cloud";
        private const string _RecoveryAlphabet = "abcdefghjkmnpqrstuvwxyz23456789";

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="protector">Encrypts factor secrets.</param>
        /// <param name="audit">Audit service.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public MfaService(DatabaseDriverBase db, TokenProtector protector, AuditService audit)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(protector);
            ArgumentNullException.ThrowIfNull(audit);
            _Db = db;
            _Protector = protector;
            _Audit = audit;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// A user's MFA state.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>State.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public async Task<MfaStatus> StatusAsync(User user, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            MfaFactor? factor = await _Db.Mfa.ReadFactorAsync(user.Id, token).ConfigureAwait(false);
            return new MfaStatus
            {
                Enabled = user.MfaEnabled,
                Pending = factor != null && factor.ConfirmedUtc == null,
                RecoveryCodesRemaining = user.MfaEnabled ? await _Db.Mfa.CountUnusedRecoveryCodesAsync(user.Id, token).ConfigureAwait(false) : 0
            };
        }

        /// <summary>
        /// Start enrollment: check the password, store a new pending factor, and return its secret once. Starting again
        /// replaces a pending factor. Signing in keeps using the current factor until the new one is confirmed.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="password">Current password (step-up).</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Secret and otpauth URI.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        /// <exception cref="ConflictException">MFA is already on.</exception>
        /// <exception cref="AuthenticationRequiredException">The password is wrong.</exception>
        public async Task<MfaEnrollment> BeginEnrollAsync(User user, string? password, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            if (user.MfaEnabled) throw new ConflictException("MFA is already on. Turn it off first to enroll a new authenticator.");
            RequirePassword(user, password);
            string secret = Totp.NewSecret();
            await _Db.Mfa.ReplaceFactorAsync(new MfaFactor { UserId = user.Id, SecretEncrypted = _Protector.EncryptSecret(secret) }, token).ConfigureAwait(false);
            await _Audit.WriteAsync("mfa.enroll.begin", "success", user.TenantId, user.Id, "user", user.Id, sourceIp, null, token).ConfigureAwait(false);
            return new MfaEnrollment { Secret = secret, OtpauthUri = Totp.Uri(_Issuer, user.Email, secret) };
        }

        /// <summary>
        /// Confirm enrollment with a code from the authenticator, turn MFA on, and issue recovery codes (shown once).
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="code">Current six-digit code.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Recovery codes.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        /// <exception cref="InvalidInputException">No enrollment is pending, or the code is wrong.</exception>
        public async Task<RecoveryCodesResult> ConfirmAsync(User user, string? code, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            MfaFactor? factor = await _Db.Mfa.ReadFactorAsync(user.Id, token).ConfigureAwait(false);
            if (factor == null || factor.ConfirmedUtc != null || user.MfaEnabled) throw new InvalidInputException(ErrorCodes.InvalidMfaCode, "Start MFA enrollment first.") { Field = "code" };
            if (!await AcceptTotpAsync(factor, code, token).ConfigureAwait(false)) throw InvalidCode();
            factor.ConfirmedUtc = DateTime.UtcNow;
            await _Db.Mfa.UpdateFactorAsync(factor, token).ConfigureAwait(false);
            user.MfaEnabled = true;
            await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
            RecoveryCodesResult codes = await IssueRecoveryCodesAsync(user.Id, token).ConfigureAwait(false);
            await _Audit.WriteAsync("mfa.enable", "success", user.TenantId, user.Id, "user", user.Id, sourceIp, null, token).ConfigureAwait(false);
            return codes;
        }

        /// <summary>
        /// Replace the recovery codes, after a current code proves possession of the authenticator.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="code">Current six-digit code.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>New recovery codes.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        /// <exception cref="InvalidInputException">MFA is off, or the code is wrong.</exception>
        public async Task<RecoveryCodesResult> RegenerateRecoveryCodesAsync(User user, string? code, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            MfaFactor factor = await ConfirmedFactorAsync(user, token).ConfigureAwait(false);
            if (!await AcceptTotpAsync(factor, code, token).ConfigureAwait(false)) throw InvalidCode();
            RecoveryCodesResult codes = await IssueRecoveryCodesAsync(user.Id, token).ConfigureAwait(false);
            await _Audit.WriteAsync("mfa.recovery.regenerate", "success", user.TenantId, user.Id, "user", user.Id, sourceIp, null, token).ConfigureAwait(false);
            return codes;
        }

        /// <summary>
        /// Turn MFA off, with the password and a current code or recovery code.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="password">Current password.</param>
        /// <param name="code">Authenticator code or recovery code.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        /// <exception cref="AuthenticationRequiredException">The password is wrong.</exception>
        /// <exception cref="InvalidInputException">MFA is off, or the code is wrong.</exception>
        public async Task DisableAsync(User user, string? password, string? code, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            RequirePassword(user, password);
            if (!await VerifyAsync(user, code, token).ConfigureAwait(false)) throw InvalidCode();
            await ResetAsync(user, token).ConfigureAwait(false);
            await _Audit.WriteAsync("mfa.disable", "success", user.TenantId, user.Id, "user", user.Id, sourceIp, null, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Turn a user's MFA off without codes (a system administrator helping a user who lost their authenticator).
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public async Task ResetAsync(User user, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            await _Db.Mfa.DeleteForUserAsync(user.Id, token).ConfigureAwait(false);
            if (!user.MfaEnabled) return;
            user.MfaEnabled = false;
            await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Check a sign-in code: an authenticator code (once per time step) or an unused recovery code (once).
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="code">Code as entered.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when accepted.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public async Task<bool> VerifyAsync(User user, string? code, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            if (!user.MfaEnabled || String.IsNullOrWhiteSpace(code)) return false;
            MfaFactor? factor = await _Db.Mfa.ReadFactorAsync(user.Id, token).ConfigureAwait(false);
            if (factor == null || factor.ConfirmedUtc == null) return false;
            string trimmed = code.Trim();
            if (trimmed.Replace(" ", String.Empty, StringComparison.Ordinal).Length == Totp.Digits) return await AcceptTotpAsync(factor, trimmed, token).ConfigureAwait(false);
            return await _Db.Mfa.UseRecoveryCodeAsync(user.Id, SecretHash.Sha256Hex(NormalizeRecovery(trimmed)), DateTime.UtcNow, token).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private static void RequirePassword(User user, string? password)
        {
            if (String.IsNullOrEmpty(password) || !PasswordHasher.Verify(password, user.PasswordHash, user.PasswordSalt, user.PasswordIterations))
            {
                throw AuthenticationRequiredException.InvalidCredentials();
            }
        }

        private async Task<MfaFactor> ConfirmedFactorAsync(User user, CancellationToken token)
        {
            MfaFactor? factor = user.MfaEnabled ? await _Db.Mfa.ReadFactorAsync(user.Id, token).ConfigureAwait(false) : null;
            if (factor == null || factor.ConfirmedUtc == null) throw new InvalidInputException(ErrorCodes.InvalidMfaCode, "MFA is not on.") { Field = "code" };
            return factor;
        }

        private async Task<bool> AcceptTotpAsync(MfaFactor factor, string? code, CancellationToken token)
        {
            string? secret = _Protector.DecryptSecret(factor.SecretEncrypted);
            if (secret == null) return false;
            long step = Totp.Match(secret, code, DateTime.UtcNow);
            if (step < 0 || step <= factor.LastUsedStep) return false;
            if (!await _Db.Mfa.AdvanceStepAsync(factor.Id, step, token).ConfigureAwait(false)) return false;
            factor.LastUsedStep = step;
            return true;
        }

        private async Task<RecoveryCodesResult> IssueRecoveryCodesAsync(string userId, CancellationToken token)
        {
            RecoveryCodesResult result = new RecoveryCodesResult();
            List<MfaRecoveryCode> rows = new List<MfaRecoveryCode>();
            for (int i = 0; i < RecoveryCodeCount; i++)
            {
                string raw = RandomNumberGenerator.GetString(_RecoveryAlphabet, 10);
                result.RecoveryCodes.Add(raw.Substring(0, 5) + "-" + raw.Substring(5));
                rows.Add(new MfaRecoveryCode { UserId = userId, CodeHash = SecretHash.Sha256Hex(raw) });
            }

            await _Db.Mfa.ReplaceRecoveryCodesAsync(userId, rows, token).ConfigureAwait(false);
            return result;
        }

        private static InvalidInputException InvalidCode()
        {
            return new InvalidInputException(ErrorCodes.InvalidMfaCode, "The code is wrong or was already used.") { Field = "code" };
        }

        private static string NormalizeRecovery(string code)
        {
            return code.Replace("-", String.Empty, StringComparison.Ordinal).Replace(" ", String.Empty, StringComparison.Ordinal).ToLowerInvariant();
        }

        #endregion
    }
}
