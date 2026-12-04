namespace MuxCloud.Core.Settings
{
    using System;

    /// <summary>
    /// Telemetry settings: Watson's built-in instrumentation, the MuxCloud meter and activity source, and the collector that
    /// exports both (OTLP push, an internal Prometheus scrape endpoint, and Loki logs). Every export is off by default.
    /// </summary>
    public class TelemetrySettings
    {
        #region Public-Members

        /// <summary>
        /// Enable telemetry. Default true. When false nothing is emitted or exported.
        /// </summary>
        public bool Enable { get; set; } = true;

        /// <summary>
        /// Emit metrics. Default true.
        /// </summary>
        public bool EnableMetrics { get; set; } = true;

        /// <summary>
        /// Emit traces. Default true.
        /// </summary>
        public bool EnableTraces { get; set; } = true;

        /// <summary>
        /// Adopt inbound W3C trace context. Default true.
        /// </summary>
        public bool PropagateContext { get; set; } = true;

        /// <summary>
        /// OTLP gRPC endpoint of a collector, for example http://127.0.0.1:4317. Default empty, which turns OTLP export off.
        /// Never null.
        /// </summary>
        public string OtlpEndpoint
        {
            get { return _OtlpEndpoint; }
            set { _OtlpEndpoint = (value ?? String.Empty).Trim(); }
        }

        /// <summary>
        /// Send only traces over OTLP, for an endpoint that accepts nothing else (Tempo). Metrics then go out through the
        /// Prometheus endpoint and logs through Loki. Default false.
        /// </summary>
        public bool OtlpTracesOnly { get; set; } = false;

        /// <summary>
        /// Serve an internal Prometheus scrape endpoint at /metrics on <see cref="PrometheusHostname"/> and
        /// <see cref="PrometheusPort"/>, a separate listener from the API. Never expose it publicly. Default false.
        /// </summary>
        public bool PrometheusEnable { get; set; } = false;

        /// <summary>
        /// Host name the scrape endpoint answers to. Default 127.0.0.1; use the container name inside Docker. Wildcards
        /// are not allowed. Never null or blank.
        /// </summary>
        public string PrometheusHostname
        {
            get { return _PrometheusHostname; }
            set { _PrometheusHostname = String.IsNullOrWhiteSpace(value) ? "127.0.0.1" : value.Trim(); }
        }

        /// <summary>
        /// Scrape endpoint port, 1 to 65535. Default 9464.
        /// </summary>
        public int PrometheusPort
        {
            get { return _PrometheusPort; }
            set { _PrometheusPort = Math.Clamp(value, 1, 65535); }
        }

        /// <summary>
        /// Loki OTLP endpoint for server logs, for example http://127.0.0.1:3100/otlp. Default empty, which turns log
        /// export off. Never null.
        /// </summary>
        public string LokiEndpoint
        {
            get { return _LokiEndpoint; }
            set { _LokiEndpoint = (value ?? String.Empty).Trim(); }
        }

        #endregion

        #region Private-Members

        private string _OtlpEndpoint = String.Empty;
        private string _PrometheusHostname = "127.0.0.1";
        private int _PrometheusPort = 9464;
        private string _LokiEndpoint = String.Empty;

        #endregion
    }
}
