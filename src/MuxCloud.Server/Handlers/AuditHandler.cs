namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Responses;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// The audit store over REST, tenant-scoped (<see cref="TenantScope"/>): members with audit.read read the session's
    /// tenant's records and members with audit.delete (owners) delete them; system administrators reach every tenant (or
    /// one, with tenantId), audited as authz.bypass.
    /// </summary>
    public class AuditHandler
    {
        #region Private-Members

        private const string _ItemPath = "/v3.0/api/audit/{id}";
        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public AuditHandler(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// GET /v3.0/api/audit: a page of records, newest first by default, filtered and sorted per the list convention.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ListAsync(HttpContextBase ctx, RequestContext rc)
        {
            ListQuery query = ListQueryParser.Parse(ctx, ListSorts.Audit);
            AuditFilter filter = await FilterAsync(ctx, rc).ConfigureAwait(false);
            PagedResult<AuditRecord> page = await _Server.Audit.EnumerateAsync(filter, query, ctx.Token).ConfigureAwait(false);
            Dictionary<string, string> principals = await PrincipalsAsync(rc, page.Items, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, page.Map((AuditRecord r) => DtoMapper.ToDto(r, Principal(r, principals)))).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/audit/{id}.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task GetAsync(HttpContextBase ctx, RequestContext rc)
        {
            string? tenantId = await TenantScope.ResolveAsync(_Server, rc, null, ctx.Token).ConfigureAwait(false);
            AuditRecord record = await _Server.Audit.ReadAsync(tenantId, Api.PathValue(ctx, _ItemPath, "id"), ctx.Token).ConfigureAwait(false) ?? throw new ResourceNotFoundException("Audit record");
            Dictionary<string, string> principals = await PrincipalsAsync(rc, new List<AuditRecord> { record }, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, DtoMapper.ToDto(record, Principal(record, principals))).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/audit/{id}: audit.delete.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task DeleteAsync(HttpContextBase ctx, RequestContext rc)
        {
            string? tenantId = await TenantScope.ResolveAsync(_Server, rc, Api.Query(ctx, "tenantId"), ctx.Token).ConfigureAwait(false);
            if (!await _Server.Audit.DeleteAsync(tenantId, Api.PathValue(ctx, _ItemPath, "id"), ctx.Token).ConfigureAwait(false)) throw new ResourceNotFoundException("Audit record");
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/audit: delete every record matching the filter; audit.delete, and at least one filter is
        /// required.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task DeleteByFilterAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuditFilter filter = await FilterAsync(ctx, rc).ConfigureAwait(false);
            bool any = Api.Query(ctx, "tenantId") != null || filter.EventType != null || filter.Result != null || filter.UserId != null || filter.SourceIp != null || filter.FromUtc.HasValue || filter.ToUtc.HasValue;
            if (!any) throw new InvalidInputException("Give at least one filter: tenantId, eventType, result, userId, sourceIp, fromUtc, or toUtc.");
            int deleted = await _Server.Audit.DeleteByFilterAsync(filter, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, new DeletedCountResponse { DeletedCount = deleted }).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private async Task<AuditFilter> FilterAsync(HttpContextBase ctx, RequestContext rc)
        {
            return new AuditFilter
            {
                TenantId = await TenantScope.ResolveAsync(_Server, rc, Api.Query(ctx, "tenantId"), ctx.Token).ConfigureAwait(false),
                EventType = Api.Query(ctx, "eventType"),
                Result = Api.Query(ctx, "result"),
                UserId = Api.Query(ctx, "userId"),
                SourceIp = Api.Query(ctx, "sourceIp"),
                FromUtc = Api.QueryUtc(ctx, "fromUtc"),
                ToUtc = Api.QueryUtc(ctx, "toUtc")
            };
        }

        // Email addresses of the users named in the records. A user sees addresses only for members of their tenant; an
        // administrator acting on their tenant shows as "administrator".
        private async Task<Dictionary<string, string>> PrincipalsAsync(RequestContext rc, List<AuditRecord> records, CancellationToken token)
        {
            AuthenticatedPrincipal caller = Api.RequireUser(rc);
            Dictionary<string, string> principals = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string userId in records.Select(r => r.UserId).Where(u => !String.IsNullOrEmpty(u)).Distinct())
            {
                User? user = await _Server.Database.Users.ReadAsync(userId, token).ConfigureAwait(false);
                if (user == null) principals[userId] = userId;
                else if (caller.User.IsAdmin || await _Server.Database.Memberships.ReadAsync(caller.TenantId, userId, token).ConfigureAwait(false) != null) principals[userId] = user.Email;
                else principals[userId] = "administrator";
            }

            return principals;
        }

        private static string Principal(AuditRecord record, Dictionary<string, string> principals)
        {
            if (String.IsNullOrEmpty(record.UserId)) return "system";
            return principals.TryGetValue(record.UserId, out string? value) ? value : record.UserId;
        }

        #endregion
    }
}
