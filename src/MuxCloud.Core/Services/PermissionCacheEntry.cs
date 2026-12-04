namespace MuxCloud.Core.Services
{
    using System;
    using MuxCloud.Core.Authorization;

    /// <summary>
    /// A cached effective-permission lookup.
    /// </summary>
    public class PermissionCacheEntry
    {
        #region Public-Members

        /// <summary>
        /// Effective permissions, or null when the user is not an active member of an active tenant.
        /// </summary>
        public EffectivePermissions? Value { get; set; } = null;

        /// <summary>
        /// When the entry stops being used.
        /// </summary>
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
