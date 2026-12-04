namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;

    /// <summary>
    /// Outbound integration instruments: Expo push and email (Mailgun or the file outbox).
    /// Thread safety: safe to call concurrently; every method is best effort and never throws.
    /// </summary>
    public static class IntegrationMetrics
    {
        #region Private-Members

        private static readonly Counter<long> _PushSends = TelemetryCatalog.Counter("muxcloud_push_sends_total", "Push dispatches by result.", "result");
        private static readonly Counter<long> _PushMessages = TelemetryCatalog.Counter("muxcloud_push_messages_total", "Push messages by result.", "result");
        private static readonly Histogram<double> _PushDuration = TelemetryCatalog.Seconds("muxcloud_push_send_duration_seconds", "Push dispatch duration by result.", "result");
        private static readonly Counter<long> _EmailSends = TelemetryCatalog.Counter("muxcloud_email_sends_total", "Emails by template, provider, and result.", "template", "provider", "result");
        private static readonly Histogram<double> _EmailDuration = TelemetryCatalog.Seconds("muxcloud_email_send_duration_seconds", "Email render and send duration by provider and result.", "provider", "result");

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record a push dispatch.
        /// </summary>
        /// <param name="result">success, partial, failed, or error.</param>
        /// <param name="ok">Messages accepted.</param>
        /// <param name="failed">Messages refused.</param>
        /// <param name="seconds">Duration in seconds.</param>
        public static void Push(string result, int ok, int failed, double seconds)
        {
            try
            {
                KeyValuePair<string, object?> tag = new KeyValuePair<string, object?>("result", TelemetryLabels.Token(result));
                _PushSends.Add(1, tag);
                _PushDuration.Record(Math.Max(0, seconds), tag);
                if (ok > 0) _PushMessages.Add(ok, new KeyValuePair<string, object?>("result", "ok"));
                if (failed > 0) _PushMessages.Add(failed, new KeyValuePair<string, object?>("result", "failed"));
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Record an email.
        /// </summary>
        /// <param name="template">Template key, for example verify_email.</param>
        /// <param name="provider">Provider name: file, mailgun, or disabled.</param>
        /// <param name="result">sent, skipped, or failed.</param>
        /// <param name="seconds">Duration in seconds.</param>
        public static void Email(string template, string provider, string result, double seconds)
        {
            try
            {
                KeyValuePair<string, object?> p = new KeyValuePair<string, object?>("provider", TelemetryLabels.Token(provider));
                KeyValuePair<string, object?> r = new KeyValuePair<string, object?>("result", TelemetryLabels.Token(result));
                _EmailSends.Add(1, new KeyValuePair<string, object?>("template", TelemetryLabels.Token(template)), p, r);
                _EmailDuration.Record(Math.Max(0, seconds), p, r);
            }
            catch (Exception)
            {
            }
        }

        #endregion

        #region Internal-Methods

        #endregion
    }
}
