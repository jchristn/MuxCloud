namespace MuxCloud.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Roles, permissions, and the grants that join them.
    /// </summary>
    public interface IRoleMethods
    {
        /// <summary>
        /// Create a role.
        /// </summary>
        /// <param name="role">Role.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Created role.</returns>
        Task<Role> CreateRoleAsync(Role role, CancellationToken token = default);

        /// <summary>
        /// Read a role by name.
        /// </summary>
        /// <param name="name">Name, for example owner.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Role, or null.</returns>
        Task<Role?> ReadRoleByNameAsync(string name, CancellationToken token = default);

        /// <summary>
        /// A page of roles. Sort fields: <see cref="ListSorts.Roles"/>.
        /// </summary>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of roles.</returns>
        Task<PagedResult<Role>> EnumerateRolesAsync(ListQuery query, CancellationToken token = default);

        /// <summary>
        /// Create a permission.
        /// </summary>
        /// <param name="permission">Permission.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Created permission.</returns>
        Task<Permission> CreatePermissionAsync(Permission permission, CancellationToken token = default);

        /// <summary>
        /// Every permission, by name.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Permissions.</returns>
        Task<List<Permission>> ListPermissionsAsync(CancellationToken token = default);

        /// <summary>
        /// Create a grant.
        /// </summary>
        /// <param name="grant">Grant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Created grant.</returns>
        Task<RolePermission> CreateGrantAsync(RolePermission grant, CancellationToken token = default);

        /// <summary>
        /// Update a grant.
        /// </summary>
        /// <param name="grant">Grant with changes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Updated grant.</returns>
        Task<RolePermission> UpdateGrantAsync(RolePermission grant, CancellationToken token = default);

        /// <summary>
        /// Read the grant joining a role and a permission.
        /// </summary>
        /// <param name="roleId">Role.</param>
        /// <param name="permissionId">Permission.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Grant, or null.</returns>
        Task<RolePermission?> ReadGrantAsync(string roleId, string permissionId, CancellationToken token = default);

        /// <summary>
        /// Every active grant of every active role, by role name and permission name.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Grants.</returns>
        Task<List<PermissionGrant>> ListGrantsAsync(CancellationToken token = default);
    }
}
