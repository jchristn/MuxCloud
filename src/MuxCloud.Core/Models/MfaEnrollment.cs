namespace MuxCloud.Core.Models
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A started MFA enrollment: the secret to add to an authenticator app, shown once.
    /// </summary>
    public class MfaEnrollment
    {
        #region Public-Members

        /// <summary>
        /// Base32 TOTP secret, for typing in by hand.
        /// </summary>
        [JsonPropertyName("secret")]
        public string Secret { get; set; } = String.Empty;

        /// <summary>
        /// otpauth URI, for a QR code.
        /// </summary>
        [JsonPropertyName("otpauthUri")]
        public string OtpauthUri { get; set; } = String.Empty;

        #endregion
    }
}
