namespace MuxCloud.Server.Http
{
    using System;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Per-request state: caller identity, correlation, and what request history may capture. Stored in
    /// <c>HttpContextBase.Metadata</c>.
    /// </summary>
    public class RequestContext
    {
        #region Public-Members

        /// <summary>
        /// Request identifier (prefix req_).
        /// </summary>
        public string RequestId { get; } = IdGenerator.NewId(MuxCloud.Core.Constants.RequestPrefix);

        /// <summary>
        /// Correlation identifier: the caller's X-Correlation-Id when it is 1 to 128 characters of letters, digits, and
        /// <c>.-_:</c>, else <see cref="RequestId"/>. Echoed in the X-Correlation-Id response header. Never null.
        /// </summary>
        public string CorrelationId { get; set; } = String.Empty;

        /// <summary>
        /// W3C trace identifier (32 lowercase hex characters): the active trace when telemetry is on, else the caller's
        /// traceparent, else a new random one. Never null.
        /// </summary>
        public string TraceId { get; set; } = String.Empty;

        /// <summary>
        /// Client kind from X-Mux-Client, for example web or mobile; unidentified when the header is absent or malformed.
        /// </summary>
        public string ClientKind { get; set; } = "unidentified";

        /// <summary>
        /// Client version from X-Mux-Client, for example 3.0.0; 2.0.0 when the header is absent or malformed (2.x
        /// clients never sent it).
        /// </summary>
        public string ClientVersion { get; set; } = "2.0.0";

        /// <summary>
        /// Whether the caller's credentials have been checked. Set once by <see cref="RequestContextFactory"/>.
        /// </summary>
        public bool AuthenticationResolved { get; set; } = false;

        /// <summary>
        /// Requester IP.
        /// </summary>
        public string SourceIp { get; set; } = String.Empty;

        /// <summary>
        /// Requester user agent.
        /// </summary>
        public string UserAgent { get; set; } = String.Empty;

        /// <summary>
        /// Value of the Origin header, or empty.
        /// </summary>
        public string Origin { get; set; } = String.Empty;

        /// <summary>
        /// Authenticated caller, or null.
        /// </summary>
        public AuthenticatedPrincipal? Principal { get; set; } = null;

        /// <summary>
        /// How the caller authenticated.
        /// </summary>
        public AuthSchemeEnum AuthScheme { get; set; } = AuthSchemeEnum.None;

        /// <summary>
        /// Whether this request is relayed to a machine.
        /// </summary>
        public bool IsRelay { get; set; } = false;

        /// <summary>
        /// Route template for request history.
        /// </summary>
        public string PathTemplate { get; set; } = String.Empty;

        /// <summary>
        /// Whether bodies must not be captured (credentials, tokens, relay).
        /// </summary>
        public bool SkipBodyCapture { get; set; } = false;

        /// <summary>
        /// Request body read by the handler, for capture.
        /// </summary>
        public string CapturedRequestBody { get; set; } = String.Empty;

        /// <summary>
        /// Response body sent by the handler, for capture.
        /// </summary>
        public string CapturedResponseBody { get; set; } = String.Empty;

        /// <summary>
        /// Response bytes sent (relay).
        /// </summary>
        public long ResponseBytes { get; set; } = 0;

        /// <summary>
        /// The authenticated user, or null.
        /// </summary>
        public User? User
        {
            get { return Principal?.User; }
        }

        /// <summary>
        /// Whether a caller was authenticated.
        /// </summary>
        public bool IsAuthenticated
        {
            get { return Principal != null; }
        }

        /// <summary>
        /// The caller's tenant, or null when anonymous.
        /// </summary>
        public string? TenantId
        {
            get { return Principal?.User.TenantId; }
        }

        /// <summary>
        /// The caller's user identifier, or null when anonymous.
        /// </summary>
        public string? UserId
        {
            get { return Principal?.User.Id; }
        }

        /// <summary>
        /// Whether the caller is a system administrator.
        /// </summary>
        public bool IsAdmin
        {
            get { return Principal != null && Principal.User.IsAdmin; }
        }

        /// <summary>
        /// Whether the caller administers <see cref="TenantId"/>. Until tenant memberships exist (P3.8) every user is the
        /// sole owner of a personal tenant, so this equals <see cref="IsAuthenticated"/>.
        /// </summary>
        public bool IsTenantAdmin
        {
            get { return Principal != null; }
        }

        #endregion
    }
}
