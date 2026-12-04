namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;
    using System.Linq;
    using System.Runtime.CompilerServices;

    /// <summary>
    /// Every instrument on the MuxCloud meter with the label keys it may carry. Instruments are created only through this
    /// catalog, which enforces the naming rules: a muxcloud_ prefix, counters ending in _total, and histograms in seconds
    /// ending in _seconds. Dashboards and tests read the catalog; it is the contract with Grafana.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public static class TelemetryCatalog
    {
        #region Private-Members

        private static readonly ConcurrentDictionary<string, IReadOnlyList<string>> _Instruments = new ConcurrentDictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Every instrument name with its allowed label keys. Creates the instruments first.
        /// </summary>
        /// <returns>Label keys by instrument name.</returns>
        public static IReadOnlyDictionary<string, IReadOnlyList<string>> Instruments()
        {
            EnsureCreated();
            return new Dictionary<string, IReadOnlyList<string>>(_Instruments, StringComparer.Ordinal);
        }

        /// <summary>
        /// Create every instrument (each domain creates its instruments on first use).
        /// </summary>
        public static void EnsureCreated()
        {
            // A static class without a static constructor initializes its fields lazily, so run each initializer explicitly.
            foreach (Type type in new[] { typeof(AuthMetrics), typeof(TunnelMetrics), typeof(RelayMetrics), typeof(EventMetrics), typeof(IntegrationMetrics), typeof(DatabaseMetrics), typeof(MaintenanceMetrics) })
            {
                RuntimeHelpers.RunClassConstructor(type.TypeHandle);
            }
        }

        #endregion

        #region Internal-Methods

        /// <summary>
        /// Create a counter.
        /// </summary>
        /// <param name="name">Name ending in _total.</param>
        /// <param name="description">Description.</param>
        /// <param name="labels">Allowed label keys.</param>
        /// <returns>Counter.</returns>
        /// <exception cref="ArgumentException">The name breaks the naming rules.</exception>
        internal static Counter<long> Counter(string name, string description, params string[] labels)
        {
            Register(name, "_total", labels);
            return MuxCloudTelemetry.Meter.CreateCounter<long>(name, null, description);
        }

        /// <summary>
        /// Create a duration histogram in seconds.
        /// </summary>
        /// <param name="name">Name ending in _seconds.</param>
        /// <param name="description">Description.</param>
        /// <param name="labels">Allowed label keys.</param>
        /// <returns>Histogram.</returns>
        /// <exception cref="ArgumentException">The name breaks the naming rules.</exception>
        internal static Histogram<double> Seconds(string name, string description, params string[] labels)
        {
            Register(name, "_seconds", labels);
            return MuxCloudTelemetry.Meter.CreateHistogram<double>(name, "s", description);
        }

        /// <summary>
        /// Create a gauge with no labels whose value is the sum of its registered sources.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <param name="description">Description.</param>
        /// <returns>Gauge sources.</returns>
        /// <exception cref="ArgumentException">The name breaks the naming rules.</exception>
        internal static TelemetryGauge Gauge(string name, string description)
        {
            Register(name, String.Empty, Array.Empty<string>());
            TelemetryGauge gauge = new TelemetryGauge();
            MuxCloudTelemetry.Meter.CreateObservableGauge(name, () => gauge.Observe(), null, description);
            return gauge;
        }

        #endregion

        #region Private-Methods

        private static void Register(string name, string suffix, string[] labels)
        {
            if (String.IsNullOrEmpty(name) || !name.StartsWith("muxcloud_", StringComparison.Ordinal) || !name.EndsWith(suffix, StringComparison.Ordinal))
                throw new ArgumentException("Instrument " + name + " must start with muxcloud_ and end with " + (suffix.Length > 0 ? suffix : "a unit-free name") + ".", nameof(name));
            _Instruments[name] = labels.ToList();
        }

        #endregion
    }
}
