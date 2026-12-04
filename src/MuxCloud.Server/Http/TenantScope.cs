namespace MuxCloud.Server.Http
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Tenant scoping of the tenant's own records (audit and request history). The route already required the read or
    /// delete permission in the session's tenant. A system administrator may name another tenant, or none for every
    /// tenant; each such cross-tenant use is audited as authz.bypass.
    /// Thread safety: stateless.
    /// </summary>
    public static class TenantScope
    {
        #region Public-Methods

        /// <summary>
        /// Resolve the tenant a request may see.
        /// </summary>
        /// <param name="server">Server, for the bypass audit record.</param>
        /// <param name="rc">Request context.</param>
        /// <param name="requestedTenantId">Tenant named by the request, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The session's tenant, or for a system administrator the requested tenant, or null for every tenant when none is named.</returns>
        /// <exception cref="ArgumentNullException">server or rc is null.</exception>
        /// <exception cref="MuxCloudException">401 when anonymous, 403 when a member names another tenant.</exception>
        public static async Task<string?> ResolveAsync(MuxCloudServer server, RequestContext rc, string? requestedTenantId, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(server);
            ArgumentNullException.ThrowIfNull(rc);
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            bool own = String.IsNullOrEmpty(requestedTenantId) ? false : String.Equals(requestedTenantId, principal.TenantId, StringComparison.Ordinal);
            if (own) return principal.TenantId;
            if (principal.User.IsAdmin)
            {
                string? scope = String.IsNullOrEmpty(requestedTenantId) ? null : requestedTenantId;
                await server.Audit.WriteAsync(new AuditRecord
                {
                    EventType = "authz.bypass",
                    Result = "success",
                    TenantId = scope ?? String.Empty,
                    UserId = principal.User.Id,
                    PrincipalType = "Administrator",
                    ResourceType = "tenant",
                    ResourceId = scope ?? "*",
                    Reason = "system administrator read across tenants",
                    SourceIp = rc.SourceIp,
                    RequestId = rc.RequestId,
                    SessionId = principal.Session.Id,
                    Path = rc.PathTemplate,
                    AuthzResult = "Bypass",
                    RequestType = rc.RequestType?.ToString() ?? String.Empty
                }, token).ConfigureAwait(false);
                return scope;
            }

            if (!String.IsNullOrEmpty(requestedTenantId))
            {
                throw new AccessDeniedException("You can only see records of the tenant you are signed in to.") { Reason = "Switch to the tenant first.", RequiredPermission = "system.admin", TenantId = principal.TenantId };
            }

            return principal.TenantId;
        }

        #endregion
    }
}
