namespace MuxCloud.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// What happened with signups and email in a period, for the administrators' daily digest.
    /// </summary>
    public class SignupDigest
    {
        #region Public-Members

        /// <summary>
        /// Start of the period, UTC, inclusive.
        /// </summary>
        public DateTime FromUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// End of the period, UTC, exclusive.
        /// </summary>
        public DateTime ToUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Accounts created, oldest first.
        /// </summary>
        public List<AuditRecord> SignedUp { get; set; } = new List<AuditRecord>();

        /// <summary>
        /// Accounts whose email was verified, oldest first.
        /// </summary>
        public List<AuditRecord> Verified { get; set; } = new List<AuditRecord>();

        /// <summary>
        /// Accounts deleted because they were not verified in time, oldest first.
        /// </summary>
        public List<AuditRecord> Expired { get; set; } = new List<AuditRecord>();

        /// <summary>
        /// Emails attempted, oldest first. The result is success when the provider accepted the message.
        /// </summary>
        public List<AuditRecord> Emails { get; set; } = new List<AuditRecord>();

        /// <summary>
        /// Signups refused because of their email domain.
        /// </summary>
        public long Refused { get; set; } = 0;

        #endregion
    }
}
