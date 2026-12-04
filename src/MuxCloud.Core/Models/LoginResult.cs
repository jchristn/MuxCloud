namespace MuxCloud.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Outcome of a successful login or refresh.
    /// </summary>
    public class LoginResult
    {
        #region Public-Members

        /// <summary>
        /// Outcome: <see cref="LoginStatus.Authenticated"/> (a session was issued),
        /// <see cref="LoginStatus.TenantSelectionRequired"/>, or <see cref="LoginStatus.MfaRequired"/>.
        /// </summary>
        public string Status { get; set; } = LoginStatus.Authenticated;

        /// <summary>
        /// Tenant the session acts in, when authenticated.
        /// </summary>
        public UserTenant? Tenant { get; set; } = null;

        /// <summary>
        /// The user's active tenants (empty for MfaRequired). Never null.
        /// </summary>
        public List<UserTenant> Tenants { get; set; } = new List<UserTenant>();

        /// <summary>
        /// Tenant selection or MFA challenge token, for the next sign-in step; null when authenticated.
        /// </summary>
        public string? StepToken { get; set; } = null;

        /// <summary>
        /// When <see cref="StepToken"/> expires.
        /// </summary>
        public DateTime? StepTokenExpiresUtc { get; set; } = null;

        /// <summary>
        /// User.
        /// </summary>
        public User User { get; set; } = new User();

        /// <summary>
        /// Session.
        /// </summary>
        public AuthSession Session { get; set; } = new AuthSession();

        /// <summary>
        /// Access token.
        /// </summary>
        public string AccessToken { get; set; } = String.Empty;

        /// <summary>
        /// Access token expiry.
        /// </summary>
        public DateTime AccessTokenExpiresUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Refresh token.
        /// </summary>
        public string RefreshToken { get; set; } = String.Empty;

        /// <summary>
        /// Refresh token expiry.
        /// </summary>
        public DateTime RefreshTokenExpiresUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
