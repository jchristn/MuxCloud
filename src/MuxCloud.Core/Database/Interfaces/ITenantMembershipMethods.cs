namespace MuxCloud.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Tenant membership data access.
    /// </summary>
    public interface ITenantMembershipMethods
    {
        /// <summary>
        /// Create a membership.
        /// </summary>
        /// <param name="membership">Membership.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Created membership.</returns>
        Task<TenantMembership> CreateAsync(TenantMembership membership, CancellationToken token = default);

        /// <summary>
        /// Read a user's membership of a tenant.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="userId">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Membership, or null.</returns>
        Task<TenantMembership?> ReadAsync(string tenantId, string userId, CancellationToken token = default);

        /// <summary>
        /// Update a membership.
        /// </summary>
        /// <param name="membership">Membership with changes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Updated membership.</returns>
        Task<TenantMembership> UpdateAsync(TenantMembership membership, CancellationToken token = default);

        /// <summary>
        /// Delete a user's membership of a tenant.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="userId">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when a membership was deleted.</returns>
        Task<bool> DeleteAsync(string tenantId, string userId, CancellationToken token = default);

        /// <summary>
        /// A user's active memberships, oldest first.
        /// </summary>
        /// <param name="userId">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Memberships.</returns>
        Task<List<TenantMembership>> ListForUserAsync(string userId, CancellationToken token = default);

        /// <summary>
        /// A tenant's active memberships, oldest first.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Memberships.</returns>
        Task<List<TenantMembership>> ListForTenantAsync(string tenantId, CancellationToken token = default);

        /// <summary>
        /// A page of a tenant's members with their profiles. Sort fields: <see cref="ListSorts.Members"/>.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of members.</returns>
        Task<PagedResult<TenantMember>> EnumerateMembersAsync(string tenantId, ListQuery query, CancellationToken token = default);

        /// <summary>
        /// A page of a user's active tenants with their names. Sort fields: <see cref="ListSorts.Tenants"/>.
        /// </summary>
        /// <param name="userId">User.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of tenants.</returns>
        Task<PagedResult<UserTenant>> EnumerateTenantsAsync(string userId, ListQuery query, CancellationToken token = default);

        /// <summary>
        /// Every active membership of a user in an active tenant, personal tenant first, then oldest first.
        /// </summary>
        /// <param name="userId">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenants.</returns>
        Task<List<UserTenant>> ListTenantsAsync(string userId, CancellationToken token = default);

        /// <summary>
        /// Count a tenant's active owners.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        Task<long> CountOwnersAsync(string tenantId, CancellationToken token = default);
    }
}
