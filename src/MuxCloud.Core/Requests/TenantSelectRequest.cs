namespace MuxCloud.Core.Requests
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// POST /v3.0/api/auth/tenant: pick a tenant after sign-in (with the selection token) or switch tenant (signed in).
    /// </summary>
    public class TenantSelectRequest
    {
        #region Public-Members

        /// <summary>
        /// Tenant.
        /// </summary>
        [JsonPropertyName("tenantId")]
        public string? TenantId { get; set; } = null;

        /// <summary>
        /// Selection token from the tenant_selection_required login answer; null when switching while signed in.
        /// </summary>
        [JsonPropertyName("tenantSelectionToken")]
        public string? TenantSelectionToken { get; set; } = null;

        /// <summary>
        /// web or mobile, when selecting after sign-in. Default web.
        /// </summary>
        [JsonPropertyName("client")]
        public string? Client { get; set; } = null;

        /// <summary>
        /// Device name, at most 100 characters, when selecting after sign-in.
        /// </summary>
        [JsonPropertyName("deviceName")]
        public string? DeviceName { get; set; } = null;

        #endregion
    }
}
