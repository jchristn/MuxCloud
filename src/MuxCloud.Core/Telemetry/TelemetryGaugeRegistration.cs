namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Threading;

    /// <summary>
    /// Removes a gauge source when disposed.
    /// Thread safety: Dispose is idempotent and safe to call concurrently.
    /// </summary>
    public sealed class TelemetryGaugeRegistration : IDisposable
    {
        #region Private-Members

        private Action? _Remove;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="remove">Removes the source.</param>
        /// <exception cref="ArgumentNullException">remove is null.</exception>
        public TelemetryGaugeRegistration(Action remove)
        {
            ArgumentNullException.ThrowIfNull(remove);
            _Remove = remove;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Remove the source.
        /// </summary>
        public void Dispose()
        {
            Interlocked.Exchange(ref _Remove, null)?.Invoke();
        }

        #endregion
    }
}
