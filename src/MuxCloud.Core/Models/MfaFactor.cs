namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// A user's TOTP authenticator. It counts once confirmed with a code.
    /// </summary>
    public class MfaFactor
    {
        #region Public-Members

        /// <summary>
        /// Factor identifier (prefix mfa_).
        /// </summary>
        public string Id { get; set; } = IdGenerator.NewId(Constants.MfaFactorPrefix);

        /// <summary>
        /// User.
        /// </summary>
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Factor kind; totp. Default totp.
        /// </summary>
        public string Kind { get; set; } = "totp";

        /// <summary>
        /// Shared secret (base32), AES-256-GCM encrypted.
        /// </summary>
        public string SecretEncrypted { get; set; } = String.Empty;

        /// <summary>
        /// When the user confirmed the factor with a code, or null while pending.
        /// </summary>
        public DateTime? ConfirmedUtc { get; set; } = null;

        /// <summary>
        /// Highest 30-second time step accepted, so a code cannot be used twice.
        /// </summary>
        public long LastUsedStep { get; set; } = 0;

        /// <summary>
        /// Whether the factor is in force.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Creation time, UTC.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Last update time, UTC.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
