namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using WatsonWebserver;

    /// <summary>
    /// Tenants, members, and tenant invitations.
    /// </summary>
    public class TenantRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public TenantRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            TenantHandler h = new TenantHandler(Server);
            Add(app, RequestTypeEnum.TenantList, "Tenants", "List your tenants", h.ListAsync);
            Add(app, RequestTypeEnum.TenantCreate, "Tenants", "Create a team tenant", h.CreateAsync);
            Add(app, RequestTypeEnum.TenantRead, "Tenants", "Read the session's tenant", h.GetAsync);
            Add(app, RequestTypeEnum.TenantUpdate, "Tenants", "Rename the tenant", h.UpdateAsync);
            Add(app, RequestTypeEnum.TenantDelete, "Tenants", "Delete the tenant (password confirmed)", h.DeleteAsync, true);
            Add(app, RequestTypeEnum.TenantTransfer, "Tenants", "Transfer ownership", h.TransferAsync);
            Add(app, RequestTypeEnum.TenantLeave, "Tenants", "Leave the tenant", h.LeaveAsync);
            Add(app, RequestTypeEnum.MemberList, "Members", "List members", h.MembersAsync);
            Add(app, RequestTypeEnum.MemberUpdate, "Members", "Change a member's role", h.UpdateMemberAsync);
            Add(app, RequestTypeEnum.MemberRemove, "Members", "Remove a member", h.RemoveMemberAsync);
            Add(app, RequestTypeEnum.MemberPermissions, "Members", "A member's effective permissions", h.MemberPermissionsAsync);
            Add(app, RequestTypeEnum.InvitationList, "Invitations", "List the tenant's invitations", h.InvitationsAsync);
            Add(app, RequestTypeEnum.InvitationCreate, "Invitations", "Invite someone by email", h.InviteAsync);
            Add(app, RequestTypeEnum.InvitationRevoke, "Invitations", "Revoke a pending invitation", h.RevokeInvitationAsync);
        }

        #endregion
    }
}
