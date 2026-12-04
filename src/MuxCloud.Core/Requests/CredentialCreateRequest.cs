namespace MuxCloud.Core.Requests
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// POST /v3.0/api/account/credentials: create an API key credential.
    /// </summary>
    public class CredentialCreateRequest
    {
        #region Public-Members

        /// <summary>
        /// Name, 1 to 100 characters.
        /// </summary>
        [JsonPropertyName("name")]
        public string? Name { get; set; } = null;

        /// <summary>
        /// Expiry in the future, or null for none.
        /// </summary>
        [JsonPropertyName("expiresUtc")]
        public DateTime? ExpiresUtc { get; set; } = null;

        #endregion
    }
}
