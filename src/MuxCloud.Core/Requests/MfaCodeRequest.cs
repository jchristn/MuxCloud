namespace MuxCloud.Core.Requests
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// An MFA step that needs a current code.
    /// </summary>
    public class MfaCodeRequest
    {
        #region Public-Members

        /// <summary>
        /// Six-digit authenticator code (or, where accepted, a recovery code).
        /// </summary>
        [JsonPropertyName("code")]
        public string? Code { get; set; } = null;

        #endregion
    }
}
