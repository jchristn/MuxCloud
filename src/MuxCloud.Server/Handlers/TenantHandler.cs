namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// Tenants, members, and tenant invitations. The route wrapper has already checked the permission and that a
    /// /tenants/{id} route names the session's tenant.
    /// </summary>
    public class TenantHandler
    {
        #region Private-Members

        private const string _TenantPath = "/v3.0/api/tenants/{id}";
        private const string _MemberPath = "/v3.0/api/tenants/{id}/members/{userId}";
        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <exception cref="ArgumentNullException">server is null.</exception>
        public TenantHandler(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// GET /v3.0/api/tenants: the caller's tenants.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ListAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            PagedResult<UserTenant> page = await _Server.Tenants.ListMineAsync(principal.User, ListQueryParser.Parse(ctx, ListSorts.Tenants), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, page.Map(TenancyDtoMapper.ToDto)).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/tenants: create a team tenant owned by the caller.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task CreateAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            RenameRequest request = Api.ReadJson<RenameRequest>(ctx, rc);
            UserTenant tenant = await _Server.Tenants.CreateAsync(principal.User, request.Name, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 201, TenancyDtoMapper.ToDto(tenant)).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/tenants/{id}: the session's tenant.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task GetAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            await Api.SendJsonAsync(ctx, rc, 200, await CurrentAsync(principal, ctx.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        /// <summary>
        /// PUT /v3.0/api/tenants/{id}: rename the tenant.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task UpdateAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            RenameRequest request = Api.ReadJson<RenameRequest>(ctx, rc);
            await _Server.Tenants.RenameAsync(principal, request.Name, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            principal.Access = await _Server.Sessions.Authorization.GetAsync(principal.TenantId, principal.User.Id, ctx.Token).ConfigureAwait(false) ?? principal.Access;
            await Api.SendJsonAsync(ctx, rc, 200, await CurrentAsync(principal, ctx.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/tenants/{id}: delete the tenant (password confirmed).
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task DeleteAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            PasswordConfirmRequest request = Api.ReadJson<PasswordConfirmRequest>(ctx, rc);
            await _Server.Tenants.DeleteAsync(principal, request.Password, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/tenants/{id}/transfer: make another member the owner.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task TransferAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            TenantTransferRequest request = Api.ReadJson<TenantTransferRequest>(ctx, rc);
            await _Server.Tenants.TransferAsync(principal, request.UserId, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/tenants/{id}/leave: leave the tenant; the session ends.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task LeaveAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            await _Server.Tenants.LeaveAsync(principal, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/tenants/{id}/members.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task MembersAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            PagedResult<TenantMember> page = await _Server.Tenants.ListMembersAsync(principal, ListQueryParser.Parse(ctx, ListSorts.Members), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, page.Map(TenancyDtoMapper.ToDto)).ConfigureAwait(false);
        }

        /// <summary>
        /// PUT /v3.0/api/tenants/{id}/members/{userId}: change a member's role.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task UpdateMemberAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            MemberRoleRequest request = Api.ReadJson<MemberRoleRequest>(ctx, rc);
            string userId = Api.PathValue(ctx, _MemberPath, "userId");
            await _Server.Tenants.UpdateRoleAsync(principal, userId, request.Role, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, await MemberAsync(principal.TenantId, userId, ctx.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/tenants/{id}/members/{userId}: remove a member.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task RemoveMemberAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            await _Server.Tenants.RemoveMemberAsync(principal, Api.PathValue(ctx, _MemberPath, "userId"), rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/tenants/{id}/members/{userId}/permissions.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task MemberPermissionsAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            EffectivePermissions access = await _Server.Tenants.MemberPermissionsAsync(principal, Api.PathValue(ctx, _MemberPath + "/permissions", "userId"), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, TenancyDtoMapper.ToDto(access)).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/tenants/{id}/invitations.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task InvitationsAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            PagedResult<Invitation> page = await _Server.Invitations.ListAsync(principal, ListQueryParser.Parse(ctx, ListSorts.Invitations), ctx.Token).ConfigureAwait(false);
            Dictionary<string, string> senders = await _Server.Invitations.SenderEmailsAsync(page.Items, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, page.Map((Invitation i) => TenancyDtoMapper.ToDto(i, principal.Access.TenantName, senders.GetValueOrDefault(i.InvitedByUserId)))).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/tenants/{id}/invitations: invite by email.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task InviteAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            InvitationCreateRequest request = Api.ReadJson<InvitationCreateRequest>(ctx, rc);
            Invitation invitation = await _Server.Invitations.CreateAsync(principal, request.Email, request.Role, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 201, TenancyDtoMapper.ToDto(invitation, principal.Access.TenantName, principal.User.Email)).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/tenants/{id}/invitations/{invitationId}: revoke a pending invitation.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task RevokeInvitationAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            await _Server.Invitations.RevokeAsync(principal, Api.PathValue(ctx, _TenantPath + "/invitations/{invitationId}", "invitationId"), rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private async Task<TenantDto> CurrentAsync(AuthenticatedPrincipal principal, CancellationToken token)
        {
            TenantMembership? membership = await _Server.Database.Memberships.ReadAsync(principal.TenantId, principal.User.Id, token).ConfigureAwait(false);
            return TenancyDtoMapper.ToDto(principal.Access, membership?.CreatedUtc ?? DateTime.UtcNow);
        }

        private async Task<MemberDto> MemberAsync(string tenantId, string userId, CancellationToken token)
        {
            TenantMembership membership = await _Server.Database.Memberships.ReadAsync(tenantId, userId, token).ConfigureAwait(false) ?? throw new MuxCloud.Core.Exceptions.ResourceNotFoundException("Member");
            User? user = await _Server.Database.Users.ReadAsync(userId, token).ConfigureAwait(false);
            return TenancyDtoMapper.ToDto(new TenantMember { Membership = membership, Email = user?.Email ?? String.Empty, FirstName = user?.FirstName ?? String.Empty, LastName = user?.LastName ?? String.Empty });
        }

        #endregion
    }
}
