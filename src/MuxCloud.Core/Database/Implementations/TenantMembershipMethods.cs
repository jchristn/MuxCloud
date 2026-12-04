namespace MuxCloud.Core.Database.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Data.Common;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database.Implementations.Rows;
    using MuxCloud.Core.Database.Interfaces;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Tenant membership data access. Portable SQL; engine differences live in the dialect.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class TenantMembershipMethods : ITenantMembershipMethods
    {
        #region Private-Members

        private const string _MemberColumns = "m.id, m.tenant_id, m.user_id, m.role, m.active, m.is_protected, m.created_utc, m.last_update_utc, u.email, u.first_name, u.last_name";
        private const string _TenantColumns = "m.id, m.tenant_id, m.user_id, m.role, m.active, m.is_protected, m.created_utc, m.last_update_utc, t.name AS tenant_name, t.is_personal AS tenant_is_personal";
        private readonly DatabaseExecutor _Db;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Executor.</param>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public TenantMembershipMethods(DatabaseExecutor db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<TenantMembership> CreateAsync(TenantMembership membership, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(membership);
            await _Db.ExecuteAsync(TenantMembershipRow.Insert, TenantMembershipRow.Parameters(membership), token).ConfigureAwait(false);
            return membership;
        }

        /// <inheritdoc />
        public Task<TenantMembership?> ReadAsync(string tenantId, string userId, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + TenantMembershipRow.Columns + " FROM tenant_memberships WHERE tenant_id = @tenant_id AND user_id = @user_id", new SqlParameters().Add("tenant_id", tenantId).Add("user_id", userId), TenantMembershipRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<TenantMembership> UpdateAsync(TenantMembership membership, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(membership);
            membership.LastUpdateUtc = DateTime.UtcNow;
            await _Db.ExecuteAsync(TenantMembershipRow.Update, TenantMembershipRow.Parameters(membership), token).ConfigureAwait(false);
            return membership;
        }

        /// <inheritdoc />
        public async Task<bool> DeleteAsync(string tenantId, string userId, CancellationToken token = default)
        {
            int rows = await _Db.ExecuteAsync("DELETE FROM tenant_memberships WHERE tenant_id = @tenant_id AND user_id = @user_id", new SqlParameters().Add("tenant_id", tenantId).Add("user_id", userId), token).ConfigureAwait(false);
            return rows > 0;
        }

        /// <inheritdoc />
        public Task<List<TenantMembership>> ListForUserAsync(string userId, CancellationToken token = default)
        {
            return _Db.QueryAsync("SELECT " + TenantMembershipRow.Columns + " FROM tenant_memberships WHERE user_id = @user_id AND active = @active ORDER BY created_utc, id", new SqlParameters().Add("user_id", userId).Add("active", true), TenantMembershipRow.Map, token);
        }

        /// <inheritdoc />
        public Task<List<TenantMembership>> ListForTenantAsync(string tenantId, CancellationToken token = default)
        {
            return _Db.QueryAsync("SELECT " + TenantMembershipRow.Columns + " FROM tenant_memberships WHERE tenant_id = @tenant_id AND active = @active ORDER BY created_utc, id", new SqlParameters().Add("tenant_id", tenantId).Add("active", true), TenantMembershipRow.Map, token);
        }

        /// <inheritdoc />
        public Task<PagedResult<TenantMember>> EnumerateMembersAsync(string tenantId, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            WhereBuilder where = new WhereBuilder().Add("m.tenant_id = @tenant_id", "tenant_id", tenantId).Add("m.active = @active", "active", true);
            ListSorts.Members.AddTimeRange(where, query);
            return Paging.QueryAsync(_Db, "tenant_memberships m JOIN users u ON u.id = m.user_id" + where.Build(), _MemberColumns, ListSorts.Members.OrderBy(query), where.Parameters, query, MapMember, token);
        }

        /// <inheritdoc />
        public Task<PagedResult<UserTenant>> EnumerateTenantsAsync(string userId, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            WhereBuilder where = new WhereBuilder().Add("m.user_id = @user_id", "user_id", userId).Add("m.active = @active", "active", true).Add("t.active = @tenant_active", "tenant_active", true);
            ListSorts.Tenants.AddTimeRange(where, query);
            return Paging.QueryAsync(_Db, "tenant_memberships m JOIN tenants t ON t.id = m.tenant_id" + where.Build(), _TenantColumns, ListSorts.Tenants.OrderBy(query), where.Parameters, query, MapTenant, token);
        }

        /// <inheritdoc />
        public Task<List<UserTenant>> ListTenantsAsync(string userId, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("user_id", userId).Add("active", true);
            string sql = "SELECT " + _TenantColumns + " FROM tenant_memberships m JOIN tenants t ON t.id = m.tenant_id"
                + " WHERE m.user_id = @user_id AND m.active = @active AND t.active = @active ORDER BY t.is_personal DESC, m.created_utc, m.id";
            return _Db.QueryAsync(sql, p, MapTenant, token);
        }

        /// <inheritdoc />
        public Task<long> CountOwnersAsync(string tenantId, CancellationToken token = default)
        {
            return _Db.ScalarAsync("SELECT COUNT(*) FROM tenant_memberships WHERE tenant_id = @tenant_id AND role = @role AND active = @active", new SqlParameters().Add("tenant_id", tenantId).Add("role", "owner").Add("active", true), token);
        }

        #endregion

        #region Private-Methods

        private static TenantMember MapMember(DbDataReader reader)
        {
            return new TenantMember
            {
                Membership = TenantMembershipRow.Map(reader),
                Email = Converters.String(reader, "email"),
                FirstName = Converters.String(reader, "first_name"),
                LastName = Converters.String(reader, "last_name")
            };
        }

        private static UserTenant MapTenant(DbDataReader reader)
        {
            return new UserTenant
            {
                Membership = TenantMembershipRow.Map(reader),
                TenantName = Converters.String(reader, "tenant_name"),
                IsPersonal = Converters.Bool(reader, "tenant_is_personal")
            };
        }

        #endregion
    }
}
