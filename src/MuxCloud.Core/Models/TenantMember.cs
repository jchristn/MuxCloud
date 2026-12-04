namespace MuxCloud.Core.Models
{
    using System;

    /// <summary>
    /// A tenant membership joined with the member's profile, for member lists.
    /// </summary>
    public class TenantMember
    {
        #region Public-Members

        /// <summary>
        /// Membership.
        /// </summary>
        public TenantMembership Membership { get; set; } = new TenantMembership();

        /// <summary>
        /// Member's email address.
        /// </summary>
        public string Email { get; set; } = String.Empty;

        /// <summary>
        /// Member's first name.
        /// </summary>
        public string FirstName { get; set; } = String.Empty;

        /// <summary>
        /// Member's last name.
        /// </summary>
        public string LastName { get; set; } = String.Empty;

        #endregion
    }
}
