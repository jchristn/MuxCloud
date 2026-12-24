namespace MuxCloud.Email
{
    using System;
    using System.Diagnostics;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Services;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;
    using MuxCloud.Core.Telemetry;
    using MuxCloud.Email.Providers;
    using MuxCloud.Email.Templates;

    /// <summary>
    /// Renders templates in the Mux Cloud brand and hands them to the configured provider. Delivery failures are logged
    /// and never thrown to callers.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class EmailService : IAccountNotifier
    {
        #region Public-Members

        /// <summary>
        /// Provider in use.
        /// </summary>
        public IEmailProvider Provider { get; }

        /// <summary>
        /// Brand used for every message.
        /// </summary>
        public EmailBrand Brand { get; }

        /// <summary>
        /// Called with a log line for each send and failure, or null.
        /// </summary>
        public Action<string>? Log { get; set; } = null;

        /// <summary>
        /// Called after each attempt with the recipient, the template key, and the result (success, failure, or skipped), or
        /// null. Exceptions it throws are logged.
        /// </summary>
        public Func<string, string, string, Task>? Recorder { get; set; } = null;

        #endregion

        #region Private-Members

        private readonly MuxCloudSettings _Settings;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate from settings.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <exception cref="ArgumentNullException">settings is null.</exception>
        public EmailService(MuxCloudSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            _Settings = settings;
            Provider = CreateProvider(settings);
            string web = settings.Server.PublicUrl;
            Brand = new EmailBrand
            {
                Name = "Mux Cloud",
                LogoUrl = settings.Email.LogoUrl,
                PrimaryColor = "#111111",
                OnPrimaryColor = "#FFFFFF",
                SupportEmail = settings.Email.SupportAddress,
                WebUrl = web,
                PrivacyUrl = web + "/legal/privacy",
                TermsUrl = web + "/legal/terms"
            };
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create the provider configured in settings.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <returns>Provider.</returns>
        public static IEmailProvider CreateProvider(MuxCloudSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            switch (settings.Email.Provider)
            {
                case EmailProviderEnum.File:
                    return new FileEmailProvider(settings.Email.File.Directory);
                case EmailProviderEnum.Mailgun:
                    return new MailgunEmailProvider(settings.Email.Mailgun);
                default:
                    return new DisabledEmailProvider();
            }
        }

        /// <summary>
        /// Render a template without sending it.
        /// </summary>
        /// <param name="template">Template.</param>
        /// <returns>Rendered message.</returns>
        public EmailRendered Render(EmailTemplate template)
        {
            ArgumentNullException.ThrowIfNull(template);
            return StandardEmailLayout.Instance.Render(template.Compose(), Brand);
        }

        /// <summary>
        /// Render and send a template.
        /// </summary>
        /// <param name="to">Recipient.</param>
        /// <param name="template">Template.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the provider accepted the message.</returns>
        public async Task<bool> SendAsync(string to, EmailTemplate template, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(template);
            if (String.IsNullOrWhiteSpace(to)) return false;
            long started = Stopwatch.GetTimestamp();
            using (Activity? span = MuxCloudTelemetry.StartSpan("email send", ActivityKind.Client))
            {
                span?.SetTag("muxcloud.email.template", TelemetryLabels.Token(template.Key));
                span?.SetTag("muxcloud.email.provider", TelemetryLabels.Token(Provider.Name));
                try
                {
                    bool sent = await DeliverAsync(to, template, token).ConfigureAwait(false);
                    IntegrationMetrics.Email(template.Key, Provider.Name, sent ? "sent" : "skipped", Stopwatch.GetElapsedTime(started).TotalSeconds);
                    await RecordAsync(to, template.Key, sent ? "success" : "skipped").ConfigureAwait(false);
                    return sent;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception e)
                {
                    IntegrationMetrics.Email(template.Key, Provider.Name, "failed", Stopwatch.GetElapsedTime(started).TotalSeconds);
                    MuxCloudTelemetry.Fail(span, e.GetType().Name);
                    Log?.Invoke("email " + template.Key + " via " + Provider.Name + " failed: " + e.Message);
                    await RecordAsync(to, template.Key, "failure").ConfigureAwait(false);
                    return false;
                }
            }
        }

        /// <inheritdoc />
        public Task SendVerificationAsync(User user, string link, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return SendAsync(user.Email, new VerifyEmailEmail { Locale = user.Locale, FirstName = user.FirstName, Link = link, LifetimeMinutes = _Settings.Signup.UnverifiedLifetimeMinutes }, token);
        }

        /// <inheritdoc />
        public Task SendWelcomeAsync(User user, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return SendAsync(user.Email, new WelcomeEmail { Locale = user.Locale, FirstName = user.FirstName, DashboardUrl = _Settings.Server.PublicUrl + "/machines" }, token);
        }

        /// <inheritdoc />
        public Task SendPasswordResetAsync(User user, string link, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return SendAsync(user.Email, new PasswordResetEmail { Locale = user.Locale, FirstName = user.FirstName, Link = link }, token);
        }

        /// <inheritdoc />
        public Task SendPasswordChangedAsync(User user, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return SendAsync(user.Email, new PasswordChangedEmail { Locale = user.Locale, FirstName = user.FirstName, ChangedUtc = DateTime.UtcNow, SupportAddress = _Settings.Email.SupportAddress }, token);
        }

        /// <inheritdoc />
        public Task SendMachineEnrolledAsync(User user, Machine machine, string sourceIp, string revokeLink, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(machine);
            return SendAsync(user.Email, new MachineEnrolledEmail
            {
                Locale = user.Locale,
                FirstName = user.FirstName,
                MachineName = machine.Name,
                Hostname = machine.Hostname,
                Os = machine.Os,
                SourceIp = sourceIp ?? String.Empty,
                EnrolledUtc = machine.CreatedUtc,
                ReviewLink = revokeLink
            }, token);
        }

        /// <inheritdoc />
        public Task SendMachineRevokedAsync(User user, Machine machine, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(machine);
            return SendAsync(user.Email, new MachineRevokedEmail { Locale = user.Locale, FirstName = user.FirstName, MachineName = machine.Name }, token);
        }

        /// <inheritdoc />
        public Task SendInvitationAsync(Invitation invitation, string tenantName, string invitedBy, string link, string locale, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(invitation);
            return SendAsync(invitation.Email, new TenantInvitationEmail { Locale = locale, TenantName = tenantName, InvitedBy = invitedBy, Role = invitation.Role, Link = link, ExpiresDays = InvitationService.ExpiryDays }, token);
        }

        /// <inheritdoc />
        public Task SendAccountDeletedAsync(User user, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return SendAsync(user.Email, new AccountDeletedEmail { Locale = user.Locale, FirstName = user.FirstName, SupportAddress = _Settings.Email.SupportAddress }, token);
        }

        /// <inheritdoc />
        public Task<bool> SendTestAsync(string to, string locale, CancellationToken token = default)
        {
            return SendAsync(to, new AdminTestEmail { Locale = locale, NodeId = _Settings.Server.NodeId, Provider = Provider.Name }, token);
        }

        /// <inheritdoc />
        public Task<bool> SendSignupAlertAsync(string to, User user, string sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return SendAsync(to, new SignupAlertEmail { Email = user.Email, Name = user.FirstName + " " + user.LastName, SourceIp = sourceIp ?? String.Empty, CreatedUtc = user.CreatedUtc, PendingVerification = user.EmailVerifiedUtc == null }, token);
        }

        /// <inheritdoc />
        public Task<bool> SendSignupSummaryAsync(string to, int count, DateTime sinceUtc, CancellationToken token = default)
        {
            return SendAsync(to, new SignupSummaryEmail { Count = count, SinceUtc = sinceUtc }, token);
        }

        /// <inheritdoc />
        public Task<bool> SendSignupDigestAsync(string to, SignupDigest digest, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(digest);
            return SendAsync(to, new SignupDigestEmail { Digest = digest }, token);
        }

        #endregion

        #region Private-Methods

        private async Task RecordAsync(string to, string key, string result)
        {
            if (Recorder == null) return;
            try
            {
                await Recorder(to.Trim(), key, result).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                Log?.Invoke("recording email " + key + " failed: " + e.Message);
            }
        }

        private async Task<bool> DeliverAsync(string to, EmailTemplate template, CancellationToken token)
        {
            EmailRendered rendered = Render(template);
            EmailMessage message = new EmailMessage
            {
                To = to.Trim(),
                FromName = _Settings.Email.FromName,
                FromAddress = _Settings.Email.FromAddress,
                Subject = rendered.Subject,
                Html = rendered.Html,
                Text = rendered.Text,
                TemplateKey = template.Key
            };
            bool sent = await Provider.SendAsync(message, token).ConfigureAwait(false);
            Log?.Invoke("email " + template.Key + " via " + Provider.Name + (sent ? " sent" : " skipped"));
            return sent;
        }

        #endregion
    }
}
