namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Diagnostics;
    using System.Diagnostics.Metrics;
    using System.Threading.Tasks;

    /// <summary>
    /// The MuxCloud meter and activity source, and the span helpers. A collector subscribes to "MuxCloud" alongside
    /// Watson's "Watson" meter and activity source. Spans nest under Watson's request span through Activity.Current.
    /// Instrumentation is best effort: nothing here throws into a caller, and every span may be null when nobody listens.
    /// Labels and span tags are low cardinality and never carry identifiers, names, URLs, secrets, or content.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public static class MuxCloudTelemetry
    {
        #region Public-Members

        /// <summary>
        /// Meter and activity source name.
        /// </summary>
        public const string Name = "MuxCloud";

        /// <summary>
        /// Watson's meter and activity source name.
        /// </summary>
        public const string WatsonName = "Watson";

        /// <summary>
        /// Activity source.
        /// </summary>
        public static readonly ActivitySource Source = new ActivitySource(Name, Constants.Version);

        /// <summary>
        /// Meter.
        /// </summary>
        public static readonly Meter Meter = new Meter(Name, Constants.Version);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Start a span, or return null when no listener samples it.
        /// </summary>
        /// <param name="name">Span name from a fixed vocabulary, for example "relay rest" or "db UserMethods.Read"; never an identifier.</param>
        /// <param name="kind">Span kind. Default internal.</param>
        /// <returns>Span or null.</returns>
        public static Activity? StartSpan(string name, ActivityKind kind = ActivityKind.Internal)
        {
            try
            {
                return Source.StartActivity(name, kind);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Mark a span failed with a low-cardinality error type (best effort).
        /// </summary>
        /// <param name="span">Span, or null.</param>
        /// <param name="errorType">Error type, for example timeout or an exception type name.</param>
        public static void Fail(Activity? span, string errorType)
        {
            if (span == null) return;
            try
            {
                span.SetStatus(ActivityStatusCode.Error);
                span.SetTag("error.type", TelemetryLabels.Name(errorType));
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Run work inside a span; an exception marks the span failed with its type name and is rethrown.
        /// </summary>
        /// <typeparam name="T">Result type.</typeparam>
        /// <param name="name">Span name.</param>
        /// <param name="work">Work.</param>
        /// <returns>The work's result.</returns>
        /// <exception cref="ArgumentNullException">work is null.</exception>
        public static async Task<T> TraceAsync<T>(string name, Func<Task<T>> work)
        {
            ArgumentNullException.ThrowIfNull(work);
            using (Activity? span = StartSpan(name))
            {
                try
                {
                    return await work().ConfigureAwait(false);
                }
                catch (Exception e)
                {
                    Fail(span, e.GetType().Name);
                    throw;
                }
            }
        }

        #endregion
    }
}
