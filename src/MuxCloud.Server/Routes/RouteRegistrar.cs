namespace MuxCloud.Server.Routes
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.ApiDocs;
    using MuxCloud.Server.Http;
    using WatsonWebserver;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;
    using WatsonWebserver.Core.Routing;

    /// <summary>
    /// Base class for per-feature route registrars. Anonymous routes go in Watson's pre-authentication table and
    /// authenticated routes in the post-authentication table; every route runs through <see cref="Api.RunAsync"/>, is
    /// recorded in <see cref="MuxCloudServer.Routes"/>, and carries OpenAPI metadata.
    /// </summary>
    public abstract class RouteRegistrar
    {
        #region Public-Members

        /// <summary>
        /// Server.
        /// </summary>
        public MuxCloudServer Server { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <exception cref="ArgumentNullException">server is null.</exception>
        protected RouteRegistrar(MuxCloudServer server)
        {
            ArgumentNullException.ThrowIfNull(server);
            Server = server;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register the feature's routes.
        /// </summary>
        /// <param name="app">Webserver.</param>
        public abstract void Register(Webserver app);

        #endregion

        #region Private-Methods

        /// <summary>
        /// Register a route from its operation scope (<see cref="OperationScopeMap"/>), recording it in the route table and
        /// the OpenAPI document. The wrapper sets the path template, then enforces the scope before the handler runs:
        /// signed-in callers for every access but Anonymous; sessions only (no API key credential) where the scope says
        /// so; a system administrator for System; and for Tenant the permission, in the session's tenant, with a
        /// /tenants/{id} route answering 404 for any tenant but the session's.
        /// </summary>
        /// <param name="app">Webserver.</param>
        /// <param name="requestType">Operation; its scope gives the method, path, and access.</param>
        /// <param name="tag">OpenAPI tag.</param>
        /// <param name="summary">OpenAPI summary.</param>
        /// <param name="handler">Handler.</param>
        /// <param name="skipBodyCapture">Whether request history keeps no bodies for this route (credentials).</param>
        /// <exception cref="ArgumentNullException">app or handler is null.</exception>
        protected void Add(Webserver app, RequestTypeEnum requestType, string tag, string summary, Func<HttpContextBase, RequestContext, Task> handler, bool skipBodyCapture = false)
        {
            ArgumentNullException.ThrowIfNull(app);
            ArgumentNullException.ThrowIfNull(handler);
            OperationScope scope = OperationScopeMap.Get(requestType);
            HttpMethod method = Enum.Parse<HttpMethod>(scope.Method);
            string path = scope.Path;
            bool authenticated = scope.Access != OperationAccessEnum.Anonymous;
            Func<HttpContextBase, Task> wrapped = (HttpContextBase ctx) => Api.RunAsync(ctx, Server, (RequestContext rc) =>
            {
                rc.PathTemplate = path;
                rc.RequestType = requestType;
                if (skipBodyCapture) rc.SkipBodyCapture = true;
                RouteAuthorizer.Authorize(ctx, rc, scope);
                return handler(ctx, rc);
            });
            OpenApiRouteMetadata meta = OpenApiRouteMetadata.Create(summary + (scope.Permission != null ? " (" + scope.Permission + ")" : String.Empty), tag);
            if (authenticated) meta.Security = new List<string> { "bearerAuth", "cookieAuth", "accessKey" };
            ApiDocumentBuilder.Describe(meta, scope);
            RoutingGroup group = authenticated ? app.Routes.PostAuthentication : app.Routes.PreAuthentication;
            Server.Routes.Add(new RouteEntry(method, path, authenticated, requestType));
            if (path.Contains('{', StringComparison.Ordinal)) group.Parameter.Add(method, path, wrapped, null, Guid.NewGuid(), null, meta);
            else group.Static.Add(method, path, wrapped, null, Guid.NewGuid(), null, meta);
        }

        #endregion
    }
}
