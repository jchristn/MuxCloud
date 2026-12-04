namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Responses;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// The invitations inbox: pending invitations sent to the signed-in user's email, accepted or declined by id.
    /// </summary>
    public class InvitationHandler
    {
        #region Private-Members

        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <exception cref="ArgumentNullException">server is null.</exception>
        public InvitationHandler(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// GET /v3.0/api/invitations.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ListAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            PagedResult<Invitation> page = await _Server.Invitations.InboxAsync(principal.User, ListQueryParser.Parse(ctx, ListSorts.Invitations), ctx.Token).ConfigureAwait(false);
            Dictionary<string, string> names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Invitation invitation in page.Items)
            {
                if (names.ContainsKey(invitation.TenantId)) continue;
                Tenant? tenant = await _Server.Database.Tenants.ReadAsync(invitation.TenantId, ctx.Token).ConfigureAwait(false);
                names[invitation.TenantId] = tenant?.Name ?? String.Empty;
            }

            await Api.SendJsonAsync(ctx, rc, 200, page.Map((Invitation i) => TenancyDtoMapper.ToDto(i, names[i.TenantId]))).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/invitations/{id}/accept: join the tenant. Switch to it with POST /v3.0/api/auth/tenant.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task AcceptAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            UserTenant tenant = await _Server.Invitations.AcceptAsync(principal.User, Api.PathValue(ctx, "/v3.0/api/invitations/{id}/accept", "id"), rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, TenancyDtoMapper.ToDto(tenant)).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/invitations/{id}/decline.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task DeclineAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            await _Server.Invitations.DeclineAsync(principal.User, Api.PathValue(ctx, "/v3.0/api/invitations/{id}/decline", "id"), rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        #endregion
    }
}
