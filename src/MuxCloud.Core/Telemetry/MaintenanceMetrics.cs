namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;

    /// <summary>
    /// Background work instruments: maintenance passes by task, rows pruned, and request history writes.
    /// Thread safety: safe to call concurrently; every method is best effort and never throws.
    /// </summary>
    public static class MaintenanceMetrics
    {
        #region Private-Members

        private static readonly Counter<long> _Runs = TelemetryCatalog.Counter("muxcloud_maintenance_runs_total", "Maintenance task runs by result.", "task", "result");
        private static readonly Histogram<double> _Duration = TelemetryCatalog.Seconds("muxcloud_maintenance_duration_seconds", "Maintenance task duration.", "task");
        private static readonly Counter<long> _Pruned = TelemetryCatalog.Counter("muxcloud_maintenance_pruned_total", "Rows removed by maintenance, by task.", "task");
        private static readonly Counter<long> _HistoryWrites = TelemetryCatalog.Counter("muxcloud_request_history_writes_total", "Request history writes by result.", "result");

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record a maintenance task run.
        /// </summary>
        /// <param name="task">Task, for example request_history_prune.</param>
        /// <param name="result">success or failure.</param>
        /// <param name="pruned">Rows removed.</param>
        /// <param name="seconds">Duration in seconds.</param>
        public static void Run(string task, string result, long pruned, double seconds)
        {
            try
            {
                KeyValuePair<string, object?> t = new KeyValuePair<string, object?>("task", TelemetryLabels.Token(task));
                _Runs.Add(1, t, new KeyValuePair<string, object?>("result", TelemetryLabels.Token(result)));
                _Duration.Record(Math.Max(0, seconds), t);
                if (pruned > 0) _Pruned.Add(pruned, t);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Count a request history write.
        /// </summary>
        /// <param name="result">written, failed, or skipped.</param>
        public static void HistoryWrite(string result)
        {
            try
            {
                _HistoryWrites.Add(1, new KeyValuePair<string, object?>("result", TelemetryLabels.Token(result)));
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
