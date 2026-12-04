namespace MuxCloud.Core.Responses
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// An API key credential. The secret key is never returned after creation; secretLast4 identifies it.
    /// </summary>
    public class CredentialDto
    {
        #region Public-Members

        /// <summary>
        /// Credential identifier.
        /// </summary>
        [JsonPropertyName("id")]
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// Tenant it acts in.
        /// </summary>
        [JsonPropertyName("tenantId")]
        public string TenantId { get; set; } = String.Empty;

        /// <summary>
        /// User it acts as.
        /// </summary>
        [JsonPropertyName("userId")]
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Name.
        /// </summary>
        [JsonPropertyName("name")]
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Access key (access_...), sent as x-access-key.
        /// </summary>
        [JsonPropertyName("accessKey")]
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Last four characters of the secret key.
        /// </summary>
        [JsonPropertyName("secretLast4")]
        public string SecretLast4 { get; set; } = String.Empty;

        /// <summary>
        /// Expiry, or null for none.
        /// </summary>
        [JsonPropertyName("expiresUtc")]
        public DateTime? ExpiresUtc { get; set; } = null;

        /// <summary>
        /// Last successful use (to the minute), or null.
        /// </summary>
        [JsonPropertyName("lastUsedUtc")]
        public DateTime? LastUsedUtc { get; set; } = null;

        /// <summary>
        /// When it was revoked, or null.
        /// </summary>
        [JsonPropertyName("revokedUtc")]
        public DateTime? RevokedUtc { get; set; } = null;

        /// <summary>
        /// When it was created.
        /// </summary>
        [JsonPropertyName("createdUtc")]
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
