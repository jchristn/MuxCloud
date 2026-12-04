namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// An API key credential: an access key and a secret key that act as one user within one tenant. The secret is stored encrypted and shown once.
    /// </summary>
    public class Credential
    {
        #region Public-Members

        /// <summary>
        /// Credential identifier (prefix crd_).
        /// </summary>
        public string Id { get; set; } = IdGenerator.NewId(Constants.CredentialPrefix);

        /// <summary>
        /// Tenant the credential acts in.
        /// </summary>
        public string TenantId { get; set; } = String.Empty;

        /// <summary>
        /// User the credential acts as.
        /// </summary>
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Label chosen by the user.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Access key (prefix access_), sent with every request.
        /// </summary>
        public string AccessKey { get; set; } = String.Empty;

        /// <summary>
        /// Secret key, AES-256-GCM encrypted.
        /// </summary>
        public string SecretEncrypted { get; set; } = String.Empty;

        /// <summary>
        /// Last four characters of the secret key, for display.
        /// </summary>
        public string SecretLast4 { get; set; } = String.Empty;

        /// <summary>
        /// Expiry, or null for none.
        /// </summary>
        public DateTime? ExpiresUtc { get; set; } = null;

        /// <summary>
        /// Last successful use, or null.
        /// </summary>
        public DateTime? LastUsedUtc { get; set; } = null;

        /// <summary>
        /// When the credential was revoked, or null.
        /// </summary>
        public DateTime? RevokedUtc { get; set; } = null;

        /// <summary>
        /// Whether the credential works. False once revoked.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Protected from deletion.
        /// </summary>
        public bool IsProtected { get; set; } = false;

        /// <summary>
        /// Creation time, UTC.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Last update time, UTC.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
