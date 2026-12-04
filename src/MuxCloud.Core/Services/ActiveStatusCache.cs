namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Short-lived cache of tenant and account active flags, so every authenticated request can check them without two
    /// extra reads. A missing tenant or account counts as inactive.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class ActiveStatusCache
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly TimeSpan _Lifetime;
        private readonly ConcurrentDictionary<string, StatusCacheEntry> _Entries = new ConcurrentDictionary<string, StatusCacheEntry>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="lifetimeSeconds">Seconds an entry is used; 0 disables caching.</param>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public ActiveStatusCache(DatabaseDriverBase db, int lifetimeSeconds)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
            _Lifetime = TimeSpan.FromSeconds(Math.Max(0, lifetimeSeconds));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether both the tenant and the account exist and are active.
        /// </summary>
        /// <param name="tenantId">Tenant identifier.</param>
        /// <param name="accountId">Account identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when both are active.</returns>
        public async Task<bool> IsActiveAsync(string tenantId, string accountId, CancellationToken token = default)
        {
            bool tenant = await GetAsync("tenant:" + tenantId, async () =>
            {
                Tenant? t = await _Db.Tenants.ReadAsync(tenantId, token).ConfigureAwait(false);
                return t != null && t.Active;
            }).ConfigureAwait(false);
            if (!tenant) return false;
            return await GetAsync("account:" + accountId, async () =>
            {
                Account? a = await _Db.Accounts.ReadAsync(accountId, token).ConfigureAwait(false);
                return a != null && a.Active;
            }).ConfigureAwait(false);
        }

        /// <summary>
        /// Forget a tenant's cached flag, after it changes.
        /// </summary>
        /// <param name="tenantId">Tenant identifier.</param>
        public void InvalidateTenant(string tenantId)
        {
            _Entries.TryRemove("tenant:" + tenantId, out _);
        }

        /// <summary>
        /// Forget an account's cached flag, after it changes.
        /// </summary>
        /// <param name="accountId">Account identifier.</param>
        public void InvalidateAccount(string accountId)
        {
            _Entries.TryRemove("account:" + accountId, out _);
        }

        #endregion

        #region Private-Methods

        private async Task<bool> GetAsync(string key, Func<Task<bool>> load)
        {
            DateTime now = DateTime.UtcNow;
            if (_Entries.TryGetValue(key, out StatusCacheEntry? entry) && entry.ExpiresUtc > now) return entry.Active;
            bool active = await load().ConfigureAwait(false);
            if (_Lifetime > TimeSpan.Zero)
            {
                if (_Entries.Count > 100000) _Entries.Clear();
                _Entries[key] = new StatusCacheEntry { Active = active, ExpiresUtc = now + _Lifetime };
            }

            return active;
        }

        #endregion
    }
}
