namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// The caller is authenticated but may not perform the operation. Maps to 403. Carries the AUTHENTICATION.md
    /// denial fields; each is null (and omitted from the response) when the server could not determine it. The fields
    /// never list the permissions the caller does hold.
    /// </summary>
    public class AccessDeniedException : MuxCloudException
    {
        #region Public-Members

        /// <summary>
        /// Short human-readable reason, or null.
        /// </summary>
        public string? Reason { get; init; } = null;

        /// <summary>
        /// Scope the request needed, or null.
        /// </summary>
        public string? RequiredScope { get; init; } = null;

        /// <summary>
        /// Permission the request needed, for example admin, or null.
        /// </summary>
        public string? RequiredPermission { get; init; } = null;

        /// <summary>
        /// Classified request type, or null.
        /// </summary>
        public string? RequestType { get; init; } = null;

        /// <summary>
        /// Tenant the request addressed, or null.
        /// </summary>
        public string? TenantId { get; init; } = null;

        /// <summary>
        /// Resource the request addressed, or null.
        /// </summary>
        public string? ResourceId { get; init; } = null;

        /// <summary>
        /// Authorization result for the audit record: DeniedExplicit when a role denies the permission, DeniedImplicit when
        /// nothing allows it. Null means DeniedImplicit.
        /// </summary>
        public string? AuthzResult { get; init; } = null;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate with <see cref="ErrorCodes.Forbidden"/>.
        /// </summary>
        /// <param name="message">Message.</param>
        public AccessDeniedException(string message = "You do not have access to this resource.") : base(ErrorCodes.Forbidden, message)
        {
        }

        /// <summary>
        /// Instantiate with a specific code, for example <see cref="ErrorCodes.AccountDisabled"/>.
        /// </summary>
        /// <param name="errorCode">Error code.</param>
        /// <param name="message">Message.</param>
        public AccessDeniedException(string errorCode, string message) : base(errorCode, message)
        {
        }

        #endregion
    }
}
