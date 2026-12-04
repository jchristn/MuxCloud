namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// A user's membership of a tenant with one role. Users are global identities; a membership is what lets them act in a tenant.
    /// </summary>
    public class TenantMembership
    {
        #region Public-Members

        /// <summary>
        /// Membership identifier (prefix tmb_).
        /// </summary>
        public string Id { get; set; } = IdGenerator.NewId(Constants.MembershipPrefix);

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId { get; set; } = String.Empty;

        /// <summary>
        /// User.
        /// </summary>
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Role name, one of the built-in tenant roles: owner, admin, member, or viewer. Default member.
        /// </summary>
        public string Role { get; set; } = "member";

        /// <summary>
        /// Whether the membership is in force.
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
