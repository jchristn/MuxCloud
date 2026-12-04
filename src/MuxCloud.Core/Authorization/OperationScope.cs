namespace MuxCloud.Core.Authorization
{
    using System;

    /// <summary>
    /// What one operation is and who may perform it.
    /// Thread safety: immutable after construction.
    /// </summary>
    public class OperationScope
    {
        #region Public-Members

        /// <summary>
        /// Operation.
        /// </summary>
        public RequestTypeEnum RequestType { get; }

        /// <summary>
        /// HTTP method; ANY for the relay, WS for a WebSocket, EVENT for an events-socket message, TUNNEL for a tunnel message.
        /// </summary>
        public string Method { get; }

        /// <summary>
        /// Route template, or the event or tunnel message type.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Who may perform it.
        /// </summary>
        public OperationAccessEnum Access { get; }

        /// <summary>
        /// Permission the caller's role must grant, or null when <see cref="Access"/> alone decides. For machine operations
        /// the ".own" permission is the route's gate; the service then requires the "any" permission for machines
        /// someone else enrolled.
        /// </summary>
        public string? Permission { get; }

        /// <summary>
        /// Whether only a signed-in session (not an API key credential) may perform it: account security, tenant
        /// lifecycle, and billing.
        /// </summary>
        public bool SessionOnly { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="requestType">Operation.</param>
        /// <param name="method">Method.</param>
        /// <param name="path">Path or message type.</param>
        /// <param name="access">Access.</param>
        /// <param name="permission">Permission, or null.</param>
        /// <param name="sessionOnly">Whether credentials are refused.</param>
        /// <exception cref="ArgumentNullException">method or path is null.</exception>
        public OperationScope(RequestTypeEnum requestType, string method, string path, OperationAccessEnum access, string? permission, bool sessionOnly)
        {
            RequestType = requestType;
            Method = method ?? throw new ArgumentNullException(nameof(method));
            Path = path ?? throw new ArgumentNullException(nameof(path));
            Access = access;
            Permission = permission;
            SessionOnly = sessionOnly;
        }

        #endregion
    }
}
