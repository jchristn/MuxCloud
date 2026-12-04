namespace MuxCloud.Server.Relay
{
    using System;
    using System.Diagnostics;
    using MuxCloud.Core.Telemetry;

    /// <summary>
    /// Telemetry state of one relayed request or socket: kind, outcome, status, and timing. Reported once through
    /// <see cref="Finish"/>, which records the relay metrics and ends the span. Carries no identifiers or content.
    /// Thread safety: owned by one request; not shared.
    /// </summary>
    public class RelayMeasurement
    {
        #region Public-Members

        /// <summary>
        /// rest, sse, or websocket. Default rest; becomes sse when the machine answers with text/event-stream.
        /// </summary>
        public string Kind { get; set; } = "rest";

        /// <summary>
        /// completed, cancelled, timeout, machine_error, disconnected, offline, refused, or error. Default completed.
        /// </summary>
        public string Outcome { get; set; } = "completed";

        /// <summary>
        /// HTTP status sent to the caller, or 0 for a socket.
        /// </summary>
        public int Status { get; set; } = 0;

        #endregion

        #region Private-Members

        private readonly long _Started = Stopwatch.GetTimestamp();
        private readonly Activity? _Span;
        private bool _FirstByte = false;
        private bool _Finished = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Start measuring and open the relay span.
        /// </summary>
        /// <param name="kind">rest or websocket.</param>
        public RelayMeasurement(string kind)
        {
            Kind = kind;
            _Span = MuxCloudTelemetry.StartSpan("relay " + kind, ActivityKind.Client);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record the time to first byte once.
        /// </summary>
        public void MarkFirstByte()
        {
            if (_FirstByte) return;
            _FirstByte = true;
            RelayMetrics.FirstByte(Kind, Stopwatch.GetElapsedTime(_Started).TotalSeconds);
        }

        /// <summary>
        /// Record the relay and end the span. Later calls do nothing.
        /// </summary>
        public void Finish()
        {
            if (_Finished) return;
            _Finished = true;
            RelayMetrics.Completed(Kind, Outcome, Status, Stopwatch.GetElapsedTime(_Started).TotalSeconds);
            if (_Span == null) return;
            try
            {
                _Span.DisplayName = "relay " + TelemetryLabels.Token(Kind);
                _Span.SetTag("muxcloud.relay.kind", TelemetryLabels.Token(Kind));
                _Span.SetTag("muxcloud.relay.outcome", TelemetryLabels.Token(Outcome));
                if (Status > 0) _Span.SetTag("http.response.status_code", Status);
                if (!String.Equals(Outcome, "completed", StringComparison.Ordinal)) MuxCloudTelemetry.Fail(_Span, Outcome);
            }
            catch (Exception)
            {
            }
            finally
            {
                _Span.Dispose();
            }
        }

        #endregion
    }
}
