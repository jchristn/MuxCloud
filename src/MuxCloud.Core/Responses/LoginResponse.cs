namespace MuxCloud.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Response of login and refresh.
    /// </summary>
    public class LoginResponse
    {
        #region Public-Members

        /// <summary>
        /// authenticated (a session was issued) or tenant_selection_required (pick a tenant with POST /v3.0/api/auth/tenant).
        /// </summary>
        [JsonPropertyName("status")]
        public string Status { get; set; } = "authenticated";

        /// <summary>
        /// Tenant the session acts in, or null when a tenant must be selected.
        /// </summary>
        [JsonPropertyName("tenant")]
        public TenantDto? Tenant { get; set; } = null;

        /// <summary>
        /// The user's tenants. Never null.
        /// </summary>
        [JsonPropertyName("tenants")]
        public List<TenantDto> Tenants { get; set; } = new List<TenantDto>();

        /// <summary>
        /// Selection token (tsl_..., valid 5 minutes) when status is tenant_selection_required, else null.
        /// </summary>
        [JsonPropertyName("tenantSelectionToken")]
        public string? TenantSelectionToken { get; set; } = null;

        /// <summary>
        /// When the selection token expires, or null.
        /// </summary>
        [JsonPropertyName("tenantSelectionExpiresUtc")]
        public DateTime? TenantSelectionExpiresUtc { get; set; } = null;

        /// <summary>
        /// Session identifier.
        /// </summary>
        [JsonPropertyName("sessionId")]
        public string SessionId { get; set; } = String.Empty;

        /// <summary>
        /// Signed-in user.
        /// </summary>
        [JsonPropertyName("user")]
        public UserDto User { get; set; } = new UserDto();

        /// <summary>
        /// Access token (mobile clients only).
        /// </summary>
        [JsonPropertyName("accessToken")]
        public string? AccessToken { get; set; } = null;

        /// <summary>
        /// Access token expiry.
        /// </summary>
        [JsonPropertyName("accessTokenExpiresUtc")]
        public DateTime AccessTokenExpiresUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Refresh token (mobile clients only).
        /// </summary>
        [JsonPropertyName("refreshToken")]
        public string? RefreshToken { get; set; } = null;

        /// <summary>
        /// Refresh token expiry.
        /// </summary>
        [JsonPropertyName("refreshTokenExpiresUtc")]
        public DateTime RefreshTokenExpiresUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
