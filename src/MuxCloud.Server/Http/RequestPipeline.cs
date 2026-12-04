namespace MuxCloud.Server.Http
{
    using System;
    using System.Collections.Specialized;
    using System.Threading.Tasks;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Responses;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.Routing;

    /// <summary>
    /// The server-wide request hooks: pre-routing (request identifiers, the 426 answers for <c>/v1.0</c> paths and
    /// retired clients) and authentication (401 for anonymous calls to post-authentication routes).
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class RequestPipeline
    {
        #region Public-Members

        /// <summary>
        /// Path prefix of the 2.x API, answered with 426 in the 2.x error shape (decision D27).
        /// </summary>
        public const string LegacyPrefix = "/v1.0/";

        /// <summary>
        /// The 2.x tunnel path, left to the tunnel endpoint, which closes protocol-1 and protocol-2 machines with 4426.
        /// </summary>
        public const string LegacyTunnelPath = LegacyPrefix + "tunnel";

        /// <summary>
        /// Message in the 426 answer to <c>/v1.0</c> requests.
        /// </summary>
        public const string LegacyMessage = "This version of Mux Cloud needs a newer client. Update the Mux Cloud app, reload the dashboard, or update mux to 3.0. Scripts: see docs/MIGRATING_TO_3.0.md at https://github.com/jchristn/MuxCloud.";

        #endregion

        #region Private-Members

        private readonly MuxCloudServer _Server;
        private readonly ClientVersionPolicy _Clients;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <exception cref="ArgumentNullException">server is null.</exception>
        public RequestPipeline(MuxCloudServer server)
        {
            ArgumentNullException.ThrowIfNull(server);
            _Server = server;
            _Clients = new ClientVersionPolicy(server.Settings);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Pre-routing: build the request context, stamp X-Request-Id and X-Correlation-Id on the response, answer
        /// <c>/v1.0</c> requests with 426 in the 2.x shape, and answer clients below their minimum version with 426.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">ctx is null.</exception>
        public async Task PreRoutingAsync(HttpContextBase ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            RequestContext rc = RequestContextFactory.Create(ctx, _Server);
            ctx.Response.Headers.Set(RequestContextFactory.RequestIdHeader, rc.RequestId);
            ctx.Response.Headers.Set(RequestContextFactory.CorrelationIdHeader, rc.CorrelationId);
            string path = ctx.Request.Url.RawWithoutQuery ?? "/";
            if (path.StartsWith(LegacyPrefix, StringComparison.OrdinalIgnoreCase) && !path.Equals(LegacyTunnelPath, StringComparison.OrdinalIgnoreCase))
            {
                await Api.SendJsonAsync(ctx, rc, 426, new LegacyErrorResponse { Error = ErrorCodes.ClientUpgradeRequired, Message = LegacyMessage }).ConfigureAwait(false);
                return;
            }

            if (!ClientVersionPolicy.AppliesTo(path)) return;
            ClientUpgradeRequiredException? retired = _Clients.Check(rc);
            if (retired != null) await Api.SendErrorAsync(ctx, rc, retired).ConfigureAwait(false);
        }

        /// <summary>
        /// Authentication hook: resolve the caller, and answer 401 when nobody is signed in and the request matches a
        /// post-authentication route. Dashboard files, the relay, and unknown paths fall through to the default route,
        /// which authenticates on its own.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="postAuthentication">The post-authentication routing table.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">ctx or postAuthentication is null.</exception>
        public async Task AuthenticateAsync(HttpContextBase ctx, RoutingGroup postAuthentication)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            ArgumentNullException.ThrowIfNull(postAuthentication);
            RequestContext rc = await RequestContextFactory.GetAsync(ctx, _Server).ConfigureAwait(false);
            if (rc.Principal != null) return;
            string path = ctx.Request.Url.RawWithoutQuery ?? "/";
            string? template = MatchedRoute(postAuthentication, ctx.Request.Method, path);
            if (template == null) return;
            rc.PathTemplate = template;
            AuthenticationRequiredException denied = new AuthenticationRequiredException();
            await _Server.Denials.RecordAsync(ctx, rc, denied).ConfigureAwait(false);
            await Api.SendErrorAsync(ctx, rc, denied).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private static string? MatchedRoute(RoutingGroup group, HttpMethod method, string path)
        {
            if (group.Static != null && group.Static.Match(method, path, out StaticRoute staticRoute) != null) return staticRoute?.Path ?? path;
            if (group.Parameter != null && group.Parameter.Match(method, path, out NameValueCollection _, out ParameterRoute parameterRoute) != null) return parameterRoute?.Path ?? path;
            return null;
        }

        #endregion
    }
}
