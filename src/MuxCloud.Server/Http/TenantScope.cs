namespace MuxCloud.Server.Http
{
    using System;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Tenant scoping for tenant-owned records (audit, request history). A signed-in user sees only their own tenant; a
    /// system administrator sees every tenant, or one when a tenantId is given. Until P3.8 each user has one (personal)
    /// tenant, so "own tenant" is the user's tenant.
    /// Thread safety: stateless.
    /// </summary>
    public static class TenantScope
    {
        #region Public-Methods

        /// <summary>
        /// The tenant a request may read or change.
        /// </summary>
        /// <param name="rc">Request context.</param>
        /// <param name="requestedTenantId">tenantId from the query string, or null.</param>
        /// <returns>The tenant to filter by, or null for every tenant (administrators only).</returns>
        /// <exception cref="MuxCloudException">401 when anonymous; 403 when a user asks for another tenant.</exception>
        public static string? Resolve(RequestContext rc, string? requestedTenantId)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            if (principal.User.IsAdmin) return String.IsNullOrEmpty(requestedTenantId) ? null : requestedTenantId;
            if (!String.IsNullOrEmpty(requestedTenantId) && !String.Equals(requestedTenantId, principal.User.TenantId, StringComparison.Ordinal))
            {
                throw new AccessDeniedException("You can only see records of your own tenant.") { Reason = "You can only see records of your own tenant.", RequiredPermission = "admin", TenantId = rc.Principal?.User.TenantId };
            }

            return principal.User.TenantId;
        }

        #endregion
    }
}
