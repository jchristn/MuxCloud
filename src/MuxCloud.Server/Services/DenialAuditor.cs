namespace MuxCloud.Server.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Services;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// Writes an audit record for every denied REST request: 401, 403, 429, and 404 on a resource route for a signed-in
    /// caller (which is what a request for another tenant's resource gets). Flood control: at most a configured number of
    /// records per source IP per minute; the rest are counted and the count is reported in the next record written for that
    /// IP. Wrong-password sign-ins are not repeated here; the sign-in path already audits them.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class DenialAuditor
    {
        #region Public-Members

        /// <summary>
        /// Event type of 401, 403, and 404 denials.
        /// </summary>
        public const string DeniedEvent = "authorization.denied";

        /// <summary>
        /// Event type of 429 denials.
        /// </summary>
        public const string RateLimitedEvent = "rate_limit.exceeded";

        #endregion

        #region Private-Members

        private readonly AuditService _Audit;
        private readonly AttemptLimiter _Budget;
        private readonly ConcurrentDictionary<string, int> _Suppressed = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="audit">Audit service.</param>
        /// <param name="perIpPerMinute">Records written per source IP per minute. Minimum 1.</param>
        /// <exception cref="ArgumentNullException">audit is null.</exception>
        public DenialAuditor(AuditService audit, int perIpPerMinute)
        {
            ArgumentNullException.ThrowIfNull(audit);
            _Audit = audit;
            _Budget = new AttemptLimiter(perIpPerMinute, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether a failed request is a denial that is audited here.
        /// </summary>
        /// <param name="rc">Request context.</param>
        /// <param name="e">Failure.</param>
        /// <returns>True when audited.</returns>
        public static bool IsAudited(RequestContext rc, ApiException e)
        {
            ArgumentNullException.ThrowIfNull(rc);
            ArgumentNullException.ThrowIfNull(e);
            if (e.ErrorCode == "InvalidCredentials") return false;
            if (e.StatusCode == 401 || e.StatusCode == 403 || e.StatusCode == 429) return true;
            return e.StatusCode == 404 && rc.Principal != null && rc.PathTemplate.Contains('{', StringComparison.Ordinal);
        }

        /// <summary>
        /// Audit a denial (best effort; never throws for a failed write).
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <param name="e">Failure.</param>
        /// <returns>Task.</returns>
        public async Task RecordAsync(HttpContextBase ctx, RequestContext rc, ApiException e)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            if (!IsAudited(rc, e)) return;
            string ip = rc.SourceIp ?? String.Empty;
            if (!_Budget.TryConsume(ip, out _))
            {
                if (_Suppressed.Count > 100000) _Suppressed.Clear();
                _Suppressed.AddOrUpdate(ip, 1, (string key, int count) => count + 1);
                return;
            }

            string message = e.Message;
            if (_Suppressed.TryRemove(ip, out int suppressed) && suppressed > 0) message += " (" + suppressed + " more denials from this address were not recorded)";
            AuthenticatedPrincipal? principal = rc.Principal;
            string path = ctx.Request.Url.RawWithoutQuery ?? String.Empty;
            AuditRecord record = new AuditRecord
            {
                EventType = e.StatusCode == 429 ? RateLimitedEvent : DeniedEvent,
                Result = "denied",
                Reason = e.ErrorCode,
                TenantId = principal?.User.TenantId ?? String.Empty,
                UserId = principal?.User.Id ?? String.Empty,
                SessionId = principal?.Session.Id ?? String.Empty,
                PrincipalType = principal == null ? "Anonymous" : (principal.User.IsAdmin ? "Administrator" : "User"),
                AuthScheme = rc.AuthScheme.ToString(),
                AuthnResult = principal != null ? "Success" : (CredentialPresented(ctx) ? "Invalid" : "NotFound"),
                AuthzResult = e.StatusCode == 403 ? "DeniedImplicit" : (e.StatusCode == 404 ? "NotFound" : String.Empty),
                RequiredPermission = RequiredPermission(rc, e),
                SourceIp = ip,
                UserAgent = rc.UserAgent,
                RequestId = rc.RequestId,
                CorrelationId = ctx.Request.RetrieveHeaderValue("X-Correlation-Id") ?? rc.RequestId,
                TraceId = TraceId(ctx.Request.RetrieveHeaderValue("traceparent")),
                Method = ctx.Request.Method.ToString(),
                Path = path,
                RequestType = String.IsNullOrEmpty(rc.PathTemplate) ? path : rc.PathTemplate,
                StatusCode = e.StatusCode,
                Message = message
            };
            await _Audit.WriteAsync(record, CancellationToken.None).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private static bool CredentialPresented(HttpContextBase ctx)
        {
            if (RequestContextFactory.Bearer(ctx) != null) return true;
            return Cookies.Read(ctx.Request.RetrieveHeaderValue("Cookie"), Constants.SessionCookieName) != null;
        }

        private static string RequiredPermission(RequestContext rc, ApiException e)
        {
            if (e.StatusCode == 401) return "authenticated";
            if (e.StatusCode == 403 && rc.PathTemplate.StartsWith("/v3.0/api/admin", StringComparison.Ordinal)) return "admin";
            return String.Empty;
        }

        // W3C traceparent: version-traceid-parentid-flags; the trace identifier is the second field.
        private static string TraceId(string? traceparent)
        {
            if (String.IsNullOrWhiteSpace(traceparent)) return String.Empty;
            string[] parts = traceparent.Trim().Split('-');
            return parts.Length >= 4 && parts[1].Length == 32 ? parts[1] : String.Empty;
        }

        #endregion
    }
}
