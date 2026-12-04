namespace MuxCloud.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Filter for machine queries.
    /// </summary>
    public class MachineFilter
    {
        #region Public-Members

        /// <summary>
        /// Tenant, or null for any (admin only).
        /// </summary>
        public string? TenantId { get; set; } = null;

        /// <summary>
        /// Owning user, or null.
        /// </summary>
        public string? UserId { get; set; } = null;

        /// <summary>
        /// Case-insensitive substring of the name or host name, or null.
        /// </summary>
        public string? NameContains { get; set; } = null;

        /// <summary>
        /// Whether to include revoked machines.
        /// </summary>
        public bool IncludeRevoked { get; set; } = false;

        /// <summary>
        /// True for machines with a live tunnel, false for the rest, or null for both. Applied in SQL before paging,
        /// against <see cref="OnlineIds"/>.
        /// </summary>
        public bool? Online { get; set; } = null;

        /// <summary>
        /// Identifiers of the machines with a live tunnel on this node, used by <see cref="Online"/> and the online sort.
        /// Null means none are online.
        /// </summary>
        public IReadOnlyCollection<string>? OnlineIds { get; set; } = null;

        #endregion
    }
}
