namespace MuxCloud.Core.Requests
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// POST /v3.0/api/auth/login/mfa: finish an MFA sign-in.
    /// </summary>
    public class LoginMfaRequest
    {
        #region Public-Members

        /// <summary>
        /// Challenge token from the 202 MfaRequired login answer.
        /// </summary>
        [JsonPropertyName("mfaToken")]
        public string? MfaToken { get; set; } = null;

        /// <summary>
        /// Six-digit authenticator code, or a recovery code.
        /// </summary>
        [JsonPropertyName("code")]
        public string? Code { get; set; } = null;

        /// <summary>
        /// web (cookies) or mobile (tokens in the body). Default web.
        /// </summary>
        [JsonPropertyName("client")]
        public string? Client { get; set; } = null;

        /// <summary>
        /// Device name, at most 100 characters, or null.
        /// </summary>
        [JsonPropertyName("deviceName")]
        public string? DeviceName { get; set; } = null;

        #endregion
    }
}
