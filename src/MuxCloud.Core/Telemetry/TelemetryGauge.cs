namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Collections.Concurrent;
    using System.Threading;

    /// <summary>
    /// The sources behind one gauge. Each server instance registers its own source and removes it when it stops, so
    /// several servers in one process (tests) report their sum and a stopped server stops counting.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public sealed class TelemetryGauge
    {
        #region Private-Members

        private readonly ConcurrentDictionary<long, Func<long>> _Sources = new ConcurrentDictionary<long, Func<long>>();
        private long _Next = 0;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Add a source.
        /// </summary>
        /// <param name="source">Returns the current value; exceptions count as 0.</param>
        /// <returns>Registration; dispose it to remove the source.</returns>
        /// <exception cref="ArgumentNullException">source is null.</exception>
        public IDisposable Register(Func<long> source)
        {
            ArgumentNullException.ThrowIfNull(source);
            long key = Interlocked.Increment(ref _Next);
            _Sources[key] = source;
            return new TelemetryGaugeRegistration(() => _Sources.TryRemove(key, out _));
        }

        /// <summary>
        /// The current sum of every source (best effort).
        /// </summary>
        /// <returns>Value.</returns>
        public long Observe()
        {
            long total = 0;
            foreach (Func<long> source in _Sources.Values)
            {
                try
                {
                    total += source();
                }
                catch (Exception)
                {
                }
            }

            return total;
        }

        #endregion
    }
}
