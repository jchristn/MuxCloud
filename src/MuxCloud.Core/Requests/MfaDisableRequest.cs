namespace MuxCloud.Core.Requests
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// POST /v3.0/api/account/mfa/disable: turn MFA off.
    /// </summary>
    public class MfaDisableRequest
    {
        #region Public-Members

        /// <summary>
        /// Current password.
        /// </summary>
        [JsonPropertyName("password")]
        public string? Password { get; set; } = null;

        /// <summary>
        /// Authenticator code or recovery code.
        /// </summary>
        [JsonPropertyName("code")]
        public string? Code { get; set; } = null;

        #endregion
    }
}
