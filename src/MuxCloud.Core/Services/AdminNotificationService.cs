namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Tells the operators about signups: an alert for each one up to an hourly limit, a summary of the rest, and a daily
    /// digest. Recipients come from the notifications settings. The facts are audit records, so the digest survives restarts
    /// and still names accounts that were deleted.
    /// Thread safety: safe to call concurrently; run <see cref="RunDueAsync"/> from one loop.
    /// </summary>
    public class AdminNotificationService
    {
        #region Private-Members

        private const int _MaxRecordsPerList = 5000;
        private static readonly TimeSpan _DigestRetry = TimeSpan.FromMinutes(15);
        private readonly DatabaseDriverBase _Db;
        private readonly MuxCloudSettings _Settings;
        private readonly IAccountNotifier _Notifier;
        private readonly AuditService _Audit;
        private readonly object _Lock = new object();
        private DateTime _WindowStartUtc = DateTime.MinValue;
        private int _Alerts = 0;
        private int _Withheld = 0;
        private DateTime _LastDigestAttemptUtc = DateTime.MinValue;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="settings">Settings; the notifications section is read on every use.</param>
        /// <param name="notifier">Notifier.</param>
        /// <param name="audit">Audit service.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public AdminNotificationService(DatabaseDriverBase db, MuxCloudSettings settings, IAccountNotifier notifier, AuditService audit)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(notifier);
            ArgumentNullException.ThrowIfNull(audit);
            _Db = db;
            _Settings = settings;
            _Notifier = notifier;
            _Audit = audit;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record a signup and alert the recipients, or count it for the hourly summary once the alert limit is reached.
        /// </summary>
        /// <param name="user">New user.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public async Task RegisteredAsync(User user, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            await WriteAsync(SignupEvents.Registered, "success", user, sourceIp, token).ConfigureAwait(false);
            NotificationSettings settings = _Settings.Notifications;
            if (settings.Recipients.Count == 0 || settings.SignupAlertsPerHour == 0) return;
            lock (_Lock)
            {
                // A finished hour with withheld alerts is left for RunDueAsync, which reports and resets it.
                if (_Withheld == 0 && DateTime.UtcNow - _WindowStartUtc >= TimeSpan.FromHours(1))
                {
                    _WindowStartUtc = DateTime.UtcNow;
                    _Alerts = 0;
                }

                if (_Alerts >= settings.SignupAlertsPerHour)
                {
                    _Withheld++;
                    return;
                }

                _Alerts++;
            }

            foreach (string recipient in new List<string>(settings.Recipients)) await _Notifier.SendSignupAlertAsync(recipient, user, sourceIp ?? String.Empty, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Record that an account's email address was verified.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task VerifiedAsync(User user, CancellationToken token = default)
        {
            return WriteAsync(SignupEvents.Verified, "success", user, null, token);
        }

        /// <summary>
        /// Record that an account was deleted because it was not verified in time.
        /// </summary>
        /// <param name="user">Deleted user.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task ExpiredAsync(User user, CancellationToken token = default)
        {
            return WriteAsync(SignupEvents.Expired, "success", user, null, token);
        }

        /// <summary>
        /// Record a signup refused because of its email domain.
        /// </summary>
        /// <param name="email">Address that was refused.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task RefusedAsync(string email, string? sourceIp, CancellationToken token = default)
        {
            return _Audit.WriteAsync(SignupEvents.Refused, "denied", null, null, "email", null, sourceIp, email, token);
        }

        /// <summary>
        /// Send whatever is due: the summary of withheld signup alerts once their hour is over, and the daily digest. The
        /// digest covers the 24 hours before the latest digest hour and is sent once; a failed one is retried after 15
        /// minutes.
        /// </summary>
        /// <param name="nowUtc">Current time, UTC.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Messages accepted by the provider.</returns>
        public async Task<int> RunDueAsync(DateTime nowUtc, CancellationToken token = default)
        {
            NotificationSettings settings = _Settings.Notifications;
            if (settings.Recipients.Count == 0) return 0;
            int sent = await SendSummaryAsync(nowUtc, settings, token).ConfigureAwait(false);
            if (!settings.DailyDigest || _Settings.Email.Provider == EmailProviderEnum.Disabled) return sent;

            DateTime due = nowUtc.Date.AddHours(settings.DigestHourUtc);
            if (due > nowUtc) due = due.AddDays(-1);
            if (nowUtc - _LastDigestAttemptUtc < _DigestRetry) return sent;
            PagedResult<AuditRecord> done = await _Db.Audit.EnumerateAsync(new AuditFilter { EventType = SignupEvents.DigestSent, FromUtc = due }, new ListQuery { PageSize = 1 }, token).ConfigureAwait(false);
            if (done.TotalCount > 0) return sent;

            _LastDigestAttemptUtc = nowUtc;
            SignupDigest digest = await BuildDigestAsync(due.AddDays(-1), due, token).ConfigureAwait(false);
            int accepted = 0;
            foreach (string recipient in new List<string>(settings.Recipients))
            {
                if (await _Notifier.SendSignupDigestAsync(recipient, digest, token).ConfigureAwait(false)) accepted++;
            }

            if (accepted > 0) await _Audit.WriteAsync(SignupEvents.DigestSent, "success", null, null, "email", null, null, null, token).ConfigureAwait(false);
            return sent + accepted;
        }

        /// <summary>
        /// Collect a period's digest.
        /// </summary>
        /// <param name="fromUtc">Start, UTC, inclusive.</param>
        /// <param name="toUtc">End, UTC, exclusive.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Digest; each list holds at most 5000 records.</returns>
        public async Task<SignupDigest> BuildDigestAsync(DateTime fromUtc, DateTime toUtc, CancellationToken token = default)
        {
            PagedResult<AuditRecord> refused = await _Db.Audit.EnumerateAsync(new AuditFilter { EventType = SignupEvents.Refused, FromUtc = fromUtc, ToUtc = toUtc }, new ListQuery { PageSize = 1 }, token).ConfigureAwait(false);
            return new SignupDigest
            {
                FromUtc = fromUtc,
                ToUtc = toUtc,
                SignedUp = await ListAsync(SignupEvents.Registered, fromUtc, toUtc, token).ConfigureAwait(false),
                Verified = await ListAsync(SignupEvents.Verified, fromUtc, toUtc, token).ConfigureAwait(false),
                Expired = await ListAsync(SignupEvents.Expired, fromUtc, toUtc, token).ConfigureAwait(false),
                Emails = await ListAsync(SignupEvents.EmailSent, fromUtc, toUtc, token).ConfigureAwait(false),
                Refused = refused.TotalCount
            };
        }

        /// <summary>
        /// Delete the events behind the digest once they are older than <see cref="SignupEvents.RetentionDays"/> days.
        /// </summary>
        /// <param name="nowUtc">Current time, UTC.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Records deleted.</returns>
        public async Task<long> PruneAsync(DateTime nowUtc, CancellationToken token = default)
        {
            long deleted = 0;
            foreach (string type in SignupEvents.All) deleted += await _Db.Audit.DeleteByFilterAsync(new AuditFilter { EventType = type, ToUtc = nowUtc.AddDays(-SignupEvents.RetentionDays) }, token).ConfigureAwait(false);
            return deleted;
        }

        #endregion

        #region Private-Methods

        private Task WriteAsync(string eventType, string result, User user, string? sourceIp, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(user);
            return _Audit.WriteAsync(eventType, result, null, user.Id, "user", user.Id, sourceIp, user.Email, token);
        }

        private async Task<int> SendSummaryAsync(DateTime nowUtc, NotificationSettings settings, CancellationToken token)
        {
            int withheld;
            DateTime since;
            lock (_Lock)
            {
                if (_Withheld == 0 || nowUtc - _WindowStartUtc < TimeSpan.FromHours(1)) return 0;
                withheld = _Withheld;
                since = _WindowStartUtc;
                _Withheld = 0;
                _Alerts = 0;
                _WindowStartUtc = nowUtc;
            }

            int accepted = 0;
            foreach (string recipient in new List<string>(settings.Recipients))
            {
                if (await _Notifier.SendSignupSummaryAsync(recipient, withheld, since, token).ConfigureAwait(false)) accepted++;
            }

            return accepted;
        }

        private async Task<List<AuditRecord>> ListAsync(string eventType, DateTime fromUtc, DateTime toUtc, CancellationToken token)
        {
            List<AuditRecord> records = new List<AuditRecord>();
            AuditFilter filter = new AuditFilter { EventType = eventType, FromUtc = fromUtc, ToUtc = toUtc };
            ListQuery query = new ListQuery { PageNumber = 1, PageSize = 1000 };
            while (records.Count < _MaxRecordsPerList)
            {
                PagedResult<AuditRecord> page = await _Db.Audit.EnumerateAsync(filter, query, token).ConfigureAwait(false);
                records.AddRange(page.Items);
                if (page.Items.Count < query.PageSize) break;
                query.PageNumber++;
            }

            records.Reverse();
            return records;
        }

        #endregion
    }
}
