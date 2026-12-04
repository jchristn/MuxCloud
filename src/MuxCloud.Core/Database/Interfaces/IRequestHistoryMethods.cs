namespace MuxCloud.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Request history data access.
    /// </summary>
    public interface IRequestHistoryMethods
    {
        /// <summary>
        /// Create an entry.
        /// </summary>
        /// <param name="entry">Entry to create.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Created entry.</returns>
        Task<RequestHistoryEntry> CreateAsync(RequestHistoryEntry entry, CancellationToken token = default);

        /// <summary>
        /// Read an entry.
        /// </summary>
        /// <param name="id">Entry identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entry, or null.</returns>
        Task<RequestHistoryEntry?> ReadAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Read an entry within a tenant.
        /// </summary>
        /// <param name="tenantId">Tenant identifier.</param>
        /// <param name="id">Entry identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entry, or null when missing or in another tenant.</returns>
        Task<RequestHistoryEntry?> ReadAsync(string tenantId, string id, CancellationToken token = default);

        /// <summary>
        /// Enumerate entries without bodies. Default order newest first; sort fields:
        /// <see cref="ListSorts.RequestHistory"/>. The time range comes from the filter.
        /// </summary>
        /// <param name="filter">Filter.</param>
        /// <param name="query">Paging and sort.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of entries.</returns>
        Task<PagedResult<RequestHistoryEntry>> EnumerateAsync(RequestHistoryFilter filter, ListQuery query, CancellationToken token = default);

        /// <summary>
        /// Delete an entry.
        /// </summary>
        /// <param name="id">Entry identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True if one was deleted.</returns>
        Task<bool> DeleteAsync(string id, CancellationToken token = default);

        /// <summary>
        /// Delete an entry within a tenant.
        /// </summary>
        /// <param name="tenantId">Tenant identifier.</param>
        /// <param name="id">Entry identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True if one was deleted.</returns>
        Task<bool> DeleteAsync(string tenantId, string id, CancellationToken token = default);

        /// <summary>
        /// Delete entries matching a filter.
        /// </summary>
        /// <param name="filter">Filter.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entries deleted.</returns>
        Task<int> DeleteByFilterAsync(RequestHistoryFilter filter, CancellationToken token = default);

        /// <summary>
        /// Aggregate entries into fixed-width time buckets in SQL. The filter's time range is replaced by the one given.
        /// </summary>
        /// <param name="filter">Filter (method, status, path, user, tenant).</param>
        /// <param name="fromUtc">Inclusive start.</param>
        /// <param name="toUtc">Exclusive end.</param>
        /// <param name="bucketSeconds">Bucket width in seconds, minimum 1.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One row per bucket that has entries, with <see cref="RequestHistoryBucket.BucketStartUtc"/> and
        /// <see cref="RequestHistoryBucket.BucketEndUtc"/> set; <see cref="RequestHistoryBucket.AverageDurationMs"/> is the bucket average.</returns>
        Task<List<RequestHistoryBucket>> SummarizeAsync(RequestHistoryFilter filter, DateTime fromUtc, DateTime toUtc, int bucketSeconds, CancellationToken token = default);

        /// <summary>
        /// Delete old entries.
        /// </summary>
        /// <param name="beforeUtc">Entries created before this time are removed.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Entries deleted.</returns>
        Task<int> DeleteOlderThanAsync(DateTime beforeUtc, CancellationToken token = default);
    }
}
