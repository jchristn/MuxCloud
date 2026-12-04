namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Authorization;

    /// <summary>
    /// A validated caller: a user acting in one tenant through a session (or an API key credential, which carries a
    /// session that exists only for the request).
    /// </summary>
    public class AuthenticatedPrincipal
    {
        #region Public-Members

        /// <summary>
        /// User.
        /// </summary>
        public User User { get; set; } = new User();

        /// <summary>
        /// Session. For a credential caller this is a transient session whose identifier is the credential's.
        /// </summary>
        public AuthSession Session { get; set; } = new AuthSession();

        /// <summary>
        /// The caller's role and permissions in <see cref="TenantId"/>. Never null.
        /// </summary>
        public EffectivePermissions Access { get; set; } = new EffectivePermissions();

        /// <summary>
        /// API key credential the caller authenticated with, or null for a session.
        /// </summary>
        public Credential? Credential { get; set; } = null;

        /// <summary>
        /// Tenant the caller acts in: the session's tenant.
        /// </summary>
        public string TenantId
        {
            get { return Session.TenantId; }
        }

        /// <summary>
        /// Account the tenant bills to (entitlements and billing).
        /// </summary>
        public string AccountId
        {
            get { return String.IsNullOrEmpty(Access.TenantAccountId) ? User.AccountId : Access.TenantAccountId; }
        }

        /// <summary>
        /// The caller's role in the tenant.
        /// </summary>
        public string Role
        {
            get { return Access.Role; }
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether the caller holds a permission in the tenant.
        /// </summary>
        /// <param name="permission">Permission name.</param>
        /// <returns>True when allowed.</returns>
        public bool Has(string permission)
        {
            return Access.Has(permission);
        }

        #endregion
    }
}
