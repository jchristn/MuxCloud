namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Protocol;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// Machine enrollment and management.
    /// </summary>
    public class MachineHandler
    {
        #region Private-Members

        private const string _ItemPath = "/v3.0/api/machines/{id}";
        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public MachineHandler(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// POST /v3.0/api/machines/enroll.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task EnrollAsync(HttpContextBase ctx, RequestContext rc)
        {
            EnrollRequest request = Api.ReadJson<EnrollRequest>(ctx, rc);
            EnrollResult result = await _Server.Machines.EnrollAsync(request, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 201, new EnrollResponse { MachineId = result.Machine.Id, MachineSecret = result.Secret, MachineName = result.Machine.Name, TenantId = result.Machine.TenantId, TenantName = result.TenantName }).ConfigureAwait(false);
            if (!result.Reenrolled) await _Server.Fanout.PublishMachineAsync(result.Machine.Id, "machine.updated").ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/machines/sign-out. Anonymous; the body carries a sign-out proof over the machine secret.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task SignOutAsync(HttpContextBase ctx, RequestContext rc)
        {
            MachineSignOutRequest request = Api.ReadJson<MachineSignOutRequest>(ctx, rc);
            await _Server.Machines.SignOutAsync(request, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/machines.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ListAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            ListQuery query = ListQueryParser.Parse(ctx, ListSorts.Machines);
            MachineFilter filter = new MachineFilter
            {
                NameContains = Api.Query(ctx, "name"),
                IncludeRevoked = ListQueryParser.Bool(ctx, "includeRevoked") ?? false,
                Online = ListQueryParser.Bool(ctx, "online"),
                OnlineIds = _Server.Registry.OnlineIdsForTenant(principal.TenantId)
            };
            PagedResult<Machine> page = await _Server.Machines.EnumerateForTenantAsync(principal, filter, query, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, page.Map((Machine m) => DtoMapper.ToDto(m, _Server.Registry.IsOnline(m.Id)))).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/machines/summary. Counts over all of the caller's machines, independent of paging.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task SummaryAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            MachineSummary summary = await _Server.Machines.SummaryForTenantAsync(principal, _Server.Registry.OnlineIdsForTenant(principal.TenantId), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, summary).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/machines/{id}.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task GetAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            Machine machine = await _Server.Machines.ReadForTenantAsync(principal, Api.PathValue(ctx, _ItemPath, "id"), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, DtoMapper.ToDto(machine, _Server.Registry.IsOnline(machine.Id))).ConfigureAwait(false);
        }

        /// <summary>
        /// PUT /v3.0/api/machines/{id}.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task RenameAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            RenameRequest request = Api.ReadJson<RenameRequest>(ctx, rc);
            Machine machine = await _Server.Machines.RenameAsync(principal, Api.PathValue(ctx, _ItemPath, "id"), request.Name, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, DtoMapper.ToDto(machine, _Server.Registry.IsOnline(machine.Id))).ConfigureAwait(false);
            await _Server.Fanout.PublishMachineAsync(machine.Id, "machine.updated").ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/machines/{id}/revoke.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task RevokeAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            Machine machine = await _Server.Machines.RevokeAsync(principal, Api.PathValue(ctx, "/v3.0/api/machines/{id}/revoke", "id"), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, DtoMapper.ToDto(machine, false)).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/machines/{id}.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task DeleteAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            await _Server.Machines.DeleteAsync(principal, Api.PathValue(ctx, _ItemPath, "id"), ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/machines/{id}/connections.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ConnectionsAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            Machine machine = await _Server.Machines.ReadForTenantAsync(principal, Api.PathValue(ctx, "/v3.0/api/machines/{id}/connections", "id"), ctx.Token).ConfigureAwait(false);
            PagedResult<MachineConnection> page = await _Server.Database.MachineConnections.EnumerateAsync(machine.TenantId, machine.Id, ListQueryParser.Parse(ctx, ListSorts.Connections), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, page.Map(DtoMapper.ToDto)).ConfigureAwait(false);
        }

        #endregion
    }
}
