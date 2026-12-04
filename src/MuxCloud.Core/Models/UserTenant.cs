namespace MuxCloud.Core.Models
{
    using System;

    /// <summary>
    /// One of a user's tenants: the membership with the tenant's name and kind.
    /// </summary>
    public class UserTenant
    {
        #region Public-Members

        /// <summary>
        /// Membership.
        /// </summary>
        public TenantMembership Membership { get; set; } = new TenantMembership();

        /// <summary>
        /// Tenant display name.
        /// </summary>
        public string TenantName { get; set; } = String.Empty;

        /// <summary>
        /// Whether the tenant is the user's personal tenant.
        /// </summary>
        public bool IsPersonal { get; set; } = false;

        #endregion
    }
}
