namespace MuxCloud.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A role and its effective permissions in a tenant.
    /// </summary>
    public class PermissionsResponse
    {
        #region Public-Members

        /// <summary>
        /// Tenant.
        /// </summary>
        [JsonPropertyName("tenantId")]
        public string TenantId { get; set; } = String.Empty;

        /// <summary>
        /// Tenant name.
        /// </summary>
        [JsonPropertyName("tenantName")]
        public string TenantName { get; set; } = String.Empty;

        /// <summary>
        /// User.
        /// </summary>
        [JsonPropertyName("userId")]
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Role.
        /// </summary>
        [JsonPropertyName("role")]
        public string Role { get; set; } = String.Empty;

        /// <summary>
        /// Permissions allowed, sorted. Never null.
        /// </summary>
        [JsonPropertyName("permissions")]
        public List<string> Permissions { get; set; } = new List<string>();

        #endregion
    }
}
