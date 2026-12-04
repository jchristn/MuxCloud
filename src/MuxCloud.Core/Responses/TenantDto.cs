namespace MuxCloud.Core.Responses
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A tenant as one of its members sees it.
    /// </summary>
    public class TenantDto
    {
        #region Public-Members

        /// <summary>
        /// Tenant identifier.
        /// </summary>
        [JsonPropertyName("tenantId")]
        public string TenantId { get; set; } = String.Empty;

        /// <summary>
        /// Name.
        /// </summary>
        [JsonPropertyName("name")]
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// The caller's role: owner, admin, member, or viewer.
        /// </summary>
        [JsonPropertyName("role")]
        public string Role { get; set; } = String.Empty;

        /// <summary>
        /// Whether this is the caller's personal tenant (one member; cannot be shared, left, or deleted).
        /// </summary>
        [JsonPropertyName("isPersonal")]
        public bool IsPersonal { get; set; } = false;

        /// <summary>
        /// When the caller joined.
        /// </summary>
        [JsonPropertyName("joinedUtc")]
        public DateTime JoinedUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
