namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;

    /// <summary>
    /// Authentication, authorization, session, enrollment, RBAC, and account instruments (AUTH-21). Domain events are
    /// counted from the audit trail, so every audited outcome is also a metric.
    /// Thread safety: safe to call concurrently; every method is best effort and never throws.
    /// </summary>
    public static class AuthMetrics
    {
        #region Private-Members

        private static readonly Counter<long> _Requests = TelemetryCatalog.Counter("muxcloud_auth_requests_total", "Requests by authentication scheme and result.", "scheme", "result");
        private static readonly Counter<long> _Denials = TelemetryCatalog.Counter("muxcloud_authz_denials_total", "Denied requests by reason.", "reason");
        private static readonly Counter<long> _AuthEvents = TelemetryCatalog.Counter("muxcloud_auth_events_total", "Sign-up, sign-in, refresh, verification, and password events by result.", "event", "result");
        private static readonly Counter<long> _SessionEvents = TelemetryCatalog.Counter("muxcloud_session_events_total", "Session events by result.", "event", "result");
        private static readonly Counter<long> _MachineEvents = TelemetryCatalog.Counter("muxcloud_machine_events_total", "Machine enrollment, revocation, sign-out, deletion, and tunnel credential events by result.", "event", "result");
        private static readonly Counter<long> _RbacMutations = TelemetryCatalog.Counter("muxcloud_rbac_mutations_total", "Tenant, member, invitation, credential, and MFA changes by result.", "event", "result");
        private static readonly Counter<long> _AccountEvents = TelemetryCatalog.Counter("muxcloud_account_events_total", "Account events by result.", "event", "result");
        private static readonly Counter<long> _OtherEvents = TelemetryCatalog.Counter("muxcloud_audit_events_total", "Other audited events by domain and result.", "domain", "result");

        #endregion

        #region Public-Methods

        /// <summary>
        /// Count how a request authenticated.
        /// </summary>
        /// <param name="scheme">credential, bearer, cookie, or none.</param>
        /// <param name="result">success, failure, or anonymous.</param>
        public static void Request(string scheme, string result)
        {
            Add(_Requests, "scheme", scheme, "result", result);
        }

        /// <summary>
        /// Count a denied request by its status.
        /// </summary>
        /// <param name="status">401, 403, 404, or 429; anything else counts as other.</param>
        public static void Denial(int status)
        {
            string reason = status switch
            {
                401 => "unauthenticated",
                403 => "forbidden",
                404 => "not_found",
                429 => "rate_limited",
                _ => TelemetryLabels.Other
            };
            Add(_Denials, "reason", reason, null, null);
        }

        /// <summary>
        /// Count an audited event in its domain's instrument.
        /// </summary>
        /// <param name="eventType">Audit event type, for example auth.login or machine.enroll.</param>
        /// <param name="result">Audit result, for example success, failure, or denied.</param>
        public static void AuditEvent(string? eventType, string? result)
        {
            string type = TelemetryLabels.Token(eventType);
            int dot = type.IndexOf('.', StringComparison.Ordinal);
            string domain = dot > 0 ? type.Substring(0, dot) : type;
            switch (domain)
            {
                case "auth":
                    Add(_AuthEvents, "event", type, "result", result);
                    break;
                case "session":
                    Add(_SessionEvents, "event", type, "result", result);
                    break;
                case "machine":
                case "tunnel":
                    Add(_MachineEvents, "event", type, "result", result);
                    break;
                case "tenant":
                case "member":
                case "invitation":
                case "credential":
                case "mfa":
                case "role":
                    Add(_RbacMutations, "event", type, "result", result);
                    break;
                case "account":
                    Add(_AccountEvents, "event", type, "result", result);
                    break;
                default:
                    Add(_OtherEvents, "domain", domain, "result", result);
                    break;
            }
        }

        #endregion

        #region Private-Methods

        private static void Add(Counter<long> counter, string key1, string? value1, string? key2, string? value2)
        {
            try
            {
                if (key2 == null) counter.Add(1, new KeyValuePair<string, object?>(key1, TelemetryLabels.Token(value1)));
                else counter.Add(1, new KeyValuePair<string, object?>(key1, TelemetryLabels.Token(value1)), new KeyValuePair<string, object?>(key2, TelemetryLabels.Token(value2)));
            }
            catch (Exception)
            {
            }
        }

        #endregion
    }
}
