namespace MuxCloud.Core.Authorization
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What one user may do in one tenant: their role and the permissions it allows after denies are applied.
    /// Thread safety: immutable after construction by <see cref="Services.AuthorizationService"/>.
    /// </summary>
    public class EffectivePermissions
    {
        #region Public-Members

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId { get; set; } = String.Empty;

        /// <summary>
        /// Tenant display name.
        /// </summary>
        public string TenantName { get; set; } = String.Empty;

        /// <summary>
        /// Account the tenant bills to.
        /// </summary>
        public string TenantAccountId { get; set; } = String.Empty;

        /// <summary>
        /// Whether the tenant is the user's personal tenant.
        /// </summary>
        public bool IsPersonal { get; set; } = false;

        /// <summary>
        /// User.
        /// </summary>
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Role in the tenant.
        /// </summary>
        public string Role { get; set; } = String.Empty;

        /// <summary>
        /// Allowed permissions, after denies. Never null.
        /// </summary>
        public HashSet<string> Allowed { get; set; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Explicitly denied permissions. Never null.
        /// </summary>
        public HashSet<string> Denied { get; set; } = new HashSet<string>(StringComparer.Ordinal);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether a permission is allowed.
        /// </summary>
        /// <param name="permission">Permission name.</param>
        /// <returns>True when allowed and not denied.</returns>
        public bool Has(string permission)
        {
            return !String.IsNullOrEmpty(permission) && Allowed.Contains(permission) && !Denied.Contains(permission);
        }

        #endregion
    }
}
