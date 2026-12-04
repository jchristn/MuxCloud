namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;

    /// <summary>
    /// Relay instruments by kind (rest, sse, websocket): requests by outcome and status class, duration, and time to
    /// first byte. Labels never carry the machine, the path, or any content.
    /// Thread safety: safe to call concurrently; every method is best effort and never throws.
    /// </summary>
    public static class RelayMetrics
    {
        #region Private-Members

        private static readonly Counter<long> _Requests = TelemetryCatalog.Counter("muxcloud_relay_requests_total", "Relayed requests and sockets by kind, outcome, and status class.", "kind", "outcome", "status_class");
        private static readonly Histogram<double> _Duration = TelemetryCatalog.Seconds("muxcloud_relay_duration_seconds", "Relayed request and socket duration by kind and outcome.", "kind", "outcome");
        private static readonly Histogram<double> _FirstByte = TelemetryCatalog.Seconds("muxcloud_relay_first_byte_seconds", "Time until the machine started its response (or opened its socket), by kind.", "kind");

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record a finished relay.
        /// </summary>
        /// <param name="kind">rest, sse, or websocket.</param>
        /// <param name="outcome">completed, cancelled, timeout, machine_error, disconnected, offline, or refused.</param>
        /// <param name="status">HTTP status, or 0 for a socket.</param>
        /// <param name="seconds">Duration in seconds.</param>
        public static void Completed(string kind, string outcome, int status, double seconds)
        {
            try
            {
                KeyValuePair<string, object?> k = new KeyValuePair<string, object?>("kind", TelemetryLabels.Token(kind));
                KeyValuePair<string, object?> o = new KeyValuePair<string, object?>("outcome", TelemetryLabels.Token(outcome));
                _Requests.Add(1, k, o, new KeyValuePair<string, object?>("status_class", TelemetryLabels.StatusClass(status)));
                _Duration.Record(Math.Max(0, seconds), k, o);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Record the time to first byte.
        /// </summary>
        /// <param name="kind">rest, sse, or websocket.</param>
        /// <param name="seconds">Seconds.</param>
        public static void FirstByte(string kind, double seconds)
        {
            try
            {
                _FirstByte.Record(Math.Max(0, seconds), new KeyValuePair<string, object?>("kind", TelemetryLabels.Token(kind)));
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
