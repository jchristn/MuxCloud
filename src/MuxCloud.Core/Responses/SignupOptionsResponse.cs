namespace MuxCloud.Core.Responses
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What a signup form needs to know before it is submitted.
    /// </summary>
    public class SignupOptionsResponse
    {
        #region Public-Members

        /// <summary>
        /// Cloudflare Turnstile site key, or null when signup needs no CAPTCHA.
        /// </summary>
        [JsonPropertyName("captchaSiteKey")]
        [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
        public string? CaptchaSiteKey { get; set; } = null;

        #endregion
    }
}
