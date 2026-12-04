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
    /// API key credential data access. Portable SQL; engine differences live in the dialect.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class CredentialMethods : ICredentialMethods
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
        public CredentialMethods(DatabaseExecutor db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<Credential> CreateAsync(Credential credential, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(credential);
            await _Db.ExecuteAsync(CredentialRow.Insert, CredentialRow.Parameters(credential), token).ConfigureAwait(false);
            return credential;
        }

        /// <inheritdoc />
        public Task<Credential?> ReadAsync(string id, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + CredentialRow.Columns + " FROM credentials WHERE id = @id", new SqlParameters().Add("id", id), CredentialRow.Map, token);
        }

        /// <inheritdoc />
        public Task<Credential?> ReadByAccessKeyAsync(string accessKey, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + CredentialRow.Columns + " FROM credentials WHERE access_key = @k", new SqlParameters().Add("k", accessKey), CredentialRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<Credential> UpdateAsync(Credential credential, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(credential);
            credential.LastUpdateUtc = DateTime.UtcNow;
            await _Db.ExecuteAsync(CredentialRow.Update, CredentialRow.Parameters(credential), token).ConfigureAwait(false);
            return credential;
        }

        /// <inheritdoc />
        public async Task TouchAsync(string id, DateTime usedUtc, CancellationToken token = default)
        {
            await _Db.ExecuteAsync("UPDATE credentials SET last_used_utc = @t WHERE id = @id", new SqlParameters().Add("t", usedUtc).Add("id", id), token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public Task<PagedResult<Credential>> EnumerateAsync(string? tenantId, string? userId, bool includeRevoked, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            WhereBuilder where = new WhereBuilder();
            if (!String.IsNullOrEmpty(tenantId)) where.Add("tenant_id = @tenant_id", "tenant_id", tenantId);
            if (!String.IsNullOrEmpty(userId)) where.Add("user_id = @user_id", "user_id", userId);
            if (!includeRevoked) where.Add("revoked_utc IS NULL");
            ListSorts.Credentials.AddTimeRange(where, query);
            return Paging.QueryAsync(_Db, "credentials" + where.Build(), CredentialRow.Columns, ListSorts.Credentials.OrderBy(query), where.Parameters, query, CredentialRow.Map, token);
        }

        /// <inheritdoc />
        public Task<int> RevokeAllForUserAsync(string? tenantId, string userId, DateTime revokedUtc, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("user_id", userId).Add("t", revokedUtc).Add("inactive", false);
            string sql = "UPDATE credentials SET revoked_utc = @t, active = @inactive, last_update_utc = @t WHERE user_id = @user_id AND revoked_utc IS NULL";
            if (!String.IsNullOrEmpty(tenantId))
            {
                sql += " AND tenant_id = @tenant_id";
                p.Add("tenant_id", tenantId);
            }

            return _Db.ExecuteAsync(sql, p, token);
        }

        #endregion
    }
}
