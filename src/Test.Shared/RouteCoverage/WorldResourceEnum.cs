namespace Test.Shared.RouteCoverage
{
    /// <summary>
    /// A record in the route coverage world (<see cref="RouteCoverageWorld"/>) that a probe puts in a path or query.
    /// "Other" records belong to the other tenant (or the other tenant's owner); the caller never may reach them.
    /// </summary>
    public enum WorldResourceEnum
    {
        /// <summary>
        /// The caller's own tenant.
        /// </summary>
        OwnTenant = 0,

        /// <summary>
        /// The other tenant.
        /// </summary>
        OtherTenant = 1,

        /// <summary>
        /// The other tenant's owner, who is not a member of the caller's tenant.
        /// </summary>
        OtherUser = 2,

        /// <summary>
        /// A machine enrolled in the other tenant.
        /// </summary>
        OtherMachine = 3,

        /// <summary>
        /// An API key credential in the other tenant.
        /// </summary>
        OtherCredential = 4,

        /// <summary>
        /// A push device registered in the other tenant.
        /// </summary>
        OtherDevice = 5,

        /// <summary>
        /// A pending invitation to the other tenant, addressed to someone other than the caller.
        /// </summary>
        OtherInvitation = 6,

        /// <summary>
        /// An audit record of the other tenant.
        /// </summary>
        OtherAuditRecord = 7,

        /// <summary>
        /// A request-history entry of the other tenant.
        /// </summary>
        OtherRequest = 8,

        /// <summary>
        /// A session of the other tenant's owner.
        /// </summary>
        OtherSession = 9,

        /// <summary>
        /// The event type of the other tenant's audit record, for a delete-by-filter that must not reach it.
        /// </summary>
        OtherAuditEventType = 10
    }
}
