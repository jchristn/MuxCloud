namespace MuxCloud.Core.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Telemetry;

    /// <summary>
    /// The audit store's service handle: writes records (failures never break the request that caused them), and reads,
    /// searches, and deletes them. Tenant-scoped calls never cross tenants; a null tenant is the control plane.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class AuditService
    {
        #region Public-Members

        /// <summary>
        /// Called with a message when a write fails, or null.
        /// </summary>
        public Action<string>? OnError { get; set; } = null;

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Db;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public AuditService(DatabaseDriverBase db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Write a record (best effort).
        /// </summary>
        /// <param name="eventType">Event type, for example auth.login.</param>
        /// <param name="result">success, failure, or denied.</param>
        /// <param name="tenantId">Tenant, or empty.</param>
        /// <param name="userId">User, or empty.</param>
        /// <param name="resourceType">Resource type, or empty.</param>
        /// <param name="resourceId">Resource identifier, or empty.</param>
        /// <param name="sourceIp">Requester IP, or empty.</param>
        /// <param name="message">Detail; never secrets.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task WriteAsync(string eventType, string result, string? tenantId, string? userId, string? resourceType, string? resourceId, string? sourceIp, string? message, CancellationToken token = default)
        {
            AuditRecord record = new AuditRecord
            {
                EventType = eventType ?? String.Empty,
                Result = result ?? "success",
                TenantId = tenantId ?? String.Empty,
                UserId = userId ?? String.Empty,
                ResourceType = resourceType ?? String.Empty,
                ResourceId = resourceId ?? String.Empty,
                SourceIp = sourceIp ?? String.Empty,
                Message = message ?? String.Empty
            };
            await WriteAsync(record, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Write a fully populated record (best effort). Text fields are cut to their column sizes.
        /// </summary>
        /// <param name="record">Record.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">record is null.</exception>
        public async Task WriteAsync(AuditRecord record, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(record);
            AuthMetrics.AuditEvent(record.EventType, record.Result);
            try
            {
                record.EventType = Truncate(record.EventType, 100);
                record.Result = Truncate(record.Result, 20);
                record.Reason = Truncate(record.Reason, 500);
                record.ResourceType = Truncate(record.ResourceType, 50);
                record.ResourceId = Truncate(record.ResourceId, 64);
                record.SourceIp = Truncate(record.SourceIp, 64);
                record.UserAgent = Truncate(record.UserAgent, 500);
                record.RequestId = Truncate(record.RequestId, 64);
                record.Message = Truncate(record.Message, 1000);
                record.CorrelationId = Truncate(record.CorrelationId, 64);
                record.TraceId = Truncate(record.TraceId, 64);
                record.AuthScheme = Truncate(record.AuthScheme, 32);
                record.PrincipalType = Truncate(record.PrincipalType, 32);
                record.SessionId = Truncate(record.SessionId, 64);
                record.Method = Truncate(record.Method, 16);
                record.Path = Truncate(record.Path, 512);
                record.RequestType = Truncate(record.RequestType, 200);
                record.AuthnResult = Truncate(record.AuthnResult, 32);
                record.AuthzResult = Truncate(record.AuthzResult, 32);
                record.RequiredPermission = Truncate(record.RequiredPermission, 100);
                await _Db.Audit.CreateAsync(record, token).ConfigureAwait(false);
            }
            catch (Exception e) when (!(e is OperationCanceledException))
            {
                OnError?.Invoke("audit write failed for " + record.EventType + ": " + e.Message);
            }
        }

        /// <summary>
        /// Read a record.
        /// </summary>
        /// <param name="tenantId">Tenant to stay within, or null for any tenant (control plane).</param>
        /// <param name="id">Record identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Record, or null.</returns>
        public Task<AuditRecord?> ReadAsync(string? tenantId, string id, CancellationToken token = default)
        {
            return tenantId == null ? _Db.Audit.ReadAsync(id, token) : _Db.Audit.ReadAsync(tenantId, id, token);
        }

        /// <summary>
        /// Search records. Default order newest first. Set <see cref="AuditFilter.TenantId"/> to stay within a tenant.
        /// </summary>
        /// <param name="filter">Filter.</param>
        /// <param name="query">Paging and sort.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of records.</returns>
        public Task<PagedResult<AuditRecord>> EnumerateAsync(AuditFilter filter, ListQuery query, CancellationToken token = default)
        {
            return _Db.Audit.EnumerateAsync(filter, query, token);
        }

        /// <summary>
        /// Delete a record.
        /// </summary>
        /// <param name="tenantId">Tenant to stay within, or null for any tenant (control plane).</param>
        /// <param name="id">Record identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True if one was deleted.</returns>
        public Task<bool> DeleteAsync(string? tenantId, string id, CancellationToken token = default)
        {
            return _Db.Audit.DeleteAsync(tenantId, id, token);
        }

        /// <summary>
        /// Delete every record matching a filter.
        /// </summary>
        /// <param name="filter">Filter; set <see cref="AuditFilter.TenantId"/> to stay within a tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records deleted.</returns>
        public Task<int> DeleteByFilterAsync(AuditFilter filter, CancellationToken token = default)
        {
            return _Db.Audit.DeleteByFilterAsync(filter, token);
        }

        /// <summary>
        /// Delete records older than a cutoff, for retention.
        /// </summary>
        /// <param name="beforeUtc">Records created before this time are removed.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records deleted.</returns>
        public Task<int> DeleteOlderThanAsync(DateTime beforeUtc, CancellationToken token = default)
        {
            return _Db.Audit.DeleteOlderThanAsync(beforeUtc, token);
        }

        #endregion

        #region Private-Methods

        private static string Truncate(string? value, int max)
        {
            if (String.IsNullOrEmpty(value)) return String.Empty;
            return value.Length <= max ? value : value.Substring(0, max);
        }

        #endregion
    }
}
