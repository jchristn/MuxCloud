namespace MuxCloud.Core.Models
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// A user's MFA state.
    /// </summary>
    public class MfaStatus
    {
        #region Public-Members

        /// <summary>
        /// Whether sign-in asks for a code.
        /// </summary>
        [JsonPropertyName("enabled")]
        public bool Enabled { get; set; } = false;

        /// <summary>
        /// Whether an enrollment was started and not yet confirmed.
        /// </summary>
        [JsonPropertyName("pending")]
        public bool Pending { get; set; } = false;

        /// <summary>
        /// Unused recovery codes.
        /// </summary>
        [JsonPropertyName("recoveryCodesRemaining")]
        public long RecoveryCodesRemaining { get; set; } = 0;

        #endregion
    }
}
