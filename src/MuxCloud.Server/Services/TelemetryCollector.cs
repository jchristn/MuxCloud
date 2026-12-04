namespace MuxCloud.Server.Services
{
    using System;
    using System.Collections.Generic;
    using Microsoft.Extensions.Logging;
    using MuxCloud.Core.Settings;
    using MuxCloud.Core.Telemetry;
    using Radiant;

    /// <summary>
    /// The collector: subscribes to the Watson and MuxCloud meters and activity sources and exports them, as configured
    /// in <see cref="TelemetrySettings"/>, over OTLP, through an internal Prometheus scrape endpoint, and (server log
    /// lines) to Loki. With nothing configured it starts nothing and costs nothing. When OTLP carries traces only (an
    /// endpoint such as Tempo), a second pipeline exports the traces so metrics and logs never reach that endpoint.
    /// Owned by one <see cref="MuxCloudServer"/>; disposing it flushes and stops every export.
    /// Thread safety: Log and LogError are safe to call concurrently; start and dispose from one thread.
    /// </summary>
    public class TelemetryCollector : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// OpenTelemetry service name.
        /// </summary>
        public const string ServiceName = "muxcloud-server";

        /// <summary>
        /// The exports that are running: otlp, otlp_traces, prometheus, loki. Empty when nothing is configured.
        /// </summary>
        public IReadOnlyList<string> Exports
        {
            get { return _Exports; }
        }

        #endregion

        #region Private-Members

        private readonly List<RadiantHost> _Hosts = new List<RadiantHost>();
        private readonly List<string> _Exports = new List<string>();
        private ILogger? _Logger = null;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        private TelemetryCollector()
        {
        }

        /// <summary>
        /// Start the configured exports. A pipeline that fails to start is reported through onError and skipped, so
        /// telemetry problems never stop the server.
        /// </summary>
        /// <param name="settings">Telemetry settings.</param>
        /// <param name="instanceId">Service instance identifier (the node id).</param>
        /// <param name="onError">Receives a line for each problem; may be null.</param>
        /// <returns>Collector, possibly with no exports.</returns>
        /// <exception cref="ArgumentNullException">settings is null.</exception>
        public static TelemetryCollector Start(TelemetrySettings settings, string instanceId, Action<string>? onError)
        {
            ArgumentNullException.ThrowIfNull(settings);
            TelemetryCollector collector = new TelemetryCollector();
            if (!settings.Enable) return collector;
            TelemetryCatalog.EnsureCreated();

            bool otlp = IsHttpUrl(settings.OtlpEndpoint, "telemetry.otlpEndpoint", onError);
            bool loki = IsHttpUrl(settings.LokiEndpoint, "telemetry.lokiEndpoint", onError);
            bool shared = otlp && !settings.OtlpTracesOnly;

            RadiantSettings main = Create(instanceId);
            main.Metrics.Enable = settings.EnableMetrics && (settings.PrometheusEnable || shared);
            main.Traces.Enable = settings.EnableTraces && shared;
            main.Traces.PropagateContext = settings.PropagateContext;
            main.Logs.Enable = loki || shared;
            main.Otlp.Enable = shared;
            if (shared) main.Otlp.Endpoint = settings.OtlpEndpoint;
            main.Prometheus.Enable = settings.EnableMetrics && settings.PrometheusEnable;
            main.Prometheus.Hostname = settings.PrometheusHostname;
            main.Prometheus.Port = settings.PrometheusPort;
            main.Prometheus.Path = "/metrics";
            main.Loki.Enable = loki;
            if (loki) main.Loki.Endpoint = settings.LokiEndpoint;
            if (main.Metrics.Enable || main.Traces.Enable || main.Logs.Enable)
            {
                RadiantHost? host = collector.TryStart(main, onError);
                if (host != null)
                {
                    if (shared) collector._Exports.Add("otlp");
                    if (main.Prometheus.Enable) collector._Exports.Add("prometheus");
                    if (loki) collector._Exports.Add("loki");
                    if (main.Logs.Enable) collector._Logger = host.CreateLogger("MuxCloud");
                }
            }

            if (otlp && settings.OtlpTracesOnly && settings.EnableTraces)
            {
                RadiantSettings traces = Create(instanceId);
                traces.Metrics.Enable = false;
                traces.Logs.Enable = false;
                traces.Traces.Enable = true;
                traces.Traces.PropagateContext = settings.PropagateContext;
                traces.Otlp.Enable = true;
                traces.Otlp.Endpoint = settings.OtlpEndpoint;
                if (collector.TryStart(traces, onError) != null) collector._Exports.Add("otlp_traces");
            }

            return collector;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Forward an informational server log line to the log export (best effort).
        /// </summary>
        /// <param name="line">Line.</param>
        public void Log(string line)
        {
            Write(LogLevel.Information, line);
        }

        /// <summary>
        /// Forward an error server log line to the log export (best effort).
        /// </summary>
        /// <param name="line">Line.</param>
        public void LogError(string line)
        {
            Write(LogLevel.Warning, line);
        }

        /// <summary>
        /// Flush and stop every export.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Private-Methods

        /// <summary>
        /// Flush and stop every export.
        /// </summary>
        /// <param name="disposing">Whether managed resources are released.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing)
            {
                _Logger = null;
                foreach (RadiantHost host in _Hosts)
                {
                    try
                    {
                        host.Dispose();
                    }
                    catch (Exception)
                    {
                    }
                }

                _Hosts.Clear();
            }

            _Disposed = true;
        }

        private static RadiantSettings Create(string instanceId)
        {
            RadiantSettings settings = new RadiantSettings(ServiceName);
            settings.ServiceInstanceId = String.IsNullOrWhiteSpace(instanceId) ? null : instanceId;
            settings.Sources.AddMeter(MuxCloudTelemetry.WatsonName);
            settings.Sources.AddMeter(MuxCloudTelemetry.Name);
            settings.Sources.AddActivitySource(MuxCloudTelemetry.WatsonName);
            settings.Sources.AddActivitySource(MuxCloudTelemetry.Name);
            return settings;
        }

        private static bool IsHttpUrl(string value, string setting, Action<string>? onError)
        {
            if (String.IsNullOrWhiteSpace(value)) return false;
            if (Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)) return true;
            onError?.Invoke("telemetry: " + setting + " is not an absolute http or https URL; that export is off");
            return false;
        }

        private RadiantHost? TryStart(RadiantSettings settings, Action<string>? onError)
        {
            try
            {
                RadiantHost host = RadiantHost.Start(settings);
                _Hosts.Add(host);
                return host;
            }
            catch (Exception e)
            {
                onError?.Invoke("telemetry export failed to start: " + e.Message);
                return null;
            }
        }

        private void Write(LogLevel level, string line)
        {
            ILogger? logger = _Logger;
            if (logger == null) return;
            try
            {
                logger.Log(level, "{Line}", line);
            }
            catch (Exception)
            {
            }
        }

        #endregion
    }
}
