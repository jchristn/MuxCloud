namespace MuxCloud.Server.Http
{
    using System;
    using System.Diagnostics;
    using System.Threading.Tasks;
    using MuxCloud.Core;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Telemetry;
    using WatsonWebserver.Core;

    /// <summary>
    /// Builds the <see cref="RequestContext"/> once per request (in pre-routing, with the caller resolved by the
    /// AuthenticateRequest hook or the first route that asks) and caches it in <c>HttpContextBase.Metadata</c>. Exactly one scheme is used: a non-empty bearer token, else
    /// the session cookie. An invalid credential leaves the request anonymous; routes that need a caller return 401.
    /// Thread safety: stateless.
    /// </summary>
    public static class RequestContextFactory
    {
        #region Public-Members

        /// <summary>
        /// Response header carrying <see cref="RequestContext.RequestId"/>.
        /// </summary>
        public const string RequestIdHeader = "X-Request-Id";

        /// <summary>
        /// Request and response header carrying <see cref="RequestContext.CorrelationId"/>.
        /// </summary>
        public const string CorrelationIdHeader = "X-Correlation-Id";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Get or build the request context without checking credentials. Called first in pre-routing so every response
        /// carries the request identifier.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="server">Server.</param>
        /// <returns>Context.</returns>
        /// <exception cref="ArgumentNullException">ctx or server is null.</exception>
        public static RequestContext Create(HttpContextBase ctx, MuxCloudServer server)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            ArgumentNullException.ThrowIfNull(server);
            if (ctx.Metadata is RequestContext existing) return existing;
            RequestContext rc = new RequestContext
            {
                SourceIp = SourceIp(ctx, server),
                UserAgent = ctx.Request.Useragent ?? String.Empty,
                Origin = ctx.Request.RetrieveHeaderValue("Origin") ?? String.Empty
            };
            rc.CorrelationId = CorrelationId(ctx.Request.RetrieveHeaderValue(CorrelationIdHeader)) ?? rc.RequestId;
            rc.TraceId = TraceId(ctx.Request.RetrieveHeaderValue("traceparent"));
            ClientVersionPolicy.Identify(ctx.Request.RetrieveHeaderValue(ClientVersionPolicy.Header), rc);
            ctx.Metadata = rc;
            return rc;
        }

        /// <summary>
        /// Get or build the request context and resolve the caller once (from the AuthenticateRequest hook or the first
        /// route that asks): an API key credential when x-access-key is present, else a bearer token, else the session
        /// cookie.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="server">Server.</param>
        /// <returns>Context.</returns>
        /// <exception cref="ArgumentNullException">ctx or server is null.</exception>
        public static async Task<RequestContext> GetAsync(HttpContextBase ctx, MuxCloudServer server)
        {
            RequestContext rc = Create(ctx, server);
            if (rc.AuthenticationResolved) return rc;
            rc.AuthenticationResolved = true;
            if (!String.IsNullOrEmpty(ctx.Request.RetrieveHeaderValue(CredentialAuthenticator.AccessKeyHeader)))
            {
                AuthenticatedPrincipal? principal = await server.CredentialAuth.AuthenticateAsync(ctx).ConfigureAwait(false);
                if (principal != null)
                {
                    rc.Principal = principal;
                    rc.AuthScheme = AuthSchemeEnum.Credential;
                }

                AuthMetrics.Request("credential", principal != null ? "success" : "failure");
                return rc;
            }

            string? bearer = Bearer(ctx);
            if (bearer != null)
            {
                AuthenticatedPrincipal? principal = await server.Sessions.ValidateAccessTokenAsync(bearer, ctx.Token).ConfigureAwait(false);
                if (principal != null)
                {
                    rc.Principal = principal;
                    rc.AuthScheme = AuthSchemeEnum.Bearer;
                }

                AuthMetrics.Request("bearer", principal != null ? "success" : "failure");
                return rc;
            }

            string? cookie = Cookies.Read(ctx.Request.RetrieveHeaderValue("Cookie"), Constants.SessionCookieName);
            if (cookie != null)
            {
                AuthenticatedPrincipal? principal = await server.Sessions.ValidateAccessTokenAsync(cookie, ctx.Token).ConfigureAwait(false);
                if (principal != null)
                {
                    rc.Principal = principal;
                    rc.AuthScheme = AuthSchemeEnum.Cookie;
                }

                AuthMetrics.Request("cookie", principal != null ? "success" : "failure");
                return rc;
            }

            AuthMetrics.Request("none", "anonymous");
            return rc;
        }

        /// <summary>
        /// A caller-supplied correlation identifier, or null when absent or not 1 to 128 characters of letters, digits,
        /// and <c>.-_:</c>.
        /// </summary>
        /// <param name="value">Header value.</param>
        /// <returns>Identifier or null.</returns>
        public static string? CorrelationId(string? value)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;
            string trimmed = value.Trim();
            if (trimmed.Length > 128) return null;
            foreach (char c in trimmed)
            {
                if (!Char.IsAsciiLetterOrDigit(c) && c != '-' && c != '_' && c != '.' && c != ':') return null;
            }

            return trimmed;
        }

        /// <summary>
        /// The trace identifier: the current activity's when one is running, else the trace-id field of a valid W3C
        /// traceparent header, else a new random identifier.
        /// </summary>
        /// <param name="traceparent">traceparent header value, or null.</param>
        /// <returns>32 lowercase hex characters.</returns>
        public static string TraceId(string? traceparent)
        {
            Activity? current = Activity.Current;
            if (current != null && current.TraceId != default) return current.TraceId.ToHexString();
            if (!String.IsNullOrWhiteSpace(traceparent))
            {
                string[] parts = traceparent.Trim().Split('-');
                if (parts.Length >= 4 && parts[1].Length == 32 && IsLowerHex(parts[1]) && parts[1] != new String('0', 32)) return parts[1];
            }

            return ActivityTraceId.CreateRandom().ToHexString();
        }

        /// <summary>
        /// The bearer token, or null when absent or empty.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <returns>Token or null.</returns>
        public static string? Bearer(HttpContextBase ctx)
        {
            string? header = ctx.Request.RetrieveHeaderValue("Authorization");
            if (String.IsNullOrWhiteSpace(header) || !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return null;
            string value = header.Substring(7).Trim();
            return value.Length == 0 ? null : value;
        }

        /// <summary>
        /// The requester IP, honoring X-Forwarded-For only when configured to. The last entry is the one the trusted proxy
        /// added; earlier entries come from the client and can be forged.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="server">Server.</param>
        /// <returns>IP.</returns>
        public static string SourceIp(HttpContextBase ctx, MuxCloudServer server)
        {
            if (server.Settings.Server.TrustForwardedHeaders)
            {
                string? forwarded = ctx.Request.RetrieveHeaderValue("X-Forwarded-For");
                if (!String.IsNullOrWhiteSpace(forwarded)) return forwarded.Substring(forwarded.LastIndexOf(',') + 1).Trim();
            }

            return ctx.Request.Source?.IpAddress ?? String.Empty;
        }

        #endregion

        #region Private-Methods

        private static bool IsLowerHex(string value)
        {
            foreach (char c in value)
            {
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }

            return true;
        }

        #endregion
    }
}
