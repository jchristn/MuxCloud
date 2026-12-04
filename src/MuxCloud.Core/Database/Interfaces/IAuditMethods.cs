namespace MuxCloud.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Audit record data access: insert, read by identifier, filtered search with paging, delete by identifier, delete by
    /// filter, and delete older than a cutoff. Overloads without a tenant are for the control plane; the others never
    /// cross tenants.
    /// </summary>
    public interface IAuditMethods
    {
        /// <summary>
        /// Create a record.
        /// </summary>
        /// <param name="record">Record to create.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Created record.</returns>
        Task<AuditRecord> CreateAsync(AuditRecord record, CancellationToken token = default);

        /// <summary>
        /// Enumerate records. Default order newest first; sort fields: <see cref="ListSorts.Audit"/>. The time range comes
        /// from the filter.
        /// </summary>
        /// <param name="filter">Filter.</param>
        /// <param name="query">Paging and sort.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of records.</returns>
        Task<PagedResult<AuditRecord>> EnumerateAsync(AuditFilter filter, ListQuery query, CancellationToken token = default);

        /// <summary>
        /// Read a record in any tenant (control plane).
        /// </summary>
        /// <param name="id">Record identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Record, or null.</returns>
        Task<AuditRecord?> ReadAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Read a record within a tenant.
        /// </summary>
        /// <param name="tenantId">Tenant identifier.</param>
        /// <param name="id">Record identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Record, or null when missing or in another tenant.</returns>
        Task<AuditRecord?> ReadAsync(string tenantId, string id, CancellationToken token = default);

        /// <summary>
        /// Delete a record, within a tenant when one is given.
        /// </summary>
        /// <param name="tenantId">Tenant identifier, or null for any tenant (control plane).</param>
        /// <param name="id">Record identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True if one was deleted.</returns>
        Task<bool> DeleteAsync(string? tenantId, string id, CancellationToken token = default);

        /// <summary>
        /// Delete every record matching a filter. Set <see cref="AuditFilter.TenantId"/> to stay within a tenant.
        /// </summary>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records deleted.</returns>
        Task<int> DeleteByFilterAsync(AuditFilter filter, CancellationToken token = default);

        /// <summary>
        /// Delete old records.
        /// </summary>
        /// <param name="beforeUtc">Records created before this time are removed.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records deleted.</returns>
        Task<int> DeleteOlderThanAsync(DateTime beforeUtc, CancellationToken token = default);
    }
}
