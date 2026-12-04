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
    /// Role, permission, and grant data access. Portable SQL; engine differences live in the dialect.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class RoleMethods : IRoleMethods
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
        public RoleMethods(DatabaseExecutor db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<Role> CreateRoleAsync(Role role, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(role);
            await _Db.ExecuteAsync(RoleRow.Insert, RoleRow.Parameters(role), token).ConfigureAwait(false);
            return role;
        }

        /// <inheritdoc />
        public Task<Role?> ReadRoleByNameAsync(string name, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + RoleRow.Columns + " FROM roles WHERE name = @name", new SqlParameters().Add("name", name), RoleRow.Map, token);
        }

        /// <inheritdoc />
        public Task<PagedResult<Role>> EnumerateRolesAsync(ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            WhereBuilder where = new WhereBuilder().Add("active = @active", "active", true);
            ListSorts.Roles.AddTimeRange(where, query);
            return Paging.QueryAsync(_Db, "roles" + where.Build(), RoleRow.Columns, ListSorts.Roles.OrderBy(query), where.Parameters, query, RoleRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<Permission> CreatePermissionAsync(Permission permission, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(permission);
            await _Db.ExecuteAsync(PermissionRow.Insert, PermissionRow.Parameters(permission), token).ConfigureAwait(false);
            return permission;
        }

        /// <inheritdoc />
        public Task<List<Permission>> ListPermissionsAsync(CancellationToken token = default)
        {
            return _Db.QueryAsync("SELECT " + PermissionRow.Columns + " FROM permissions ORDER BY name", null, PermissionRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<RolePermission> CreateGrantAsync(RolePermission grant, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(grant);
            await _Db.ExecuteAsync(RolePermissionRow.Insert, RolePermissionRow.Parameters(grant), token).ConfigureAwait(false);
            return grant;
        }

        /// <inheritdoc />
        public async Task<RolePermission> UpdateGrantAsync(RolePermission grant, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(grant);
            grant.LastUpdateUtc = DateTime.UtcNow;
            await _Db.ExecuteAsync(RolePermissionRow.Update, RolePermissionRow.Parameters(grant), token).ConfigureAwait(false);
            return grant;
        }

        /// <inheritdoc />
        public Task<RolePermission?> ReadGrantAsync(string roleId, string permissionId, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + RolePermissionRow.Columns + " FROM role_permissions WHERE role_id = @role_id AND permission_id = @permission_id", new SqlParameters().Add("role_id", roleId).Add("permission_id", permissionId), RolePermissionRow.Map, token);
        }

        /// <inheritdoc />
        public Task<List<PermissionGrant>> ListGrantsAsync(CancellationToken token = default)
        {
            string sql = "SELECT r.name AS role_name, p.name AS permission_name, g.effect FROM role_permissions g"
                + " JOIN roles r ON r.id = g.role_id JOIN permissions p ON p.id = g.permission_id"
                + " WHERE g.active = @active AND r.active = @active AND p.active = @active ORDER BY r.name, p.name";
            return _Db.QueryAsync(sql, new SqlParameters().Add("active", true), MapGrant, token);
        }

        #endregion

        #region Private-Methods

        private static PermissionGrant MapGrant(DbDataReader reader)
        {
            return new PermissionGrant
            {
                Role = Converters.String(reader, "role_name"),
                Permission = Converters.String(reader, "permission_name"),
                Effect = Converters.String(reader, "effect")
            };
        }

        #endregion
    }
}
