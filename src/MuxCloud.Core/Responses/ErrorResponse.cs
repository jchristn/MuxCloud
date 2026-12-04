namespace MuxCloud.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Error body for every failed REST call: <c>{ code, message, requestId, errors? }</c> plus optional detail and
    /// AUTHENTICATION.md denial fields. Null members are omitted from the JSON.
    /// </summary>
    public class ErrorResponse
    {
        #region Public-Members

        /// <summary>
        /// Stable error code clients localize, for example NotFound. Never null.
        /// </summary>
        [JsonPropertyName("code")]
        public string Code
        {
            get { return _Code; }
            set { _Code = value ?? String.Empty; }
        }

        /// <summary>
        /// English message, shown when the client has no translation. Never null.
        /// </summary>
        [JsonPropertyName("message")]
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? String.Empty; }
        }

        /// <summary>
        /// Request identifier, also sent as the X-Request-Id header, or null outside a request.
        /// </summary>
        [JsonPropertyName("requestId")]
        public string? RequestId { get; set; } = null;

        /// <summary>
        /// Per-field validation errors, or null.
        /// </summary>
        [JsonPropertyName("errors")]
        public List<FieldError>? Errors { get; set; } = null;

        /// <summary>
        /// The field the error is about, or null.
        /// </summary>
        [JsonPropertyName("field")]
        public string? Field { get; set; } = null;

        /// <summary>
        /// Finer-grained stable code under <see cref="Code"/>, or null.
        /// </summary>
        [JsonPropertyName("detailCode")]
        public string? DetailCode { get; set; } = null;

        /// <summary>
        /// Interpolation values for the localized detail text, or null.
        /// </summary>
        [JsonPropertyName("args")]
        public IReadOnlyDictionary<string, string>? Args { get; set; } = null;

        /// <summary>
        /// Seconds before retrying (429 and some 503 answers), or null. Matches the Retry-After header.
        /// </summary>
        [JsonPropertyName("retryAfterSeconds")]
        public int? RetryAfterSeconds { get; set; } = null;

        /// <summary>
        /// Denials (403): short reason, or null.
        /// </summary>
        [JsonPropertyName("reason")]
        public string? Reason { get; set; } = null;

        /// <summary>
        /// Denials (403): the scope the request needed, or null.
        /// </summary>
        [JsonPropertyName("requiredScope")]
        public string? RequiredScope { get; set; } = null;

        /// <summary>
        /// Denials (403): the permission the request needed, or null.
        /// </summary>
        [JsonPropertyName("requiredPermission")]
        public string? RequiredPermission { get; set; } = null;

        /// <summary>
        /// Denials (403): the classified request type, or null.
        /// </summary>
        [JsonPropertyName("requestType")]
        public string? RequestType { get; set; } = null;

        /// <summary>
        /// Denials (403): the tenant the request addressed, when known, or null.
        /// </summary>
        [JsonPropertyName("tenantId")]
        public string? TenantId { get; set; } = null;

        /// <summary>
        /// Denials (403): the resource the request addressed, when known, or null.
        /// </summary>
        [JsonPropertyName("resourceId")]
        public string? ResourceId { get; set; } = null;

        #endregion

        #region Private-Members

        private string _Code = String.Empty;
        private string _Message = String.Empty;

        #endregion
    }
}
