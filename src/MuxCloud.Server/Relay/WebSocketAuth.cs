namespace MuxCloud.Server.Relay
{
    using System;
    using System.Threading.Tasks;
    using MuxCloud.Core;
    using MuxCloud.Core.Models;
    using MuxCloud.Server.Http;
    using MuxCloud.Server.Services;
    using WatsonWebserver.Core;

    /// <summary>
    /// Authenticates a browser or mobile WebSocket upgrade: a single-use ticket in ?ticket= (mobile), or the session cookie
    /// with an allowed Origin header (browser). On a relayed socket ?ticket= can also be the machine's own ticket, which the
    /// machine's dashboard always sends; it means nothing here, so the cookie and Origin decide.
    /// Thread safety: stateless.
    /// </summary>
    public static class WebSocketAuth
    {
        #region Public-Methods

        /// <summary>
        /// Authenticate an upgrade.
        /// </summary>
        /// <param name="ctx">Upgrade context.</param>
        /// <param name="server">Server.</param>
        /// <param name="relayed">True for a machine's relayed socket: a ticket Mux Cloud did not issue is ignored and the
        /// session cookie is checked instead. Default false: such a ticket is refused.</param>
        /// <returns>Request context with a principal, or null when authentication failed.</returns>
        public static async Task<RequestContext?> AuthenticateAsync(HttpContextBase ctx, MuxCloudServer server, bool relayed = false)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            ArgumentNullException.ThrowIfNull(server);
            RequestContext rc = new RequestContext
            {
                SourceIp = RequestContextFactory.SourceIp(ctx, server),
                UserAgent = ctx.Request.Useragent ?? String.Empty,
                Origin = ctx.Request.RetrieveHeaderValue("Origin") ?? String.Empty
            };
            string? ticket = ctx.Request.RetrieveQueryValue("ticket");
            TicketEntry? entry = String.IsNullOrEmpty(ticket) ? null : server.Tickets.Redeem(ticket);
            if (entry == null && !String.IsNullOrEmpty(ticket) && !relayed) return null;
            if (entry != null)
            {
                AuthenticatedPrincipal? principal = await server.Sessions.ValidateSessionAsync(entry.TenantId, entry.UserId, entry.SessionId, ctx.Token).ConfigureAwait(false);
                if (principal == null) return null;
                rc.Principal = principal;
                rc.AuthScheme = AuthSchemeEnum.Ticket;
                return rc;
            }

            string? cookie = Cookies.Read(ctx.Request.RetrieveHeaderValue("Cookie"), Constants.SessionCookieName);
            if (cookie == null || !server.Origins.IsAllowed(rc.Origin)) return null;
            AuthenticatedPrincipal? fromCookie = await server.Sessions.ValidateAccessTokenAsync(cookie, ctx.Token).ConfigureAwait(false);
            if (fromCookie == null) return null;
            rc.Principal = fromCookie;
            rc.AuthScheme = AuthSchemeEnum.Cookie;
            return rc;
        }

        #endregion
    }
}
