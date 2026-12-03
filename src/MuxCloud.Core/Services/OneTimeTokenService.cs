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

    /// <summary>
    /// Single-use email tokens: email verification (valid 48 hours) and password reset (valid 1 hour). Only the SHA-256 hash
    /// of a token is stored.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class OneTimeTokenService
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private static readonly TimeSpan _VerificationLifetime = TimeSpan.FromHours(48);
        private static readonly TimeSpan _ResetLifetime = TimeSpan.FromHours(1);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public OneTimeTokenService(DatabaseDriverBase db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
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
            ArgumentNullException.ThrowIfNull(user);
            bool verification = purpose == OneTimeTokenPurposeEnum.EmailVerification;
            string value = SecretHash.CreateToken(verification ? Constants.EmailVerificationTokenPrefix : Constants.PasswordResetTokenPrefix);
            OneTimeToken record = new OneTimeToken
            {
                TenantId = user.TenantId,
                UserId = user.Id,
                Purpose = purpose,
                TokenHash = SecretHash.Sha256Hex(value),
                ExpiresUtc = DateTime.UtcNow + (verification ? _VerificationLifetime : _ResetLifetime)
            };
            await _Db.OneTimeTokens.CreateAsync(record, token).ConfigureAwait(false);
            return value;
        }

        /// <summary>
        /// Consume a token: it must exist, match the purpose, be unused, and be unexpired. It cannot be used again.
        /// </summary>
        /// <param name="value">Token value from the email, or null.</param>
        /// <param name="purpose">Expected purpose.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The consumed token record.</returns>
        /// <exception cref="ApiException">400 InvalidToken when the token is missing, unknown, used, expired, or for another purpose.</exception>
        public async Task<OneTimeToken> ConsumeAsync(string? value, OneTimeTokenPurposeEnum purpose, CancellationToken token = default)
        {
            string message = purpose == OneTimeTokenPurposeEnum.EmailVerification ? "The verification link is invalid or has expired." : "The reset link is invalid or has expired.";
            if (String.IsNullOrWhiteSpace(value)) throw ApiException.InvalidToken(400, message);
            OneTimeToken? record = await _Db.OneTimeTokens.ReadByHashAsync(SecretHash.Sha256Hex(value.Trim()), token).ConfigureAwait(false);
            if (record == null || record.Purpose != purpose || record.UsedUtc != null || record.ExpiresUtc <= DateTime.UtcNow) throw ApiException.InvalidToken(400, message);
            if (!await _Db.OneTimeTokens.MarkUsedAsync(record.Id, DateTime.UtcNow, token).ConfigureAwait(false)) throw ApiException.InvalidToken(400, message);
            return record;
        }

        #endregion
    }
}
