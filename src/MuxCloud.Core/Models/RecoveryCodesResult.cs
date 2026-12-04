namespace MuxCloud.Core.Models
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// New MFA recovery codes, shown once. Each works once in place of an authenticator code.
    /// </summary>
    public class RecoveryCodesResult
    {
        #region Public-Members

        /// <summary>
        /// Codes. Never null.
        /// </summary>
        [JsonPropertyName("recoveryCodes")]
        public List<string> RecoveryCodes { get; set; } = new List<string>();

        #endregion
    }
}
