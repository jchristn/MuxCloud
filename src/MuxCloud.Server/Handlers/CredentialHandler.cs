namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// API key credentials: the caller's own in the session's tenant, and every credential for system administrators.
    /// </summary>
    public class CredentialHandler
    {
        #region Private-Members

        private const string _ItemPath = "/v3.0/api/account/credentials/{id}";
        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <exception cref="ArgumentNullException">server is null.</exception>
        public CredentialHandler(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// POST /v3.0/api/account/credentials: the secret key is in this response only.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task CreateAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            CredentialCreateRequest request = Api.ReadJson<CredentialCreateRequest>(ctx, rc);
            CredentialCreated created = await _Server.Credentials.CreateAsync(principal, request.Name, request.ExpiresUtc, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            string last4 = created.SecretKey.Substring(created.SecretKey.Length - 4);
            await Api.SendJsonAsync(ctx, rc, 201, new CredentialCreatedResponse { Credential = TenancyDtoMapper.ToDto(created.Credential, last4), SecretKey = created.SecretKey }).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/account/credentials.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ListAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            PagedResult<Credential> page = await _Server.Credentials.ListAsync(principal, ListQueryParser.Parse(ctx, ListSorts.Credentials), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, page.Map((Credential c) => TenancyDtoMapper.ToDto(c, _Server.Credentials.SecretLast4(c)))).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/account/credentials/{id}.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task GetAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            Credential credential = await _Server.Credentials.ReadAsync(principal, Api.PathValue(ctx, _ItemPath, "id"), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, TenancyDtoMapper.ToDto(credential, _Server.Credentials.SecretLast4(credential))).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/account/credentials/{id}: revoke.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task RevokeAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            Credential credential = await _Server.Credentials.ReadAsync(principal, Api.PathValue(ctx, _ItemPath, "id"), ctx.Token).ConfigureAwait(false);
            await _Server.Credentials.RevokeAsync(credential, principal.User.Id, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/admin/credentials: every tenant's credentials; filters tenantId, userId, includeRevoked.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task AdminListAsync(HttpContextBase ctx, RequestContext rc)
        {
            Api.RequireAdmin(rc);
            ListQuery query = ListQueryParser.Parse(ctx, ListSorts.Credentials);
            PagedResult<Credential> page = await _Server.Database.Credentials.EnumerateAsync(Api.Query(ctx, "tenantId"), Api.Query(ctx, "userId"), ListQueryParser.Bool(ctx, "includeRevoked") ?? false, query, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, page.Map((Credential c) => TenancyDtoMapper.ToDto(c, _Server.Credentials.SecretLast4(c)))).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/admin/credentials/{id}: revoke any credential.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task AdminRevokeAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal admin = Api.RequireAdmin(rc);
            Credential credential = await _Server.Database.Credentials.ReadAsync(Api.PathValue(ctx, "/v3.0/api/admin/credentials/{id}", "id"), ctx.Token).ConfigureAwait(false) ?? throw new ResourceNotFoundException("Credential");
            await _Server.Credentials.RevokeAsync(credential, admin.User.Id, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        #endregion
    }
}
