namespace MuxCloud.Server.Http
{
    using System;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Services;
    using WatsonWebserver.Core;

    /// <summary>
    /// Enforces an operation scope before a route's handler runs. Denials raise <see cref="AccessDeniedException"/> with
    /// the AUTHENTICATION.md fields, which the route wrapper audits and answers with 403.
    /// Thread safety: stateless.
    /// </summary>
    public static class RouteAuthorizer
    {
        #region Public-Members

        /// <summary>
        /// Route segment of the tenant-addressed routes; its {id} must be the session's tenant.
        /// </summary>
        public const string TenantRoutePrefix = "/v3.0/api/tenants/{id}";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Enforce a scope.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <param name="scope">Scope of the matched route.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="MuxCloudException">401 for an anonymous caller, 403 without the access or permission, 404 for a /tenants/{id} other than the session's.</exception>
        public static void Authorize(HttpContextBase ctx, RequestContext rc, OperationScope scope)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            ArgumentNullException.ThrowIfNull(rc);
            ArgumentNullException.ThrowIfNull(scope);
            if (scope.Access == OperationAccessEnum.Anonymous) return;
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            if (scope.SessionOnly && principal.Credential != null)
            {
                throw new AccessDeniedException("API key credentials cannot do this. Sign in instead.")
                {
                    Reason = "The route needs a signed-in session.",
                    RequiredPermission = "session",
                    TenantId = principal.TenantId
                };
            }

            if (scope.Access == OperationAccessEnum.System)
            {
                Api.RequireAdmin(rc);
                return;
            }

            if (scope.Access != OperationAccessEnum.Tenant) return;
            if (scope.Path.StartsWith(TenantRoutePrefix, StringComparison.Ordinal))
            {
                string tenantId = Api.PathValue(ctx, scope.Path, "id");
                if (!String.Equals(tenantId, principal.TenantId, StringComparison.Ordinal)) throw new ResourceNotFoundException("Tenant");
            }

            if (scope.Permission != null) AuthorizationService.Require(principal, scope.Permission);
        }

        #endregion
    }
}
