namespace MuxCloud.Core.Requests
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Body of PUT /v3.0/api/account.
    /// </summary>
    public class UpdateProfileRequest
    {
        #region Public-Members

        /// <summary>
        /// First name; null leaves it unchanged.
        /// </summary>
        [JsonPropertyName("firstName")]
        public string? FirstName { get; set; } = null;

        /// <summary>
        /// Last name; null leaves it unchanged.
        /// </summary>
        [JsonPropertyName("lastName")]
        public string? LastName { get; set; } = null;

        /// <summary>
        /// Preferred locale for email, one of the 12 supported codes or a regional tag of one (pt-BR stores pt); null leaves
        /// it unchanged. An unsupported value is rejected with 400.
        /// </summary>
        [JsonPropertyName("locale")]
        public string? Locale { get; set; } = null;

        #endregion
    }
}
