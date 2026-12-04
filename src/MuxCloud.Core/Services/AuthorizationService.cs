namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Role-based authorization: resolves a user's effective permissions in a tenant from their membership and the role
    /// grants in the database (deny first: a deny from any role beats every allow), caches them, and raises the 403 that
    /// carries the AUTHENTICATION.md denial fields.
    /// Thread safety: safe to call concurrently. Invalidate after changing a membership, a tenant, or a grant; other
    /// nodes see the change when their entry expires.
    /// </summary>
    public class AuthorizationService
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly TimeSpan _Lifetime;
        private readonly ConcurrentDictionary<string, PermissionCacheEntry> _Entries = new ConcurrentDictionary<string, PermissionCacheEntry>(StringComparer.Ordinal);
        private readonly object _GrantsLock = new object();
        private IReadOnlyList<PermissionGrant>? _Grants = null;
        private DateTime _GrantsExpireUtc = DateTime.MinValue;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="cacheSeconds">Seconds an effective-permission lookup is reused; 0 disables caching. Clamped to 0..3600.</param>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public AuthorizationService(DatabaseDriverBase db, int cacheSeconds)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
            _Lifetime = TimeSpan.FromSeconds(Math.Clamp(cacheSeconds, 0, 3600));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// A user's effective permissions in a tenant.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="userId">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Effective permissions, or null when the user is not an active member of an active tenant.</returns>
        public async Task<EffectivePermissions?> GetAsync(string tenantId, string userId, CancellationToken token = default)
        {
            if (String.IsNullOrEmpty(tenantId) || String.IsNullOrEmpty(userId)) return null;
            string key = tenantId + "|" + userId;
            DateTime now = DateTime.UtcNow;
            if (_Entries.TryGetValue(key, out PermissionCacheEntry? entry) && entry.ExpiresUtc > now) return entry.Value;
            EffectivePermissions? value = null;
            TenantMembership? membership = await _Db.Memberships.ReadAsync(tenantId, userId, token).ConfigureAwait(false);
            Tenant? tenant = membership != null && membership.Active ? await _Db.Tenants.ReadAsync(tenantId, token).ConfigureAwait(false) : null;
            if (membership != null && tenant != null && tenant.Active)
            {
                IReadOnlyList<PermissionGrant> grants = await GrantsAsync(token).ConfigureAwait(false);
                value = Evaluate(new List<string> { membership.Role }, grants);
                value.TenantId = tenant.Id;
                value.TenantName = tenant.Name;
                value.TenantAccountId = tenant.AccountId;
                value.IsPersonal = tenant.IsPersonal;
                value.UserId = userId;
                value.Role = membership.Role;
            }

            if (_Lifetime > TimeSpan.Zero)
            {
                if (_Entries.Count > 100000) _Entries.Clear();
                _Entries[key] = new PermissionCacheEntry { Value = value, ExpiresUtc = now + _Lifetime };
            }

            return value;
        }

        /// <summary>
        /// Every active grant of every active role (cached like effective permissions).
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Grants.</returns>
        public async Task<IReadOnlyList<PermissionGrant>> GrantsAsync(CancellationToken token = default)
        {
            lock (_GrantsLock)
            {
                if (_Grants != null && _GrantsExpireUtc > DateTime.UtcNow) return _Grants;
            }

            List<PermissionGrant> grants = await _Db.Roles.ListGrantsAsync(token).ConfigureAwait(false);
            lock (_GrantsLock)
            {
                _Grants = grants;
                _GrantsExpireUtc = DateTime.UtcNow + _Lifetime;
            }

            return grants;
        }

        /// <summary>
        /// Evaluate roles against grants, deny first: a permission is allowed when some role allows it and no role denies it.
        /// </summary>
        /// <param name="roles">Role names.</param>
        /// <param name="grants">Grants of every role.</param>
        /// <returns>Effective permissions with only <see cref="EffectivePermissions.Allowed"/> and <see cref="EffectivePermissions.Denied"/> set.</returns>
        /// <exception cref="ArgumentNullException">roles or grants is null.</exception>
        public static EffectivePermissions Evaluate(IReadOnlyCollection<string> roles, IReadOnlyList<PermissionGrant> grants)
        {
            ArgumentNullException.ThrowIfNull(roles);
            ArgumentNullException.ThrowIfNull(grants);
            HashSet<string> names = new HashSet<string>(roles, StringComparer.Ordinal);
            EffectivePermissions result = new EffectivePermissions();
            foreach (PermissionGrant grant in grants.Where(g => names.Contains(g.Role)))
            {
                if (String.Equals(grant.Effect, "deny", StringComparison.OrdinalIgnoreCase)) result.Denied.Add(grant.Permission);
                else if (String.Equals(grant.Effect, "allow", StringComparison.OrdinalIgnoreCase)) result.Allowed.Add(grant.Permission);
            }

            result.Allowed.ExceptWith(result.Denied);
            return result;
        }

        /// <summary>
        /// Require a permission of a caller.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="permission">Permission.</param>
        /// <param name="resourceId">Resource addressed, or null.</param>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        /// <exception cref="AccessDeniedException">The caller lacks the permission.</exception>
        public static void Require(AuthenticatedPrincipal principal, string permission, string? resourceId = null)
        {
            ArgumentNullException.ThrowIfNull(principal);
            if (principal.Has(permission)) return;
            throw Denied(principal, permission, resourceId);
        }

        /// <summary>
        /// The 403 for a caller that lacks a permission, with the denial fields. Never lists what the caller does hold.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="permission">Permission needed.</param>
        /// <param name="resourceId">Resource addressed, or null.</param>
        /// <returns>Exception to throw.</returns>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        public static AccessDeniedException Denied(AuthenticatedPrincipal principal, string permission, string? resourceId = null)
        {
            ArgumentNullException.ThrowIfNull(principal);
            return new AccessDeniedException("Your role in this tenant does not allow this.")
            {
                Reason = "The " + permission + " permission is required.",
                RequiredPermission = permission,
                TenantId = principal.TenantId,
                ResourceId = resourceId,
                AuthzResult = principal.Access.Denied.Contains(permission) ? "DeniedExplicit" : "DeniedImplicit"
            };
        }

        /// <summary>
        /// Forget a user's cached permissions in a tenant, after their membership changes.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="userId">User.</param>
        public void InvalidateMembership(string tenantId, string userId)
        {
            _Entries.TryRemove(tenantId + "|" + userId, out _);
        }

        /// <summary>
        /// Forget every cached lookup in a tenant, after the tenant changes or is deleted.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        public void InvalidateTenant(string tenantId)
        {
            foreach (string key in _Entries.Keys.Where(k => k.StartsWith(tenantId + "|", StringComparison.Ordinal)).ToList()) _Entries.TryRemove(key, out _);
        }

        /// <summary>
        /// Forget every cached lookup of a user, after the user is deleted.
        /// </summary>
        /// <param name="userId">User.</param>
        public void InvalidateUser(string userId)
        {
            foreach (string key in _Entries.Keys.Where(k => k.EndsWith("|" + userId, StringComparison.Ordinal)).ToList()) _Entries.TryRemove(key, out _);
        }

        /// <summary>
        /// Forget the cached grants and every lookup, after a role grant changes.
        /// </summary>
        public void InvalidateGrants()
        {
            lock (_GrantsLock)
            {
                _Grants = null;
            }

            _Entries.Clear();
        }

        #endregion
    }
}
