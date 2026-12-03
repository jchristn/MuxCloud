namespace Test.Shared
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Polling waits shared by the end-to-end suites.
    /// </summary>
    public static class TestWait
    {
        #region Public-Members

        /// <summary>
        /// How long a suite waits for an asynchronous effect before failing: 10 seconds.
        /// </summary>
        public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(10);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Poll a condition every 25 milliseconds until it holds or <see cref="Timeout"/> passes.
        /// </summary>
        /// <param name="condition">Condition.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Whether the condition held, checked once more at the deadline.</returns>
        /// <exception cref="ArgumentNullException">condition is null.</exception>
        /// <exception cref="OperationCanceledException">The token was canceled.</exception>
        public static async Task<bool> UntilAsync(Func<bool> condition, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(condition);
            DateTime until = DateTime.UtcNow + Timeout;
            while (DateTime.UtcNow < until)
            {
                if (condition()) return true;
                await Task.Delay(25, token).ConfigureAwait(false);
            }

            return condition();
        }

        #endregion
    }
}
