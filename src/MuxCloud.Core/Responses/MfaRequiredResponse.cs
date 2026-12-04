namespace MuxCloud.Core.Responses
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// 202 answer to a sign-in whose account uses MFA: finish with POST /v3.0/api/auth/login/mfa.
    /// </summary>
    public class MfaRequiredResponse
    {
        #region Public-Members

        /// <summary>
        /// Always MfaRequired.
        /// </summary>
        [JsonPropertyName("code")]
        public string Code { get; set; } = "MfaRequired";

        /// <summary>
        /// Message.
        /// </summary>
        [JsonPropertyName("message")]
        public string Message { get; set; } = "Enter the code from your authenticator app, or a recovery code.";

        /// <summary>
        /// Challenge token (mfc_...), valid 5 minutes.
        /// </summary>
        [JsonPropertyName("mfaToken")]
        public string MfaToken { get; set; } = String.Empty;

        /// <summary>
        /// When the challenge expires.
        /// </summary>
        [JsonPropertyName("expiresUtc")]
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
