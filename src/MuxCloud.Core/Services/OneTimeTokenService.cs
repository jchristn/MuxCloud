namespace MuxCloud.Core.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Security;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Single-use tokens: email verification (valid 1 hour unless settings say otherwise), password reset (valid 1 hour), and the sign-in steps for
    /// tenant selection and MFA (valid 5 minutes each). Only the SHA-256 hash of a token is stored.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class OneTimeTokenService
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly SignupSettings _Signup;
        private static readonly TimeSpan _ResetLifetime = TimeSpan.FromHours(1);
        private static readonly TimeSpan _SignInStepLifetime = TimeSpan.FromMinutes(5);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="signup">Signup settings, whose unverified lifetime is the lifetime of verification tokens, or null for the defaults.</param>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public OneTimeTokenService(DatabaseDriverBase db, SignupSettings? signup = null)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
            _Signup = signup ?? new SignupSettings();
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create a token for a user. The lifetime follows the purpose.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="purpose">Purpose.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Token value to send to the user; it is not stored.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public async Task<string> CreateAsync(User user, OneTimeTokenPurposeEnum purpose, CancellationToken token = default)
        {
            return await CreateAsync(user, purpose, null, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Create a token that carries a tenant, for the sign-in steps (the tenant asked for at login, or empty).
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="purpose">Purpose.</param>
        /// <param name="tenantId">Tenant to record, or null for the user's personal tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Raw token value (only returned once).</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public async Task<string> CreateAsync(User user, OneTimeTokenPurposeEnum purpose, string? tenantId, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            string value = SecretHash.CreateToken(Prefix(purpose));
            OneTimeToken record = new OneTimeToken
            {
                TenantId = tenantId ?? user.TenantId,
                UserId = user.Id,
                Purpose = purpose,
                TokenHash = SecretHash.Sha256Hex(value),
                ExpiresUtc = DateTime.UtcNow + Lifetime(purpose)
            };
            await _Db.OneTimeTokens.CreateAsync(record, token).ConfigureAwait(false);
            return value;
        }

        /// <summary>
        /// Lifetime of a purpose's tokens.
        /// </summary>
        /// <param name="purpose">Purpose.</param>
        /// <returns>Lifetime.</returns>
        public TimeSpan Lifetime(OneTimeTokenPurposeEnum purpose)
        {
            if (purpose == OneTimeTokenPurposeEnum.EmailVerification) return TimeSpan.FromMinutes(_Signup.UnverifiedLifetimeMinutes);
            if (purpose == OneTimeTokenPurposeEnum.PasswordReset) return _ResetLifetime;
            return _SignInStepLifetime;
        }

        /// <summary>
        /// Read a token without using it up: it must exist, match the purpose, be unused, and be unexpired.
        /// </summary>
        /// <param name="value">Token value, or null.</param>
        /// <param name="purpose">Expected purpose.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Token record.</returns>
        /// <exception cref="MuxCloudException">400 InvalidToken when the token is missing, unknown, used, expired, or for another purpose.</exception>
        public async Task<OneTimeToken> PeekAsync(string? value, OneTimeTokenPurposeEnum purpose, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(value)) throw new InvalidTokenException(Message(purpose));
            OneTimeToken? record = await _Db.OneTimeTokens.ReadByHashAsync(SecretHash.Sha256Hex(value.Trim()), token).ConfigureAwait(false);
            if (record == null || record.Purpose != purpose || record.UsedUtc != null || record.ExpiresUtc <= DateTime.UtcNow) throw new InvalidTokenException(Message(purpose));
            return record;
        }

        /// <summary>
        /// Consume a token: it must exist, match the purpose, be unused, and be unexpired. It cannot be used again.
        /// </summary>
        /// <param name="value">Token value from the email, or null.</param>
        /// <param name="purpose">Expected purpose.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The consumed token record.</returns>
        /// <exception cref="MuxCloudException">400 InvalidToken when the token is missing, unknown, used, expired, or for another purpose.</exception>
        public async Task<OneTimeToken> ConsumeAsync(string? value, OneTimeTokenPurposeEnum purpose, CancellationToken token = default)
        {
            string message = Message(purpose);
            if (String.IsNullOrWhiteSpace(value)) throw new InvalidTokenException(message);
            OneTimeToken? record = await _Db.OneTimeTokens.ReadByHashAsync(SecretHash.Sha256Hex(value.Trim()), token).ConfigureAwait(false);
            if (record == null || record.Purpose != purpose || record.UsedUtc != null || record.ExpiresUtc <= DateTime.UtcNow) throw new InvalidTokenException(message);
            if (!await _Db.OneTimeTokens.MarkUsedAsync(record.Id, DateTime.UtcNow, token).ConfigureAwait(false)) throw new InvalidTokenException(message);
            return record;
        }

        #endregion

        #region Private-Methods

        private static string Prefix(OneTimeTokenPurposeEnum purpose)
        {
            if (purpose == OneTimeTokenPurposeEnum.EmailVerification) return Constants.EmailVerificationTokenPrefix;
            if (purpose == OneTimeTokenPurposeEnum.PasswordReset) return Constants.PasswordResetTokenPrefix;
            if (purpose == OneTimeTokenPurposeEnum.TenantSelection) return Constants.TenantSelectionTokenPrefix;
            return Constants.MfaChallengeTokenPrefix;
        }

        private static string Message(OneTimeTokenPurposeEnum purpose)
        {
            if (purpose == OneTimeTokenPurposeEnum.EmailVerification) return "The verification link is invalid or has expired.";
            if (purpose == OneTimeTokenPurposeEnum.PasswordReset) return "The reset link is invalid or has expired.";
            return "The sign-in step has expired. Sign in again.";
        }

        #endregion
    }
}
