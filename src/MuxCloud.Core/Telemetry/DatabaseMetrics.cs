namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.Metrics;
    using System.IO;

    /// <summary>
    /// Database instruments: per-operation latency and errors, where the operation is the data access method that ran
    /// the statement (for example UserMethods.Read), never a value or an identifier. Spans are named "db operation".
    /// Thread safety: safe to call concurrently; every method is best effort and never throws.
    /// </summary>
    public static class DatabaseMetrics
    {
        #region Private-Members

        private static readonly Histogram<double> _Duration = TelemetryCatalog.Seconds("muxcloud_db_operation_duration_seconds", "Database operation duration by data access method and result.", "operation", "result");
        private static readonly Counter<long> _Errors = TelemetryCatalog.Counter("muxcloud_db_errors_total", "Failed database operations by data access method and error type.", "operation", "error_type");
        private static readonly ConcurrentDictionary<string, string> _Names = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        #endregion

        #region Public-Methods

        /// <summary>
        /// The operation name for a calling file and member: the file name without extension, a dot, and the member
        /// without its Async suffix, for example UserMethods.Read.
        /// </summary>
        /// <param name="callerFile">Caller file path (compile time).</param>
        /// <param name="callerMember">Caller member name (compile time).</param>
        /// <returns>Operation name, or other.</returns>
        public static string OperationName(string? callerFile, string? callerMember)
        {
            string key = (callerFile ?? String.Empty) + "|" + (callerMember ?? String.Empty);
            return _Names.GetOrAdd(key, (string k) =>
            {
                string file = String.IsNullOrEmpty(callerFile) ? "Database" : Path.GetFileNameWithoutExtension(callerFile.Replace('\\', '/'));
                string member = callerMember ?? String.Empty;
                if (member.EndsWith("Async", StringComparison.Ordinal)) member = member.Substring(0, member.Length - 5);
                return TelemetryLabels.Name(member.Length > 0 ? file + "." + member : file);
            });
        }

        /// <summary>
        /// Start the span of an operation.
        /// </summary>
        /// <param name="operation">Operation name from <see cref="OperationName"/>.</param>
        /// <returns>Span or null.</returns>
        public static Activity? Start(string operation)
        {
            Activity? span = MuxCloudTelemetry.StartSpan("db " + operation, ActivityKind.Client);
            span?.SetTag("db.operation.name", operation);
            return span;
        }

        /// <summary>
        /// Record a finished operation and end its span.
        /// </summary>
        /// <param name="operation">Operation name.</param>
        /// <param name="startedTimestamp">Stopwatch timestamp taken at the start.</param>
        /// <param name="span">Span from <see cref="Start"/>, or null.</param>
        /// <param name="error">The failure, or null on success.</param>
        public static void Completed(string operation, long startedTimestamp, Activity? span, Exception? error)
        {
            try
            {
                double seconds = Stopwatch.GetElapsedTime(startedTimestamp).TotalSeconds;
                KeyValuePair<string, object?> op = new KeyValuePair<string, object?>("operation", operation);
                _Duration.Record(seconds, op, new KeyValuePair<string, object?>("result", error == null ? "success" : "failure"));
                if (error != null)
                {
                    string type = TelemetryLabels.Name(error.GetType().Name);
                    _Errors.Add(1, op, new KeyValuePair<string, object?>("error_type", type));
                    MuxCloudTelemetry.Fail(span, type);
                }
            }
            catch (Exception)
            {
            }
            finally
            {
                span?.Dispose();
            }
        }

        #endregion

        #region Internal-Methods

        #endregion
    }
}
