namespace MuxCloud.Core.Authorization
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Names of the built-in roles.
    /// Thread safety: immutable; safe to share.
    /// </summary>
    public static class RoleNames
    {
        #region Public-Members

        /// <summary>
        /// Owner: everything in the tenant, including deleting it and transferring ownership.
        /// </summary>
        public const string Owner = "owner";

        /// <summary>
        /// Administrator: manages members, invitations, and every machine.
        /// </summary>
        public const string Admin = "admin";

        /// <summary>
        /// Member: enrolls machines and uses the ones they enrolled.
        /// </summary>
        public const string Member = "member";

        /// <summary>
        /// Viewer: sees the tenant and its machines, and uses none.
        /// </summary>
        public const string Viewer = "viewer";

        /// <summary>
        /// System operator, outside tenants. Granted to users with the administrator flag.
        /// </summary>
        public const string System = "system";

        /// <summary>
        /// The roles a membership may hold, most privileged first.
        /// </summary>
        public static readonly IReadOnlyList<string> TenantRoles = new List<string> { Owner, Admin, Member, Viewer };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether a name is a tenant role.
        /// </summary>
        /// <param name="role">Name, or null.</param>
        /// <returns>True for owner, admin, member, and viewer (case-sensitive).</returns>
        public static bool IsTenantRole(string? role)
        {
            if (role == null) return false;
            foreach (string name in TenantRoles)
            {
                if (String.Equals(name, role, StringComparison.Ordinal)) return true;
            }

            return false;
        }

        #endregion
    }
}
