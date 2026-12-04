namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// An invitation to join a tenant with a role, sent by email. Single use and expiring.
    /// </summary>
    public class Invitation
    {
        #region Public-Members

        /// <summary>
        /// Invitation identifier (prefix inv_).
        /// </summary>
        public string Id { get; set; } = IdGenerator.NewId(Constants.InvitationPrefix);

        /// <summary>
        /// Tenant the invitation is for.
        /// </summary>
        public string TenantId { get; set; } = String.Empty;

        /// <summary>
        /// Invited address as entered.
        /// </summary>
        public string Email { get; set; } = String.Empty;

        /// <summary>
        /// Lower-case trimmed address; only the user with this email may accept.
        /// </summary>
        public string EmailNormalized { get; set; } = String.Empty;

        /// <summary>
        /// Role granted on acceptance. Default member.
        /// </summary>
        public string Role { get; set; } = "member";

        /// <summary>
        /// User who sent the invitation.
        /// </summary>
        public string InvitedByUserId { get; set; } = String.Empty;

        /// <summary>
        /// pending, accepted, declined, or revoked. Default pending.
        /// </summary>
        public string Status { get; set; } = "pending";

        /// <summary>
        /// When the invitation stops being acceptable, UTC.
        /// </summary>
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When it was accepted, or null.
        /// </summary>
        public DateTime? AcceptedUtc { get; set; } = null;

        /// <summary>
        /// User who accepted, or empty.
        /// </summary>
        public string AcceptedByUserId { get; set; } = String.Empty;

        /// <summary>
        /// Whether the invitation is still pending.
        /// </summary>
        public bool Active { get; set; } = true;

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
