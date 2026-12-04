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
    /// Audit record data access. Portable SQL; engine differences live in the dialect.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class AuditMethods : IAuditMethods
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
        public AuditMethods(DatabaseExecutor db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<AuditRecord> CreateAsync(AuditRecord record, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(record);
            await _Db.ExecuteAsync(AuditRecordRow.Insert, AuditRecordRow.Parameters(record), token).ConfigureAwait(false);
            return record;
        }

        /// <inheritdoc />
        public Task<PagedResult<AuditRecord>> EnumerateAsync(AuditFilter filter, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            WhereBuilder where = Build(filter);
            return Paging.QueryAsync(_Db, "audit_records" + where.Build(), AuditRecordRow.Columns, ListSorts.Audit.OrderBy(query), where.Parameters, query, AuditRecordRow.Map, token);
        }

        /// <inheritdoc />
        public Task<AuditRecord?> ReadAsync(string id, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + AuditRecordRow.Columns + " FROM audit_records WHERE id = @id", new SqlParameters().Add("id", id), AuditRecordRow.Map, token);
        }

        /// <inheritdoc />
        public Task<AuditRecord?> ReadAsync(string tenantId, string id, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + AuditRecordRow.Columns + " FROM audit_records WHERE tenant_id = @tenant_id AND id = @id", new SqlParameters().Add("tenant_id", tenantId).Add("id", id), AuditRecordRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<bool> DeleteAsync(string? tenantId, string id, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("id", id);
            string sql = "DELETE FROM audit_records WHERE id = @id";
            if (tenantId != null)
            {
                sql += " AND tenant_id = @tenant_id";
                p.Add("tenant_id", tenantId);
            }

            return await _Db.ExecuteAsync(sql, p, token).ConfigureAwait(false) > 0;
        }

        /// <inheritdoc />
        public Task<int> DeleteByFilterAsync(AuditFilter filter, CancellationToken token = default)
        {
            WhereBuilder where = Build(filter);
            return _Db.ExecuteAsync("DELETE FROM audit_records" + where.Build(), where.Parameters, token);
        }

        /// <inheritdoc />
        public Task<int> DeleteOlderThanAsync(DateTime beforeUtc, CancellationToken token = default)
        {
            return _Db.ExecuteAsync("DELETE FROM audit_records WHERE created_utc < @t", new SqlParameters().Add("t", beforeUtc), token);
        }

        #endregion

        #region Private-Methods

        private static WhereBuilder Build(AuditFilter filter)
        {
            ArgumentNullException.ThrowIfNull(filter);
            WhereBuilder where = new WhereBuilder();
            if (!String.IsNullOrEmpty(filter.EventType)) where.Add("event_type = @event_type", "event_type", filter.EventType);
            if (!String.IsNullOrEmpty(filter.Result)) where.Add("result = @result", "result", filter.Result);
            if (!String.IsNullOrEmpty(filter.UserId)) where.Add("user_id = @user_id", "user_id", filter.UserId);
            if (!String.IsNullOrEmpty(filter.TenantId)) where.Add("tenant_id = @tenant_id", "tenant_id", filter.TenantId);
            if (!String.IsNullOrEmpty(filter.SourceIp)) where.Add("source_ip = @source_ip", "source_ip", filter.SourceIp);
            if (filter.FromUtc.HasValue) where.Add("created_utc >= @from", "from", filter.FromUtc.Value);
            if (filter.ToUtc.HasValue) where.Add("created_utc < @to", "to", filter.ToUtc.Value);
            return where;
        }

        #endregion
    }
}
