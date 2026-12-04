namespace MuxCloud.Core.Authorization
{
    using System.Collections.Generic;

    /// <summary>
    /// The built-in roles and what each allows. Remote access to a machine reaches its files and shell through tools, so
    /// relaying is conservative: members use only the machines they enrolled, and administrators and owners use any.
    /// Thread safety: immutable; safe to share.
    /// </summary>
    public static class BuiltInRoles
    {
        #region Public-Members

        /// <summary>
        /// Viewer permissions; every other tenant role includes them.
        /// </summary>
        public static readonly IReadOnlyList<string> ViewerPermissions = new List<string>
        {
            Permissions.TenantRead, Permissions.MembersRead, Permissions.MachinesRead, Permissions.BillingRead, Permissions.CredentialsOwn, Permissions.DevicesOwn
        };

        /// <summary>
        /// Every built-in role, most privileged tenant role first, then the system role.
        /// </summary>
        public static readonly IReadOnlyList<BuiltInRole> All = new List<BuiltInRole>
        {
            new BuiltInRole(RoleNames.Owner, "Owner", "Everything in the tenant, including billing, deleting it, and transferring ownership.", "tenant", Concat(ViewerPermissions, new List<string>
            {
                Permissions.MachinesEnroll, Permissions.MachinesRelayOwn, Permissions.MachinesManageOwn, Permissions.MachinesRelayAny, Permissions.MachinesManage,
                Permissions.MembersManage, Permissions.InvitationsManage, Permissions.TenantManage, Permissions.AuditRead, Permissions.RequestsRead,
                Permissions.TenantDelete, Permissions.TenantTransfer, Permissions.AuditDelete, Permissions.RequestsDelete, Permissions.BillingManage
            })),
            new BuiltInRole(RoleNames.Admin, "Administrator", "Manages members, invitations, and every machine; reads audit and request history.", "tenant", Concat(ViewerPermissions, new List<string>
            {
                Permissions.MachinesEnroll, Permissions.MachinesRelayOwn, Permissions.MachinesManageOwn, Permissions.MachinesRelayAny, Permissions.MachinesManage,
                Permissions.MembersManage, Permissions.InvitationsManage, Permissions.TenantManage, Permissions.AuditRead, Permissions.RequestsRead
            })),
            new BuiltInRole(RoleNames.Member, "Member", "Enrolls machines and uses and manages the ones they enrolled.", "tenant", Concat(ViewerPermissions, new List<string>
            {
                Permissions.MachinesEnroll, Permissions.MachinesRelayOwn, Permissions.MachinesManageOwn
            })),
            new BuiltInRole(RoleNames.Viewer, "Viewer", "Sees the tenant, its members, and its machines; uses none.", "tenant", ViewerPermissions),
            new BuiltInRole(RoleNames.System, "System operator", "Operates the service from the administration routes. Outside tenants.", "system", new List<string> { Permissions.SystemAdmin })
        };

        #endregion

        #region Private-Methods

        private static List<string> Concat(IReadOnlyList<string> first, IReadOnlyList<string> second)
        {
            List<string> result = new List<string>(first);
            result.AddRange(second);
            return result;
        }

        #endregion
    }
}
