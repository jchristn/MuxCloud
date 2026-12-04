namespace MuxCloud.Core.Authorization
{
    using System.Collections.Generic;

    /// <summary>
    /// Every permission name. Routes, events, and tunnel messages name the permission they need in the operation scope
    /// map; roles grant them. Seeded into the permissions table at startup.
    /// Thread safety: immutable; safe to share.
    /// </summary>
    public static class Permissions
    {
        #region Public-Members

        /// <summary>
        /// See the tenant: its name, kind, and your role.
        /// </summary>
        public const string TenantRead = "tenant.read";

        /// <summary>
        /// Rename the tenant.
        /// </summary>
        public const string TenantManage = "tenant.manage";

        /// <summary>
        /// Delete the tenant and everything in it.
        /// </summary>
        public const string TenantDelete = "tenant.delete";

        /// <summary>
        /// Give ownership of the tenant to another member.
        /// </summary>
        public const string TenantTransfer = "tenant.transfer";

        /// <summary>
        /// List members and their roles.
        /// </summary>
        public const string MembersRead = "members.read";

        /// <summary>
        /// Change members' roles and remove members.
        /// </summary>
        public const string MembersManage = "members.manage";

        /// <summary>
        /// Invite people and revoke pending invitations.
        /// </summary>
        public const string InvitationsManage = "invitations.manage";

        /// <summary>
        /// See the tenant's machines and their status.
        /// </summary>
        public const string MachinesRead = "machines.read";

        /// <summary>
        /// Enroll machines into the tenant.
        /// </summary>
        public const string MachinesEnroll = "machines.enroll";

        /// <summary>
        /// Use (relay to) the machines you enrolled.
        /// </summary>
        public const string MachinesRelayOwn = "machines.relay.own";

        /// <summary>
        /// Use (relay to) any machine in the tenant.
        /// </summary>
        public const string MachinesRelayAny = "machines.relay.any";

        /// <summary>
        /// Rename, revoke, and delete the machines you enrolled.
        /// </summary>
        public const string MachinesManageOwn = "machines.manage.own";

        /// <summary>
        /// Rename, revoke, and delete any machine in the tenant.
        /// </summary>
        public const string MachinesManage = "machines.manage";

        /// <summary>
        /// Read the tenant's audit records.
        /// </summary>
        public const string AuditRead = "audit.read";

        /// <summary>
        /// Delete the tenant's audit records.
        /// </summary>
        public const string AuditDelete = "audit.delete";

        /// <summary>
        /// Read the tenant's request history.
        /// </summary>
        public const string RequestsRead = "requests.read";

        /// <summary>
        /// Delete the tenant's request history.
        /// </summary>
        public const string RequestsDelete = "requests.delete";

        /// <summary>
        /// See the tenant's plan, subscription, and entitlements.
        /// </summary>
        public const string BillingRead = "billing.read";

        /// <summary>
        /// Start checkout and open the billing portal for the tenant.
        /// </summary>
        public const string BillingManage = "billing.manage";

        /// <summary>
        /// Create, list, and revoke your own API key credentials in the tenant.
        /// </summary>
        public const string CredentialsOwn = "credentials.own";

        /// <summary>
        /// Register and remove your own push devices in the tenant.
        /// </summary>
        public const string DevicesOwn = "devices.own";

        /// <summary>
        /// Operate the service: every /admin route. Held only by the system role, outside tenants.
        /// </summary>
        public const string SystemAdmin = "system.admin";

        /// <summary>
        /// Every permission with its description, in documentation order.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, string> Descriptions = new Dictionary<string, string>
        {
            { TenantRead, "See the tenant: its name, kind, and your role." },
            { TenantManage, "Rename the tenant." },
            { TenantDelete, "Delete the tenant and everything in it." },
            { TenantTransfer, "Give ownership of the tenant to another member." },
            { MembersRead, "List members and their roles." },
            { MembersManage, "Change members' roles and remove members." },
            { InvitationsManage, "Invite people and revoke pending invitations." },
            { MachinesRead, "See the tenant's machines and their status." },
            { MachinesEnroll, "Enroll machines into the tenant." },
            { MachinesRelayOwn, "Use the machines you enrolled." },
            { MachinesRelayAny, "Use any machine in the tenant." },
            { MachinesManageOwn, "Rename, revoke, and delete the machines you enrolled." },
            { MachinesManage, "Rename, revoke, and delete any machine in the tenant." },
            { AuditRead, "Read the tenant's audit records." },
            { AuditDelete, "Delete the tenant's audit records." },
            { RequestsRead, "Read the tenant's request history." },
            { RequestsDelete, "Delete the tenant's request history." },
            { BillingRead, "See the tenant's plan, subscription, and entitlements." },
            { BillingManage, "Start checkout and open the billing portal for the tenant." },
            { CredentialsOwn, "Create, list, and revoke your own API keys in the tenant." },
            { DevicesOwn, "Register and remove your own push devices in the tenant." },
            { SystemAdmin, "Operate the service: every administration route." }
        };

        #endregion
    }
}
