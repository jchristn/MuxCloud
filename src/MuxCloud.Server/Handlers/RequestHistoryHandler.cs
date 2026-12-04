namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Responses;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// Request history of the session's tenant (requests.read and requests.delete; system administrators every tenant).
    /// Relay requests never carry bodies.
    /// </summary>
    public class RequestHistoryHandler
    {
        #region Private-Members

        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public RequestHistoryHandler(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// GET /v3.0/api/request-history.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ListAsync(HttpContextBase ctx, RequestContext rc)
        {
            RequestHistoryFilter filter = await FilterAsync(ctx, rc).ConfigureAwait(false);
            if (!_Server.Settings.RequestHistory.Enabled)
            {
                await Api.SendJsonAsync(ctx, rc, 200, new PagedResult<RequestHistoryEntry>()).ConfigureAwait(false);
                return;
            }

            ListQuery query = ListQueryParser.Parse(ctx, ListSorts.RequestHistory);
            PagedResult<RequestHistoryEntry> page = await _Server.Database.RequestHistory.EnumerateAsync(filter, query, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, page).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/request-history/summary.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">400 when fromUtc, toUtc, or bucketMinutes is missing or invalid.</exception>
        public async Task SummaryAsync(HttpContextBase ctx, RequestContext rc)
        {
            RequestHistoryFilter filter = await FilterAsync(ctx, rc).ConfigureAwait(false);
            DateTime from = Api.QueryUtc(ctx, "fromUtc") ?? throw InvalidInputException.ForField("fromUtc", "Required", "fromUtc is required.");
            DateTime to = Api.QueryUtc(ctx, "toUtc") ?? throw InvalidInputException.ForField("toUtc", "Required", "toUtc is required.");
            if (!Int32.TryParse(Api.Query(ctx, "bucketMinutes"), out int bucket) || bucket < 1) throw InvalidInputException.ForField("bucketMinutes", "Invalid", "bucketMinutes must be a positive integer.");
            if (to <= from) throw InvalidInputException.ForField("toUtc", "Invalid", "toUtc must be after fromUtc.");
            RequestHistorySummary summary = await _Server.RequestHistory.SummarizeAsync(filter, from, to, bucket, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, summary).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/request-history/{id}.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">404.</exception>
        public async Task GetAsync(HttpContextBase ctx, RequestContext rc)
        {
            string? tenantId = await TenantScope.ResolveAsync(_Server, rc, null, ctx.Token).ConfigureAwait(false);
            string id = Api.PathValue(ctx, "/v3.0/api/request-history/{id}", "id");
            RequestHistoryEntry? found = tenantId == null ? await _Server.Database.RequestHistory.ReadAsync(id, ctx.Token).ConfigureAwait(false) : await _Server.Database.RequestHistory.ReadAsync(tenantId, id, ctx.Token).ConfigureAwait(false);
            RequestHistoryEntry entry = found ?? throw new ResourceNotFoundException("Request");
            await Api.SendJsonAsync(ctx, rc, 200, entry).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/request-history/{id}.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">404.</exception>
        public async Task DeleteAsync(HttpContextBase ctx, RequestContext rc)
        {
            string? tenantId = await TenantScope.ResolveAsync(_Server, rc, null, ctx.Token).ConfigureAwait(false);
            string id = Api.PathValue(ctx, "/v3.0/api/request-history/{id}", "id");
            bool deleted = tenantId == null ? await _Server.Database.RequestHistory.DeleteAsync(id, ctx.Token).ConfigureAwait(false) : await _Server.Database.RequestHistory.DeleteAsync(tenantId, id, ctx.Token).ConfigureAwait(false);
            if (!deleted) throw new ResourceNotFoundException("Request");
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/request-history.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task DeleteByFilterAsync(HttpContextBase ctx, RequestContext rc)
        {
            int deleted = await _Server.Database.RequestHistory.DeleteByFilterAsync(await FilterAsync(ctx, rc).ConfigureAwait(false), ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, new DeletedCountResponse { DeletedCount = deleted }).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        // Members see the session's tenant's requests; system administrators see every tenant, or one with tenantId.
        private async Task<RequestHistoryFilter> FilterAsync(HttpContextBase ctx, RequestContext rc)
        {
            return new RequestHistoryFilter
            {
                Method = Api.Query(ctx, "method"),
                StatusCode = ListQueryParser.Int(ctx, "statusCode"),
                StatusMin = ListQueryParser.Int(ctx, "statusMin"),
                StatusMax = ListQueryParser.Int(ctx, "statusMax"),
                Failed = ListQueryParser.Bool(ctx, "failed"),
                MinDurationMs = ListQueryParser.Double(ctx, "minDurationMs"),
                MaxDurationMs = ListQueryParser.Double(ctx, "maxDurationMs"),
                RequestId = Api.Query(ctx, "requestId"),
                PathContains = Api.Query(ctx, "pathContains"),
                UserId = Api.Query(ctx, "userId"),
                TenantId = await TenantScope.ResolveAsync(_Server, rc, Api.Query(ctx, "tenantId"), ctx.Token).ConfigureAwait(false),
                FromUtc = Api.QueryUtc(ctx, "fromUtc"),
                ToUtc = Api.QueryUtc(ctx, "toUtc")
            };
        }

        #endregion
    }
}
