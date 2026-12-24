namespace MuxCloud.Server.Services
{
    using System;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Services;
    using MuxCloud.Core.Settings;
    using MuxCloud.Core.Telemetry;

    /// <summary>
    /// Housekeeping, starting immediately. Every minute: deletes accounts not verified in time and sends the operators'
    /// notifications that are due, and refreshes the list of temporary email services when it is due. Every hour: prunes request history, old signup events, and old invitation records of
    /// deleted tenants, and deletes one-time tokens that expired more than a day ago. A failed pass is logged and the loop continues.
    /// Thread safety: run one loop per instance.
    /// </summary>
    public class MaintenanceLoop
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly RequestHistoryService _RequestHistory;
        private readonly Action<string> _Log;
        private readonly Action<string> _LogError;
        private readonly SignupService _Signups;
        private readonly AdminNotificationService _Admins;
        private readonly MuxCloudSettings _Settings;
        private readonly DisposableDomainList _DisposableDomains;
        private const int _MinutesPerPrune = 60;
        private static readonly TimeSpan _Interval = TimeSpan.FromMinutes(1);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="requestHistory">Request history service.</param>
        /// <param name="signups">Signup service.</param>
        /// <param name="admins">Operator notifications.</param>
        /// <param name="settings">Settings, read on every pass.</param>
        /// <param name="disposableDomains">Temporary email services, refreshed when due.</param>
        /// <param name="log">Informational log sink.</param>
        /// <param name="logError">Error log sink.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public MaintenanceLoop(DatabaseDriverBase db, RequestHistoryService requestHistory, SignupService signups, AdminNotificationService admins, MuxCloudSettings settings, DisposableDomainList disposableDomains, Action<string> log, Action<string> logError)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(requestHistory);
            ArgumentNullException.ThrowIfNull(signups);
            ArgumentNullException.ThrowIfNull(admins);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(disposableDomains);
            ArgumentNullException.ThrowIfNull(log);
            ArgumentNullException.ThrowIfNull(logError);
            _Db = db;
            _RequestHistory = requestHistory;
            _Signups = signups;
            _Admins = admins;
            _Settings = settings;
            _DisposableDomains = disposableDomains;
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
                    int minute = 0;
                    do
                    {
                        long expired = await RunTaskAsync("unverified_account_delete", async () => await _Signups.DeleteExpiredAsync(DateTime.UtcNow, token).ConfigureAwait(false)).ConfigureAwait(false);
                        if (expired > 0) _Log("deleted " + expired + " accounts not verified in time");
                        await RunTaskAsync("operator_notifications", async () => await _Admins.RunDueAsync(DateTime.UtcNow, token).ConfigureAwait(false)).ConfigureAwait(false);
                        await RunTaskAsync("email_domain_list_refresh", async () =>
                        {
                            if (_Settings.Signup.ScreenEmailDomains && await _DisposableDomains.RefreshIfDueAsync(_Settings.Signup.EmailDomainListRefreshHours, DateTime.UtcNow, token).ConfigureAwait(false)) _Log("downloaded the list of temporary email services, " + _DisposableDomains.Count + " domains");
                            return 0;
                        }).ConfigureAwait(false);
                        if (minute++ % _MinutesPerPrune != 0) continue;
                        long pruned = await RunTaskAsync("request_history_prune", async () => await _RequestHistory.PruneAsync(token).ConfigureAwait(false)).ConfigureAwait(false);
                        if (pruned > 0) _Log("pruned " + pruned + " request history entries");
                        await RunTaskAsync("one_time_token_prune", async () => await _Db.OneTimeTokens.DeleteExpiredAsync(DateTime.UtcNow.AddDays(-1), token).ConfigureAwait(false)).ConfigureAwait(false);
                        await RunTaskAsync("invitation_prune", async () => await _Db.Invitations.DeleteOrphansBeforeAsync(DateTime.UtcNow.AddDays(-InvitationService.OrphanDays), token).ConfigureAwait(false)).ConfigureAwait(false);
                        await RunTaskAsync("signup_event_prune", async () => await _Admins.PruneAsync(DateTime.UtcNow, token).ConfigureAwait(false)).ConfigureAwait(false);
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
