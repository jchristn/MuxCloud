namespace MuxCloud.Core.Database.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database.Implementations.Rows;
    using MuxCloud.Core.Database.Interfaces;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Machine data access. Portable SQL; engine differences live in the dialect.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class MachineMethods : IMachineMethods
    {
        #region Private-Members

        private const string NoneOnline = "1 = 0";

        private readonly DatabaseExecutor _Db;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Executor.</param>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public MachineMethods(DatabaseExecutor db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<Machine> CreateAsync(Machine machine, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(machine);
            await _Db.ExecuteAsync(MachineRow.Insert, MachineRow.Parameters(machine), token).ConfigureAwait(false);
            return machine;
        }

        /// <inheritdoc />
        public Task<Machine?> ReadAsync(string id, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + MachineRow.Columns + " FROM machines WHERE id = @id", new SqlParameters().Add("id", id), MachineRow.Map, token);
        }

        /// <inheritdoc />
        public Task<Machine?> ReadAsync(string tenantId, string id, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + MachineRow.Columns + " FROM machines WHERE tenant_id = @tenant_id AND id = @id", new SqlParameters().Add("tenant_id", tenantId).Add("id", id), MachineRow.Map, token);
        }

        /// <inheritdoc />
        public Task<Machine?> ReadByFingerprintAsync(string tenantId, string userId, string fingerprint, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("tenant_id", tenantId).Add("user_id", userId).Add("f", fingerprint);
            return _Db.QueryFirstAsync("SELECT " + MachineRow.Columns + " FROM machines WHERE tenant_id = @tenant_id AND user_id = @user_id AND fingerprint = @f", p, MachineRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<Machine> UpdateAsync(Machine machine, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(machine);
            machine.LastUpdateUtc = DateTime.UtcNow;
            await _Db.ExecuteAsync(MachineRow.Update, MachineRow.Parameters(machine), token).ConfigureAwait(false);
            return machine;
        }

        /// <inheritdoc />
        public async Task DeleteAsync(string tenantId, string id, CancellationToken token = default)
        {
            await _Db.ExecuteAsync("DELETE FROM machines WHERE tenant_id = @tenant_id AND id = @id", new SqlParameters().Add("tenant_id", tenantId).Add("id", id), token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public Task<PagedResult<Machine>> EnumerateAsync(MachineFilter filter, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(filter);
            ArgumentNullException.ThrowIfNull(query);
            WhereBuilder where = new WhereBuilder();
            if (!String.IsNullOrEmpty(filter.TenantId)) where.Add("tenant_id = @tenant_id", "tenant_id", filter.TenantId);
            if (!String.IsNullOrEmpty(filter.UserId)) where.Add("user_id = @user_id", "user_id", filter.UserId);
            if (!filter.IncludeRevoked) where.Add("revoked_utc IS NULL");
            where.Contains(new[] { "name", "hostname" }, "q", filter.NameContains);
            string online = OnlinePredicate(filter.OnlineIds);
            if (filter.Online == true) where.Add(online);
            if (filter.Online == false) where.Add("NOT (" + online + ")");
            ListSorts.Machines.AddTimeRange(where, query);
            return Paging.QueryAsync(_Db, "machines" + where.Build(), MachineRow.Columns, OrderBy(query, online), where.Parameters, query, MachineRow.Map, token);
        }

        /// <inheritdoc />
        public Task<MachineSummary> SummaryAsync(MachineFilter filter, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(filter);
            WhereBuilder where = new WhereBuilder();
            if (!String.IsNullOrEmpty(filter.TenantId)) where.Add("tenant_id = @tenant_id", "tenant_id", filter.TenantId);
            if (!String.IsNullOrEmpty(filter.UserId)) where.Add("user_id = @user_id", "user_id", filter.UserId);
            string live = "revoked_utc IS NULL AND " + OnlinePredicate(filter.OnlineIds);
            string sql = "SELECT"
                + " SUM(CASE WHEN revoked_utc IS NULL THEN 1 ELSE 0 END) AS total_count,"
                + " SUM(CASE WHEN " + live + " THEN 1 ELSE 0 END) AS online_count,"
                + " SUM(CASE WHEN revoked_utc IS NOT NULL THEN 1 ELSE 0 END) AS revoked_count,"
                + " SUM(CASE WHEN " + live + " THEN active_runs ELSE 0 END) AS active_runs,"
                + " SUM(CASE WHEN " + live + " THEN awaiting_approval ELSE 0 END) AS awaiting_approval"
                + " FROM machines" + where.Build();
            return SummaryQueryAsync(sql, where.Parameters, token);
        }

        /// <inheritdoc />
        public Task<List<Machine>> ListForUserAsync(string? tenantId, string userId, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("user_id", userId);
            string sql = "SELECT " + MachineRow.Columns + " FROM machines WHERE user_id = @user_id";
            if (tenantId != null)
            {
                sql += " AND tenant_id = @tenant_id";
                p.Add("tenant_id", tenantId);
            }

            return _Db.QueryAsync(sql + " ORDER BY created_utc, id", p, MachineRow.Map, token);
        }

        /// <inheritdoc />
        public Task<long> CountActiveAsync(string tenantId, string? userId, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("tenant_id", tenantId);
            string sql = "SELECT COUNT(*) FROM machines WHERE tenant_id = @tenant_id AND revoked_utc IS NULL";
            if (userId != null)
            {
                sql += " AND user_id = @user_id";
                p.Add("user_id", userId);
            }

            return _Db.ScalarAsync(sql, p, token);
        }

        /// <inheritdoc />
        public Task<long> CountAsync(CancellationToken token = default)
        {
            return _Db.ScalarAsync("SELECT COUNT(*) FROM machines", null, token);
        }

        /// <inheritdoc />
        public async Task UpdateConnectedAsync(string id, string muxVersion, int protocolVersion, string hostname, string os, DateTime connectedUtc, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("id", id).Add("v", muxVersion ?? String.Empty).Add("pv", protocolVersion).Add("h", hostname ?? String.Empty).Add("os", os ?? String.Empty).Add("t", connectedUtc);
            await _Db.ExecuteAsync("UPDATE machines SET mux_version = @v, protocol_version = @pv, hostname = @h, os = @os, last_connected_utc = @t, last_seen_utc = @t, last_update_utc = @t WHERE id = @id", p, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task UpdateDisconnectedAsync(string id, DateTime disconnectedUtc, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("id", id).Add("t", disconnectedUtc).Add("zero", 0);
            await _Db.ExecuteAsync("UPDATE machines SET last_disconnected_utc = @t, last_seen_utc = @t, active_runs = @zero, awaiting_approval = @zero, last_update_utc = @t WHERE id = @id", p, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task TouchAsync(string id, DateTime seenUtc, CancellationToken token = default)
        {
            await _Db.ExecuteAsync("UPDATE machines SET last_seen_utc = @t WHERE id = @id", new SqlParameters().Add("id", id).Add("t", seenUtc), token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task UpdateStatusAsync(string id, int activeRuns, int awaitingApproval, bool remoteToolApproval, string muxVersion, DateTime seenUtc, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("id", id).Add("r", activeRuns).Add("a", awaitingApproval).Add("rta", remoteToolApproval).Add("t", seenUtc);
            string sql = "UPDATE machines SET active_runs = @r, awaiting_approval = @a, remote_tool_approval = @rta, last_seen_utc = @t";
            if (!String.IsNullOrEmpty(muxVersion))
            {
                sql += ", mux_version = @v";
                p.Add("v", muxVersion);
            }

            await _Db.ExecuteAsync(sql + " WHERE id = @id", p, token).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private static string OnlinePredicate(IReadOnlyCollection<string>? onlineIds)
        {
            // Identifiers are inlined as literals because a parameter list would exceed SQL Server's 2100-parameter limit
            // on a large node. Each must be a PrettyId of letters, digits, and underscores; anything else is dropped.
            if (onlineIds == null || onlineIds.Count == 0) return NoneOnline;
            List<string> literals = new List<string>();
            foreach (string id in onlineIds)
            {
                if (String.IsNullOrEmpty(id) || id.Length > 64) continue;
                bool safe = true;
                foreach (char c in id)
                {
                    if (!Char.IsAsciiLetterOrDigit(c) && c != '_')
                    {
                        safe = false;
                        break;
                    }
                }

                if (safe) literals.Add("'" + id + "'");
            }

            return literals.Count == 0 ? NoneOnline : "id IN (" + String.Join(", ", literals) + ")";
        }

        private static string OrderBy(ListQuery query, string online)
        {
            string expression = "CASE WHEN " + online + " THEN 1 ELSE 0 END";
            if (!String.IsNullOrEmpty(query.SortBy) && !String.Equals(ListSorts.Machines.Column(query.SortBy), ListSorts.OnlineExpression, StringComparison.Ordinal))
            {
                return ListSorts.Machines.OrderBy(query);
            }

            // With nothing online the online term is constant, which SQL Server refuses in ORDER BY, so it is left out.
            string rest = "CASE WHEN last_seen_utc IS NULL THEN 1 ELSE 0 END ASC, last_seen_utc DESC, LOWER(name) ASC, id ASC";
            if (online == NoneOnline) return rest;
            return expression + " " + ListSorts.Machines.Direction(query) + ", " + rest;
        }

        private async Task<MachineSummary> SummaryQueryAsync(string sql, SqlParameters parameters, CancellationToken token)
        {
            MachineSummary? summary = await _Db.QueryFirstAsync(sql, parameters, (System.Data.Common.DbDataReader reader) => new MachineSummary
            {
                Total = Count(reader, "total_count"),
                Online = Count(reader, "online_count"),
                Revoked = Count(reader, "revoked_count"),
                ActiveRuns = Count(reader, "active_runs"),
                AwaitingApproval = Count(reader, "awaiting_approval")
            }, token).ConfigureAwait(false);
            MachineSummary result = summary ?? new MachineSummary();
            result.Offline = Math.Max(0, result.Total - result.Online);
            return result;
        }

        private static long Count(System.Data.Common.DbDataReader reader, string column)
        {
            int ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? 0 : Convert.ToInt64(reader.GetValue(ordinal), System.Globalization.CultureInfo.InvariantCulture);
        }

        #endregion
    }
}
