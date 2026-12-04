namespace MuxCloud.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;

    /// <summary>
    /// API key credential data access.
    /// </summary>
    public interface ICredentialMethods
    {
        /// <summary>
        /// Create a credential.
        /// </summary>
        /// <param name="credential">Credential.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Created credential.</returns>
        Task<Credential> CreateAsync(Credential credential, CancellationToken token = default);

        /// <summary>
        /// Read a credential by identifier (any tenant).
        /// </summary>
        /// <param name="id">Credential.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Credential, or null.</returns>
        Task<Credential?> ReadAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Read a credential by access key.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Credential, or null.</returns>
        Task<Credential?> ReadByAccessKeyAsync(string accessKey, CancellationToken token = default);

        /// <summary>
        /// Update a credential.
        /// </summary>
        /// <param name="credential">Credential with changes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Updated credential.</returns>
        Task<Credential> UpdateAsync(Credential credential, CancellationToken token = default);

        /// <summary>
        /// Record a successful use.
        /// </summary>
        /// <param name="id">Credential.</param>
        /// <param name="usedUtc">Time of use.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task TouchAsync(string id, DateTime usedUtc, CancellationToken token = default);

        /// <summary>
        /// A page of credentials, newest first by default. Sort fields: <see cref="ListSorts.Credentials"/>.
        /// </summary>
        /// <param name="tenantId">Tenant, or null for every tenant (administrators).</param>
        /// <param name="userId">User, or null for every user.</param>
        /// <param name="includeRevoked">Whether revoked credentials are listed.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of credentials.</returns>
        Task<PagedResult<Credential>> EnumerateAsync(string? tenantId, string? userId, bool includeRevoked, ListQuery query, CancellationToken token = default);

        /// <summary>
        /// Revoke every live credential of a user, in one tenant or all of them.
        /// </summary>
        /// <param name="tenantId">Tenant, or null for every tenant.</param>
        /// <param name="userId">User.</param>
        /// <param name="revokedUtc">Revocation time.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Credentials revoked.</returns>
        Task<int> RevokeAllForUserAsync(string? tenantId, string userId, DateTime revokedUtc, CancellationToken token = default);
    }
}
