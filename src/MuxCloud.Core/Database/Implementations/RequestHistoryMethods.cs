namespace MuxCloud.Core.Database.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database.Implementations.Rows;
    using MuxCloud.Core.Database.Interfaces;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Request history data access. Portable SQL; engine differences live in the dialect.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class RequestHistoryMethods : IRequestHistoryMethods
    {
        #region Private-Members

        private readonly DatabaseExecutor _Db;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Executor.</param>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public RequestHistoryMethods(DatabaseExecutor db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<RequestHistoryEntry> CreateAsync(RequestHistoryEntry entry, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(entry);
            await _Db.ExecuteAsync(RequestHistoryEntryRow.Insert, RequestHistoryEntryRow.Parameters(entry), token).ConfigureAwait(false);
            return entry;
        }

        /// <inheritdoc />
        public Task<RequestHistoryEntry?> ReadAsync(string id, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + RequestHistoryEntryRow.Columns + " FROM request_history WHERE id = @id", new SqlParameters().Add("id", id), RequestHistoryEntryRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<PagedResult<RequestHistoryEntry>> EnumerateAsync(RequestHistoryFilter filter, ListQuery query, CancellationToken token = default)
        {
            WhereBuilder where = Build(filter);
            ArgumentNullException.ThrowIfNull(query);
            PagedResult<RequestHistoryEntry> result = await Paging.QueryAsync(_Db, "request_history" + where.Build(), RequestHistoryEntryRow.Columns, ListSorts.RequestHistory.OrderBy(query), where.Parameters, query, RequestHistoryEntryRow.Map, token).ConfigureAwait(false);
            foreach (RequestHistoryEntry entry in result.Items)
            {
                entry.RequestBody = String.Empty;
                entry.ResponseBody = String.Empty;
                entry.RequestHeaders.Clear();
                entry.ResponseHeaders.Clear();
            }

            return result;
        }

        /// <inheritdoc />
        public async Task<bool> DeleteAsync(string id, CancellationToken token = default)
        {
            int rows = await _Db.ExecuteAsync("DELETE FROM request_history WHERE id = @id", new SqlParameters().Add("id", id), token).ConfigureAwait(false);
            return rows > 0;
        }

        /// <inheritdoc />
        public Task<int> DeleteByFilterAsync(RequestHistoryFilter filter, CancellationToken token = default)
        {
            WhereBuilder where = Build(filter);
            return _Db.ExecuteAsync("DELETE FROM request_history" + where.Build(), where.Parameters, token);
        }

        /// <inheritdoc />
        public async Task<List<RequestHistoryBucket>> SummarizeAsync(RequestHistoryFilter filter, DateTime fromUtc, DateTime toUtc, int bucketSeconds, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(filter);
            bucketSeconds = Math.Max(1, bucketSeconds);
            RequestHistoryFilter ranged = new RequestHistoryFilter
            {
                Method = filter.Method,
                StatusCode = filter.StatusCode,
                PathContains = filter.PathContains,
                UserId = filter.UserId,
                TenantId = filter.TenantId,
                FromUtc = fromUtc,
                ToUtc = toUtc
            };
            WhereBuilder where = Build(ranged);
            where.Parameters.Add("bucket_seconds", bucketSeconds);
            string inner = "SELECT " + _Db.Dialect.TimeBucket("created_utc", "from", "bucket_seconds") + " AS bucket, status_code, duration_ms FROM request_history" + where.Build();
            string sql = "SELECT b.bucket AS bucket, COUNT(*) AS total, SUM(CASE WHEN b.status_code < 400 THEN 1 ELSE 0 END) AS success, AVG(b.duration_ms) AS average_ms FROM (" + inner + ") b GROUP BY b.bucket";
            TimeSpan width = TimeSpan.FromSeconds(bucketSeconds);
            return await _Db.QueryAsync(sql, where.Parameters, reader =>
            {
                long index = Converters.Long(reader, "bucket");
                long total = Converters.Long(reader, "total");
                long success = Converters.Long(reader, "success");
                DateTime start = fromUtc + TimeSpan.FromTicks(width.Ticks * index);
                return new RequestHistoryBucket
                {
                    BucketStartUtc = start,
                    BucketEndUtc = start + width,
                    SuccessCount = success,
                    FailureCount = total - success,
                    AverageDurationMs = Converters.Double(reader, "average_ms")
                };
            }, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public Task<RequestHistoryEntry?> ReadAsync(string tenantId, string id, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + RequestHistoryEntryRow.Columns + " FROM request_history WHERE tenant_id = @tenant_id AND id = @id", new SqlParameters().Add("tenant_id", tenantId).Add("id", id), RequestHistoryEntryRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<bool> DeleteAsync(string tenantId, string id, CancellationToken token = default)
        {
            int rows = await _Db.ExecuteAsync("DELETE FROM request_history WHERE tenant_id = @tenant_id AND id = @id", new SqlParameters().Add("tenant_id", tenantId).Add("id", id), token).ConfigureAwait(false);
            return rows > 0;
        }

        /// <inheritdoc />
        public Task<int> DeleteOlderThanAsync(DateTime beforeUtc, CancellationToken token = default)
        {
            return _Db.ExecuteAsync("DELETE FROM request_history WHERE created_utc < @t", new SqlParameters().Add("t", beforeUtc), token);
        }

        #endregion

        #region Private-Methods

        private static WhereBuilder Build(RequestHistoryFilter filter)
        {
            ArgumentNullException.ThrowIfNull(filter);
            WhereBuilder where = new WhereBuilder();
            if (!String.IsNullOrEmpty(filter.Method)) where.Add("method = @method", "method", filter.Method.ToUpperInvariant());
            if (filter.StatusCode.HasValue) where.Add("status_code = @status", "status", filter.StatusCode.Value);
            if (filter.StatusMin.HasValue) where.Add("status_code >= @status_min", "status_min", filter.StatusMin.Value);
            if (filter.StatusMax.HasValue) where.Add("status_code <= @status_max", "status_max", filter.StatusMax.Value);
            if (filter.Failed == true) where.Add("status_code >= @failed_min", "failed_min", 400);
            if (filter.Failed == false) where.Add("status_code < @failed_min", "failed_min", 400);
            if (filter.MinDurationMs.HasValue) where.Add("duration_ms >= @duration_min", "duration_min", filter.MinDurationMs.Value);
            if (filter.MaxDurationMs.HasValue) where.Add("duration_ms <= @duration_max", "duration_max", filter.MaxDurationMs.Value);
            if (!String.IsNullOrEmpty(filter.RequestId)) where.Add("id = @request_id", "request_id", filter.RequestId);
            if (!String.IsNullOrEmpty(filter.UserId)) where.Add("user_id = @user_id", "user_id", filter.UserId);
            if (!String.IsNullOrEmpty(filter.TenantId)) where.Add("tenant_id = @tenant_id", "tenant_id", filter.TenantId);
            if (filter.FromUtc.HasValue) where.Add("created_utc >= @from", "from", filter.FromUtc.Value);
            if (filter.ToUtc.HasValue) where.Add("created_utc < @to", "to", filter.ToUtc.Value);
            where.Contains(new[] { "path" }, "q", filter.PathContains);
            return where;
        }

        #endregion
    }
}
