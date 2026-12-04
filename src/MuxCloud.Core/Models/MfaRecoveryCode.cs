namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// A single-use MFA recovery code, stored as a SHA-256 hash.
    /// </summary>
    public class MfaRecoveryCode
    {
        #region Public-Members

        /// <summary>
        /// Code identifier (prefix mrc_).
        /// </summary>
        public string Id { get; set; } = IdGenerator.NewId(Constants.RecoveryCodePrefix);

        /// <summary>
        /// User.
        /// </summary>
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// SHA-256 hex of the normalized code.
        /// </summary>
        public string CodeHash { get; set; } = String.Empty;

        /// <summary>
        /// When the code was used, or null.
        /// </summary>
        public DateTime? UsedUtc { get; set; } = null;

        /// <summary>
        /// Whether the code is still usable.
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
