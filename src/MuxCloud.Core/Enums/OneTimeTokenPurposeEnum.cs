namespace MuxCloud.Core.Enums
{
    /// <summary>
    /// What a one-time token is for.
    /// </summary>
    public enum OneTimeTokenPurposeEnum
    {
        /// <summary>
        /// Confirm an email address.
        /// </summary>
        EmailVerification = 0,

        /// <summary>
        /// Reset a password.
        /// </summary>
        PasswordReset = 1,

        /// <summary>
        /// Pick a tenant after signing in with several (POST /v3.0/api/auth/tenant).
        /// </summary>
        TenantSelection = 2,

        /// <summary>
        /// Finish signing in with an MFA code (POST /v3.0/api/auth/login/mfa).
        /// </summary>
        MfaChallenge = 3
    }
}
