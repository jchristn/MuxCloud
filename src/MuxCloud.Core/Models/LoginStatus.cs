namespace MuxCloud.Core.Models
{
    /// <summary>
    /// Values of <see cref="LoginResult.Status"/> and the login response's status.
    /// </summary>
    public static class LoginStatus
    {
        #region Public-Members

        /// <summary>
        /// A session was issued.
        /// </summary>
        public const string Authenticated = "authenticated";

        /// <summary>
        /// The user belongs to several tenants: pick one with POST /v3.0/api/auth/tenant.
        /// </summary>
        public const string TenantSelectionRequired = "tenant_selection_required";

        /// <summary>
        /// The account uses MFA: finish with POST /v3.0/api/auth/login/mfa.
        /// </summary>
        public const string MfaRequired = "mfa_required";

        #endregion
    }
}
