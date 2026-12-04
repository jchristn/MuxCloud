namespace MuxCloud.Server.Services
{
    using System;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Telemetry;

    /// <summary>
    /// Hourly housekeeping, starting immediately: prunes request history and deletes one-time tokens that expired more than a
    /// day ago. A failed pass is logged and the loop continues.
    /// Thread safety: run one loop per instance.
    /// </summary>
    public class MaintenanceLoop
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly RequestHistoryService _RequestHistory;
        private readonly Action<string> _Log;
        private readonly Action<string> _LogError;
        private static readonly TimeSpan _Interval = TimeSpan.FromHours(1);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="requestHistory">Request history service.</param>
        /// <param name="log">Informational log sink.</param>
        /// <param name="logError">Error log sink.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public MaintenanceLoop(DatabaseDriverBase db, RequestHistoryService requestHistory, Action<string> log, Action<string> logError)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(requestHistory);
            ArgumentNullException.ThrowIfNull(log);
            ArgumentNullException.ThrowIfNull(logError);
            _Db = db;
            _RequestHistory = requestHistory;
            _Log = log;
            _LogError = logError;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Run passes until canceled.
        /// </summary>
        /// <param name="token">Cancellation token; canceling ends the loop without an exception.</param>
        /// <returns>Task that completes when the loop ends.</returns>
        public async Task RunAsync(CancellationToken token = default)
        {
            try
            {
                using (PeriodicTimer timer = new PeriodicTimer(_Interval))
                {
                    do
                    {
                        long pruned = await RunTaskAsync("request_history_prune", async () => await _RequestHistory.PruneAsync(token).ConfigureAwait(false)).ConfigureAwait(false);
                        if (pruned > 0) _Log("pruned " + pruned + " request history entries");
                        await RunTaskAsync("one_time_token_prune", async () => await _Db.OneTimeTokens.DeleteExpiredAsync(DateTime.UtcNow.AddDays(-1), token).ConfigureAwait(false)).ConfigureAwait(false);
                    }
                    while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false));
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        #endregion

        #region Private-Methods

        // One task in its own span, timed and counted; a failure is logged and does not stop the other tasks.
        private async Task<long> RunTaskAsync(string task, Func<Task<long>> work)
        {
            long started = Stopwatch.GetTimestamp();
            using (Activity? span = MuxCloudTelemetry.StartSpan("maintenance " + task))
            {
                try
                {
                    long pruned = await work().ConfigureAwait(false);
                    MaintenanceMetrics.Run(task, "success", pruned, Stopwatch.GetElapsedTime(started).TotalSeconds);
                    return pruned;
                }
                catch (Exception e) when (!(e is OperationCanceledException))
                {
                    MaintenanceMetrics.Run(task, "failure", 0, Stopwatch.GetElapsedTime(started).TotalSeconds);
                    MuxCloudTelemetry.Fail(span, e.GetType().Name);
                    _LogError("maintenance " + task + " failed: " + e.Message);
                    return 0;
                }
            }
        }

        #endregion
    }
}
