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
    /// Tenant invitation data access. Portable SQL; engine differences live in the dialect.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class InvitationMethods : IInvitationMethods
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
        public InvitationMethods(DatabaseExecutor db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<Invitation> CreateAsync(Invitation invitation, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(invitation);
            await _Db.ExecuteAsync(InvitationRow.Insert, InvitationRow.Parameters(invitation), token).ConfigureAwait(false);
            return invitation;
        }

        /// <inheritdoc />
        public Task<Invitation?> ReadAsync(string id, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + InvitationRow.Columns + " FROM invitations WHERE id = @id", new SqlParameters().Add("id", id), InvitationRow.Map, token);
        }

        /// <inheritdoc />
        public Task<Invitation?> ReadAsync(string tenantId, string id, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + InvitationRow.Columns + " FROM invitations WHERE tenant_id = @tenant_id AND id = @id", new SqlParameters().Add("tenant_id", tenantId).Add("id", id), InvitationRow.Map, token);
        }

        /// <inheritdoc />
        public Task<Invitation?> ReadPendingAsync(string tenantId, string emailNormalized, DateTime nowUtc, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("tenant_id", tenantId).Add("e", emailNormalized).Add("status", "pending").Add("now", nowUtc);
            return _Db.QueryFirstAsync("SELECT " + InvitationRow.Columns + " FROM invitations WHERE tenant_id = @tenant_id AND email_normalized = @e AND status = @status AND expires_utc > @now", p, InvitationRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<bool> UpdateAsync(Invitation invitation, bool requirePending, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(invitation);
            invitation.LastUpdateUtc = DateTime.UtcNow;
            SqlParameters p = InvitationRow.Parameters(invitation);
            string sql = InvitationRow.Update;
            if (requirePending)
            {
                sql += " AND status = @pending";
                p.Add("pending", "pending");
            }

            return await _Db.ExecuteAsync(sql, p, token).ConfigureAwait(false) > 0;
        }

        /// <inheritdoc />
        public Task<PagedResult<Invitation>> EnumerateForTenantAsync(string tenantId, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            WhereBuilder where = new WhereBuilder().Add("tenant_id = @tenant_id", "tenant_id", tenantId);
            ListSorts.Invitations.AddTimeRange(where, query);
            return Paging.QueryAsync(_Db, "invitations" + where.Build(), InvitationRow.Columns, ListSorts.Invitations.OrderBy(query), where.Parameters, query, InvitationRow.Map, token);
        }

        /// <inheritdoc />
        public Task<List<DateTime>> ReadSentTimesAsync(string userId, DateTime sinceUtc, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("user_id", userId).Add("since", sinceUtc);
            return _Db.QueryAsync("SELECT created_utc FROM invitations WHERE invited_by_user_id = @user_id AND created_utc > @since ORDER BY created_utc", p, reader => Converters.Utc(reader, "created_utc"), token);
        }

        /// <inheritdoc />
        public Task<int> DeleteOrphansBeforeAsync(DateTime beforeUtc, CancellationToken token = default)
        {
            return _Db.ExecuteAsync("DELETE FROM invitations WHERE email_normalized = @e AND created_utc < @t", new SqlParameters().Add("e", String.Empty).Add("t", beforeUtc), token);
        }

        /// <inheritdoc />
        public Task<PagedResult<Invitation>> EnumeratePendingForEmailAsync(string emailNormalized, DateTime nowUtc, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            WhereBuilder where = new WhereBuilder().Add("email_normalized = @e", "e", emailNormalized).Add("status = @status", "status", "pending").Add("expires_utc > @now", "now", nowUtc);
            ListSorts.Invitations.AddTimeRange(where, query);
            return Paging.QueryAsync(_Db, "invitations" + where.Build(), InvitationRow.Columns, ListSorts.Invitations.OrderBy(query), where.Parameters, query, InvitationRow.Map, token);
        }

        #endregion
    }
}
