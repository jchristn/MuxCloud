namespace MuxCloud.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Tenant invitation data access.
    /// </summary>
    public interface IInvitationMethods
    {
        /// <summary>
        /// Create an invitation.
        /// </summary>
        /// <param name="invitation">Invitation.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Created invitation.</returns>
        Task<Invitation> CreateAsync(Invitation invitation, CancellationToken token = default);

        /// <summary>
        /// Read an invitation by identifier (any tenant).
        /// </summary>
        /// <param name="id">Invitation.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Invitation, or null.</returns>
        Task<Invitation?> ReadAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Read an invitation within a tenant.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="id">Invitation.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Invitation, or null.</returns>
        Task<Invitation?> ReadAsync(string tenantId, string id, CancellationToken token = default);

        /// <summary>
        /// Read the pending, unexpired invitation of an address to a tenant.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="emailNormalized">Normalized address.</param>
        /// <param name="nowUtc">Current time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Invitation, or null.</returns>
        Task<Invitation?> ReadPendingAsync(string tenantId, string emailNormalized, DateTime nowUtc, CancellationToken token = default);

        /// <summary>
        /// Update an invitation. With <paramref name="requirePending"/> the update applies only while the stored row is
        /// still pending, so two concurrent acceptances cannot both succeed.
        /// </summary>
        /// <param name="invitation">Invitation with changes.</param>
        /// <param name="requirePending">Apply only to a pending row.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the row was updated.</returns>
        Task<bool> UpdateAsync(Invitation invitation, bool requirePending, CancellationToken token = default);

        /// <summary>
        /// A page of a tenant's invitations, every status. Sort fields: <see cref="ListSorts.Invitations"/>.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of invitations.</returns>
        Task<PagedResult<Invitation>> EnumerateForTenantAsync(string tenantId, ListQuery query, CancellationToken token = default);

        /// <summary>
        /// A page of the pending, unexpired invitations addressed to an email. Sort fields: <see cref="ListSorts.Invitations"/>.
        /// </summary>
        /// <param name="emailNormalized">Normalized address.</param>
        /// <param name="nowUtc">Current time.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of invitations.</returns>
        Task<PagedResult<Invitation>> EnumeratePendingForEmailAsync(string emailNormalized, DateTime nowUtc, ListQuery query, CancellationToken token = default);
    }
}
