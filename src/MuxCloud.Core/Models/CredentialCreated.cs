namespace MuxCloud.Core.Models
{
    using System;

    /// <summary>
    /// A new API key credential with its secret key, which is returned only here.
    /// </summary>
    public class CredentialCreated
    {
        #region Public-Members

        /// <summary>
        /// Credential.
        /// </summary>
        public Credential Credential { get; set; } = new Credential();

        /// <summary>
        /// Secret key (secret_...), shown once.
        /// </summary>
        public string SecretKey { get; set; } = String.Empty;

        #endregion
    }
}
