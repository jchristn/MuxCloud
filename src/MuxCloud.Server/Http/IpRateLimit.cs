namespace MuxCloud.Server.Http
{
    using System;
    using System.Threading.Tasks;
    using WatsonWebserver.Core;

    /// <summary>
    /// Wraps an authentication route handler in the per-IP budget of <see cref="MuxCloud.Core.Services.AuthRateLimiter"/>.
    /// Over budget, the request gets 429 TooManyAttempts with Retry-After (and a denial audit record) before the handler
    /// runs.
    /// Thread safety: stateless.
    /// </summary>
    public static class IpRateLimit
    {
        #region Public-Methods

        /// <summary>
        /// Wrap a handler.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <param name="route">Budget name, for example login.</param>
        /// <param name="handler">Handler.</param>
        /// <returns>Wrapped handler.</returns>
        /// <exception cref="ArgumentNullException">server or handler is null.</exception>
        public static Func<HttpContextBase, RequestContext, Task> Wrap(MuxCloudServer server, string route, Func<HttpContextBase, RequestContext, Task> handler)
        {
            ArgumentNullException.ThrowIfNull(server);
            ArgumentNullException.ThrowIfNull(handler);
            return async (HttpContextBase ctx, RequestContext rc) =>
            {
                server.AuthLimiter.Require(route, rc.SourceIp);
                await handler(ctx, rc).ConfigureAwait(false);
            };
        }

        #endregion
    }
}
