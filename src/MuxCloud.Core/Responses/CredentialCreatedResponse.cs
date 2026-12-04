namespace MuxCloud.Core.Responses
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A new API key credential. The secret key appears only in this response.
    /// </summary>
    public class CredentialCreatedResponse
    {
        #region Public-Members

        /// <summary>
        /// Credential.
        /// </summary>
        [JsonPropertyName("credential")]
        public CredentialDto Credential { get; set; } = new CredentialDto();

        /// <summary>
        /// Secret key (secret_...). Store it now; it is never shown again.
        /// </summary>
        [JsonPropertyName("secretKey")]
        public string SecretKey { get; set; } = String.Empty;

        #endregion
    }
}
