namespace MuxCloud.Core.Authorization
{
    /// <summary>
    /// Who may perform an operation.
    /// </summary>
    public enum OperationAccessEnum
    {
        /// <summary>
        /// Anyone; the route authenticates by its own means (a password, a token, or a proof) when it needs to.
        /// </summary>
        Anonymous = 0,

        /// <summary>
        /// Any signed-in user, whatever their role: their own profile, sessions, MFA, tenants, and invitations.
        /// </summary>
        Authenticated = 1,

        /// <summary>
        /// A signed-in member of the session's tenant whose role grants the operation's permission.
        /// </summary>
        Tenant = 2,

        /// <summary>
        /// A system administrator (the system role, outside tenants).
        /// </summary>
        System = 3,

        /// <summary>
        /// An enrolled machine, authenticated by its tunnel proof.
        /// </summary>
        Machine = 4
    }
}
