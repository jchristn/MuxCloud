namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// A security or administrative event.
    /// </summary>
    public class AuditRecord
    {
        #region Public-Members

        /// <summary>
        /// Audit identifier (prefix aud_).
        /// </summary>
        public string Id { get; set; } = IdGenerator.NewId(Constants.AuditPrefix);

        /// <summary>
        /// Tenant, or empty for system events.
        /// </summary>
        public string TenantId { get; set; } = String.Empty;

        /// <summary>
        /// Acting or affected user, or empty.
        /// </summary>
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Event type, for example auth.login.
        /// </summary>
        public string EventType { get; set; } = String.Empty;

        /// <summary>
        /// success, failure, or denied.
        /// </summary>
        public string Result { get; set; } = "success";

        /// <summary>
        /// Failure or denial reason.
        /// </summary>
        public string Reason { get; set; } = String.Empty;

        /// <summary>
        /// Resource type, for example machine.
        /// </summary>
        public string ResourceType { get; set; } = String.Empty;

        /// <summary>
        /// Resource identifier.
        /// </summary>
        public string ResourceId { get; set; } = String.Empty;

        /// <summary>
        /// Requester IP.
        /// </summary>
        public string SourceIp { get; set; } = String.Empty;

        /// <summary>
        /// Requester user agent.
        /// </summary>
        public string UserAgent { get; set; } = String.Empty;

        /// <summary>
        /// Request correlation identifier.
        /// </summary>
        public string RequestId { get; set; } = String.Empty;

        /// <summary>
        /// Human-readable detail (never secrets).
        /// </summary>
        public string Message { get; set; } = String.Empty;

        /// <summary>
        /// Creation time, UTC.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Correlation identifier (X-Correlation-Id, else the request identifier), or empty.
        /// </summary>
        public string CorrelationId { get; set; } = String.Empty;

        /// <summary>
        /// W3C trace identifier from the traceparent header, or empty.
        /// </summary>
        public string TraceId { get; set; } = String.Empty;

        /// <summary>
        /// How the caller authenticated (None, Cookie, Bearer, Ticket, MachineProof), or empty.
        /// </summary>
        public string AuthScheme { get; set; } = String.Empty;

        /// <summary>
        /// Principal type (User, Administrator, Machine, Anonymous), or empty.
        /// </summary>
        public string PrincipalType { get; set; } = String.Empty;

        /// <summary>
        /// Session identifier when resolvable, or empty.
        /// </summary>
        public string SessionId { get; set; } = String.Empty;

        /// <summary>
        /// HTTP method, or empty.
        /// </summary>
        public string Method { get; set; } = String.Empty;

        /// <summary>
        /// URL path without the query string, or empty.
        /// </summary>
        public string Path { get; set; } = String.Empty;

        /// <summary>
        /// Classified request type (the route template), or empty.
        /// </summary>
        public string RequestType { get; set; } = String.Empty;

        /// <summary>
        /// Authentication result: Success, NotFound, Inactive, Invalid, or empty.
        /// </summary>
        public string AuthnResult { get; set; } = String.Empty;

        /// <summary>
        /// Authorization result: Permitted, DeniedExplicit, DeniedImplicit, NotFound, Conflict, or empty.
        /// </summary>
        public string AuthzResult { get; set; } = String.Empty;

        /// <summary>
        /// Permission the request needed, or empty.
        /// </summary>
        public string RequiredPermission { get; set; } = String.Empty;

        /// <summary>
        /// HTTP status code of the response, or 0.
        /// </summary>
        public int StatusCode { get; set; } = 0;

        #endregion
    }
}
