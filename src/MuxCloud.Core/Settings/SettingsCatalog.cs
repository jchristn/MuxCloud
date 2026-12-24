namespace MuxCloud.Core.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Enums;

    /// <summary>
    /// Every runtime setting an administrator can read and change, with its type, range, default, secrecy, overriding
    /// environment variable, and whether a change applies live or after a restart. Live fields are read by the running
    /// services on each use, so changing them on the running settings object takes effect at once; restart fields are
    /// captured when the server starts.
    /// Thread safety: immutable; safe to use concurrently.
    /// </summary>
    public static class SettingsCatalog
    {
        #region Public-Members

        /// <summary>
        /// Every field, in display order (section by section).
        /// </summary>
        public static IReadOnlyList<SettingsField> All { get; } = Build();

        #endregion

        #region Private-Members

        private const SettingsApplyModeEnum Live = SettingsApplyModeEnum.Live;
        private const SettingsApplyModeEnum Restart = SettingsApplyModeEnum.Restart;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Find a field by path, ignoring case.
        /// </summary>
        /// <param name="path">Path, for example auth.accessTokenMinutes.</param>
        /// <returns>Field, or null.</returns>
        public static SettingsField? Find(string? path)
        {
            if (String.IsNullOrWhiteSpace(path)) return null;
            return All.FirstOrDefault(f => String.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Whether a path is a section or nested group that contains fields, for example email or email.mailgun.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <returns>True for a group.</returns>
        public static bool IsGroup(string? path)
        {
            if (String.IsNullOrWhiteSpace(path)) return false;
            return All.Any(f => f.Path.StartsWith(path + ".", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Whether a field is overridden by an environment variable in the given settings.
        /// </summary>
        /// <param name="settings">Settings carrying <see cref="MuxCloudSettings.EnvironmentOverrides"/>.</param>
        /// <param name="field">Field.</param>
        /// <returns>True when overridden.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static bool IsEnvironmentOverridden(MuxCloudSettings settings, SettingsField field)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(field);
            return settings.EnvironmentOverrides.Any(o => String.Equals(o, field.Path, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Validate every field of loaded settings, for failing fast at startup.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <returns>Errors; empty when valid.</returns>
        /// <exception cref="ArgumentNullException">settings is null.</exception>
        public static List<SettingsFieldError> Validate(MuxCloudSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            List<SettingsFieldError> errors = new List<SettingsFieldError>();
            foreach (SettingsField field in All)
            {
                if (field.Format == SettingsTextFormatEnum.SigningKey) continue;
                SettingsFieldError? error = field.Check(field.Read(settings));
                if (error != null) errors.Add(error);
            }

            return errors;
        }

        #endregion

        #region Private-Methods

        private static List<SettingsField> Build()
        {
            return new List<SettingsField>
            {
                Text("server.publicUrl", Restart, s => s.Server.PublicUrl, (s, v) => s.Server.PublicUrl = v, "Public origin used for Origin checks, cookies, and links in email.", SettingsTextFormatEnum.Url, "MUXCLOUD_PUBLIC_URL"),
                Text("server.nodeId", Restart, s => s.Server.NodeId, (s, v) => s.Server.NodeId = v, "Name of this server node, recorded on machine connections.", SettingsTextFormatEnum.NotBlank, "MUXCLOUD_NODE_ID"),
                Text("server.dashboardDirectory", Restart, s => s.Server.DashboardDirectory, (s, v) => s.Server.DashboardDirectory = v, "Directory holding the built dashboard.", SettingsTextFormatEnum.NotBlank, "MUXCLOUD_DASHBOARD_DIR"),
                Flag("server.trustForwardedHeaders", Live, s => s.Server.TrustForwardedHeaders, (s, v) => s.Server.TrustForwardedHeaders = v, "Take the client IP and scheme from X-Forwarded-For and X-Forwarded-Proto. Enable only behind a trusted proxy.", "MUXCLOUD_TRUST_FORWARDED_HEADERS"),
                new SettingsField("server.additionalOrigins", SettingsFieldTypeEnum.StringList, Restart, s => new List<string>(s.Server.AdditionalOrigins), (s, v) => s.Server.AdditionalOrigins = new List<string>((List<string>)v!), "Extra browser origins allowed besides the public URL.", format: SettingsTextFormatEnum.Url),

                Text("rest.hostname", Restart, s => s.Rest.Hostname, (s, v) => s.Rest.Hostname = v, "Bind address; 0.0.0.0 or * in containers.", SettingsTextFormatEnum.Hostname, "MUXCLOUD_REST_HOST"),
                Number("rest.port", Restart, 1, 65535, s => s.Rest.Port, (s, v) => s.Rest.Port = (int)v, "Listener port.", "MUXCLOUD_REST_PORT"),
                Flag("rest.ssl", Restart, s => s.Rest.Ssl, (s, v) => s.Rest.Ssl = v, "Whether the listener terminates TLS itself.", null),

                Choice<DatabaseTypeEnum>("database.type", Restart, s => s.Database.Type, (s, v) => s.Database.Type = v, "Database engine.", "MUXCLOUD_DB_TYPE"),
                Text("database.filename", Restart, s => s.Database.Filename, (s, v) => s.Database.Filename = v, "SQLite file path.", SettingsTextFormatEnum.NotBlank, "MUXCLOUD_DB_FILENAME"),
                Text("database.server", Restart, s => s.Database.Server, (s, v) => s.Database.Server = v, "Server host for server engines.", SettingsTextFormatEnum.Hostname, "MUXCLOUD_DB_SERVER"),
                Number("database.port", Restart, 0, 65535, s => s.Database.Port, (s, v) => s.Database.Port = (int)v, "Server port; 0 uses the engine default.", "MUXCLOUD_DB_PORT"),
                Text("database.databaseName", Restart, s => s.Database.DatabaseName, (s, v) => s.Database.DatabaseName = v, "Database name for server engines.", SettingsTextFormatEnum.NotBlank, "MUXCLOUD_DB_DATABASE"),
                Text("database.username", Restart, s => s.Database.Username, (s, v) => s.Database.Username = v, "User name for server engines.", SettingsTextFormatEnum.Any, "MUXCLOUD_DB_USERNAME"),
                Secret("database.password", Restart, s => s.Database.Password, (s, v) => s.Database.Password = v, "Password for server engines.", SettingsTextFormatEnum.Any, "MUXCLOUD_DB_PASSWORD"),
                Secret("database.connectionString", Restart, s => s.Database.ConnectionString, (s, v) => s.Database.ConnectionString = v, "Full connection string that replaces the generated one.", SettingsTextFormatEnum.Any, "MUXCLOUD_DB_CONNECTION_STRING"),

                Flag("logging.consoleLogging", Restart, s => s.Logging.ConsoleLogging, (s, v) => s.Logging.ConsoleLogging = v, "Write log lines to the console.", null),
                Flag("logging.fileLogging", Restart, s => s.Logging.FileLogging, (s, v) => s.Logging.FileLogging = v, "Write log lines to a file.", null),
                Text("logging.logDirectory", Restart, s => s.Logging.LogDirectory, (s, v) => s.Logging.LogDirectory = v, "Directory for log files.", SettingsTextFormatEnum.NotBlank, null),
                Text("logging.logFilename", Restart, s => s.Logging.LogFilename, (s, v) => s.Logging.LogFilename = v, "Log file name.", SettingsTextFormatEnum.NotBlank, null),
                Number("logging.minimumSeverity", Restart, 0, 7, s => s.Logging.MinimumSeverity, (s, v) => s.Logging.MinimumSeverity = (int)v, "Minimum severity: 0 debug through 7 emergency.", null),
                new SettingsField("logging.syslogServers", SettingsFieldTypeEnum.SyslogServerList, Restart, s => s.Logging.SyslogServers.Select(x => new SyslogServerSettings { Hostname = x.Hostname, Port = x.Port }).ToList(), (s, v) => s.Logging.SyslogServers = ((List<SyslogServerSettings>)v!).Select(x => new SyslogServerSettings { Hostname = x.Hostname, Port = x.Port }).ToList(), "Syslog destinations."),

                Secret("auth.signingKey", Restart, s => s.Auth.SigningKey, (s, v) => s.Auth.SigningKey = v, "Key that protects tokens and machine secrets. Changing it signs everyone out and every machine must sign in again.", SettingsTextFormatEnum.SigningKey, "MUXCLOUD_AUTH_SIGNING_KEY"),
                Number("auth.accessTokenMinutes", Live, 15, 60, s => s.Auth.AccessTokenMinutes, (s, v) => s.Auth.AccessTokenMinutes = (int)v, "Access token lifetime in minutes.", null),
                Number("auth.adminAccessTokenMinutes", Live, 5, 60, s => s.Auth.AdminAccessTokenMinutes, (s, v) => s.Auth.AdminAccessTokenMinutes = (int)v, "Access token lifetime for administrators, in minutes.", null),
                Number("auth.adminSessionHours", Live, 1, 720, s => s.Auth.AdminSessionHours, (s, v) => s.Auth.AdminSessionHours = (int)v, "Session lifetime for administrators, in hours.", null),
                Number("auth.ipAuthRequestsPerWindow", Restart, 1, 100000, s => s.Auth.IpAuthRequestsPerWindow, (s, v) => s.Auth.IpAuthRequestsPerWindow = (int)v, "Sign-up, sign-in, refresh, sign-out, and machine enroll requests allowed per IP in each window.", null),
                Number("auth.ipAuthWindowSeconds", Restart, 10, 86400, s => s.Auth.IpAuthWindowSeconds, (s, v) => s.Auth.IpAuthWindowSeconds = (int)v, "Window for the per-IP authentication request budget, in seconds.", null),
                Number("auth.denialAuditsPerIpPerMinute", Restart, 1, 10000, s => s.Auth.DenialAuditsPerIpPerMinute, (s, v) => s.Auth.DenialAuditsPerIpPerMinute = (int)v, "Denied requests audited per IP per minute; the rest are counted and summarized.", null),
                Number("auth.statusCacheSeconds", Restart, 0, 3600, s => s.Auth.StatusCacheSeconds, (s, v) => s.Auth.StatusCacheSeconds = (int)v, "How long a tenant or account active status is cached, in seconds.", null),
                Number("auth.refreshTokenDays", Live, 1, 365, s => s.Auth.RefreshTokenDays, (s, v) => s.Auth.RefreshTokenDays = (int)v, "Refresh token lifetime in days.", null),
                Number("auth.passwordIterations", Restart, 1000, 10000000, s => s.Auth.PasswordIterations, (s, v) => s.Auth.PasswordIterations = (int)v, "PBKDF2-SHA256 iterations for new password hashes.", null),
                Number("auth.minimumPasswordLength", Live, 8, 128, s => s.Auth.MinimumPasswordLength, (s, v) => s.Auth.MinimumPasswordLength = (int)v, "Minimum password length.", null),
                Number("auth.maxLoginFailures", Restart, 1, 1000, s => s.Auth.MaxLoginFailures, (s, v) => s.Auth.MaxLoginFailures = (int)v, "Failed sign-ins per email before a lockout.", null),
                Number("auth.loginFailureWindowSeconds", Restart, 10, 86400, s => s.Auth.LoginFailureWindowSeconds, (s, v) => s.Auth.LoginFailureWindowSeconds = (int)v, "Window in which sign-in failures are counted, in seconds.", null),
                Number("auth.lockoutSeconds", Restart, 10, 86400, s => s.Auth.LockoutSeconds, (s, v) => s.Auth.LockoutSeconds = (int)v, "Lockout duration in seconds.", null),
                Number("auth.anonymousRequestsPerHour", Restart, 1, 100000, s => s.Auth.AnonymousRequestsPerHour, (s, v) => s.Auth.AnonymousRequestsPerHour = (int)v, "Signup, resend-verification, and forgot-password requests per IP per hour.", null),
                Flag("auth.requireEmailVerification", Live, s => s.Auth.RequireEmailVerification, (s, v) => s.Auth.RequireEmailVerification = v, "Require a verified email before signing in or enrolling a machine.", null),
                Text("auth.termsVersion", Live, s => s.Auth.TermsVersion, (s, v) => s.Auth.TermsVersion = v, "Terms of service version recorded when a user accepts them.", SettingsTextFormatEnum.NotBlank, null),

                Text("admin.email", Restart, s => s.Admin.Email, (s, v) => s.Admin.Email = v, "Seed administrator email, created at startup when no user has it.", SettingsTextFormatEnum.Email, "MUXCLOUD_ADMIN_EMAIL"),
                Secret("admin.password", Restart, s => s.Admin.Password, (s, v) => s.Admin.Password = v, "Seed administrator's first password, used only when the administrator is created.", SettingsTextFormatEnum.Any, "MUXCLOUD_ADMIN_PASSWORD"),

                Choice<EmailProviderEnum>("email.provider", Restart, s => s.Email.Provider, (s, v) => s.Email.Provider = v, "Email provider.", "MUXCLOUD_EMAIL_PROVIDER"),
                Text("email.fromName", Live, s => s.Email.FromName, (s, v) => s.Email.FromName = v, "Sender display name.", SettingsTextFormatEnum.NotBlank, null),
                Text("email.fromAddress", Live, s => s.Email.FromAddress, (s, v) => s.Email.FromAddress = v, "Sender address.", SettingsTextFormatEnum.Email, null),
                Text("email.supportAddress", Restart, s => s.Email.SupportAddress, (s, v) => s.Email.SupportAddress = v, "Support address shown in every footer.", SettingsTextFormatEnum.Email, null),
                Text("email.logoUrl", Restart, s => s.Email.LogoUrl, (s, v) => s.Email.LogoUrl = v, "Absolute logo URL used in messages.", SettingsTextFormatEnum.Url, null),
                Number("email.anonymousPerRecipientPerHour", Restart, 1, 1000, s => s.Email.AnonymousPerRecipientPerHour, (s, v) => s.Email.AnonymousPerRecipientPerHour = (int)v, "Verification and password reset emails one address may be sent per hour by signed-out requests.", null),
                Number("email.anonymousPerHour", Restart, 1, 100000, s => s.Email.AnonymousPerHour, (s, v) => s.Email.AnonymousPerHour = (int)v, "Verification emails, and separately password reset emails, sent per hour for signed-out requests across the service.", null),
                Text("email.file.directory", Restart, s => s.Email.File.Directory, (s, v) => s.Email.File.Directory = v, "Folder that receives rendered messages (File provider).", SettingsTextFormatEnum.NotBlank, null),
                Text("email.mailgun.domain", Live, s => s.Email.Mailgun.Domain, (s, v) => s.Email.Mailgun.Domain = v, "Mailgun sending domain.", SettingsTextFormatEnum.Hostname, "MUXCLOUD_MAILGUN_DOMAIN"),
                Secret("email.mailgun.apiKey", Live, s => s.Email.Mailgun.ApiKey, (s, v) => s.Email.Mailgun.ApiKey = v, "Mailgun API key.", SettingsTextFormatEnum.Any, "MUXCLOUD_MAILGUN_API_KEY"),
                Text("email.mailgun.baseUrl", Live, s => s.Email.Mailgun.BaseUrl, (s, v) => s.Email.Mailgun.BaseUrl = v, "Mailgun API base URL (https://api.eu.mailgun.net/v3/ for the EU region).", SettingsTextFormatEnum.Url, null),

                Number("signup.maxPerAddressPerHour", Restart, 1, 100000, s => s.Signup.MaxPerAddressPerHour, (s, v) => s.Signup.MaxPerAddressPerHour = (int)v, "Accounts created per hour from one IP address, and for one email address.", null),
                Number("signup.unverifiedLifetimeMinutes", Live, 5, 43200, s => s.Signup.UnverifiedLifetimeMinutes, (s, v) => s.Signup.UnverifiedLifetimeMinutes = (int)v, "Minutes an account may stay unverified before it is deleted.", null),
                Flag("signup.screenEmailDomains", Live, s => s.Signup.ScreenEmailDomains, (s, v) => s.Signup.ScreenEmailDomains = v, "Refuse temporary email services and domains that cannot receive email.", null),
                Number("signup.emailDomainListRefreshHours", Live, 0, 720, s => s.Signup.EmailDomainListRefreshHours, (s, v) => s.Signup.EmailDomainListRefreshHours = (int)v, "Hours between downloads of the public lists of temporary email services. 0 uses only the built-in list.", null),
                Domains("signup.blockedEmailDomains", s => s.Signup.BlockedEmailDomains, (s, v) => s.Signup.BlockedEmailDomains = v, "Extra email domains refused at signup, with their subdomains."),
                Domains("signup.allowedEmailDomains", s => s.Signup.AllowedEmailDomains, (s, v) => s.Signup.AllowedEmailDomains = v, "Email domains always accepted at signup, with their subdomains."),
                Text("signup.captchaSiteKey", Live, s => s.Signup.CaptchaSiteKey, (s, v) => s.Signup.CaptchaSiteKey = v, "Cloudflare Turnstile site key. Signup requires a CAPTCHA while both keys are set.", SettingsTextFormatEnum.Any, "MUXCLOUD_CAPTCHA_SITE_KEY"),
                Secret("signup.captchaSecretKey", Live, s => s.Signup.CaptchaSecretKey, (s, v) => s.Signup.CaptchaSecretKey = v, "Cloudflare Turnstile secret key.", SettingsTextFormatEnum.Any, "MUXCLOUD_CAPTCHA_SECRET_KEY"),

                Number("invitations.maxPerUserPerWeek", Live, 0, 100000, s => s.Invitations.MaxPerUserPerWeek, (s, v) => s.Invitations.MaxPerUserPerWeek = (int)v, "Team invitations one user may send in any 7 days, across all teams. 0 stops invitations.", null),

                new SettingsField("notifications.recipients", SettingsFieldTypeEnum.StringList, Live, s => new List<string>(s.Notifications.Recipients), (s, v) => s.Notifications.Recipients = new List<string>((List<string>)v!), "Addresses that receive signup alerts and the daily digest. Empty turns both off.", format: SettingsTextFormatEnum.Email),
                Number("notifications.signupAlertsPerHour", Live, 0, 1000, s => s.Notifications.SignupAlertsPerHour, (s, v) => s.Notifications.SignupAlertsPerHour = (int)v, "Signup alerts per hour; further signups are reported in one summary. 0 turns alerts off.", null),
                Flag("notifications.dailyDigest", Live, s => s.Notifications.DailyDigest, (s, v) => s.Notifications.DailyDigest = v, "Send a daily digest of signups, verifications, expired signups, and email sent.", null),
                Number("notifications.digestHourUtc", Live, 0, 23, s => s.Notifications.DigestHourUtc, (s, v) => s.Notifications.DigestHourUtc = (int)v, "Hour of the day, UTC, at which the digest is sent.", null),

                Number("tunnel.heartbeatSeconds", Live, 5, 300, s => s.Tunnel.HeartbeatSeconds, (s, v) => s.Tunnel.HeartbeatSeconds = (int)v, "Heartbeat interval sent to machines, in seconds. Applies to new tunnels.", null),
                Number("tunnel.missedHeartbeats", Live, 1, 20, s => s.Tunnel.MissedHeartbeats, (s, v) => s.Tunnel.MissedHeartbeats = (int)v, "Unanswered pings before a tunnel is considered dead.", null),
                Number("tunnel.handshakeTimeoutSeconds", Live, 1, 120, s => s.Tunnel.HandshakeTimeoutSeconds, (s, v) => s.Tunnel.HandshakeTimeoutSeconds = (int)v, "Seconds to wait for a machine's hello.", null),
                Number("tunnel.maxConcurrentStreams", Live, 1, 1024, s => s.Tunnel.MaxConcurrentStreams, (s, v) => s.Tunnel.MaxConcurrentStreams = (int)v, "Concurrent relay streams per tunnel. Applies to new tunnels.", null),
                Number("tunnel.maxRequestBodyBytes", Live, 1024, 104857600, s => s.Tunnel.MaxRequestBodyBytes, (s, v) => s.Tunnel.MaxRequestBodyBytes = v, "Largest relayed request body in bytes.", null),
                Number("tunnel.firstByteTimeoutSeconds", Live, 1, 600, s => s.Tunnel.FirstByteTimeoutSeconds, (s, v) => s.Tunnel.FirstByteTimeoutSeconds = (int)v, "Seconds to wait for a relayed response to start.", null),
                Number("tunnel.maxHandshakeFailures", Restart, 1, 1000, s => s.Tunnel.MaxHandshakeFailures, (s, v) => s.Tunnel.MaxHandshakeFailures = (int)v, "Failed handshakes per IP or machine before a lockout.", null),
                Number("tunnel.handshakeFailureWindowSeconds", Restart, 10, 86400, s => s.Tunnel.HandshakeFailureWindowSeconds, (s, v) => s.Tunnel.HandshakeFailureWindowSeconds = (int)v, "Window for counting handshake failures, in seconds.", null),
                Number("tunnel.drainRetryAfterSeconds", Live, 0, 3600, s => s.Tunnel.DrainRetryAfterSeconds, (s, v) => s.Tunnel.DrainRetryAfterSeconds = (int)v, "Seconds machines wait before reconnecting after a drain.", null),

                Flag("requestHistory.enabled", Live, s => s.RequestHistory.Enabled, (s, v) => s.RequestHistory.Enabled = v, "Capture request history.", null),
                Number("requestHistory.maxRequestBodyBytes", Live, 0, 1048576, s => s.RequestHistory.MaxRequestBodyBytes, (s, v) => s.RequestHistory.MaxRequestBodyBytes = (int)v, "Largest captured request body in bytes.", null),
                Number("requestHistory.maxResponseBodyBytes", Live, 0, 1048576, s => s.RequestHistory.MaxResponseBodyBytes, (s, v) => s.RequestHistory.MaxResponseBodyBytes = (int)v, "Largest captured response body in bytes.", null),
                Number("requestHistory.retentionDays", Live, 1, 3650, s => s.RequestHistory.RetentionDays, (s, v) => s.RequestHistory.RetentionDays = (int)v, "Days to keep request history.", null),

                Flag("telemetry.enable", Restart, s => s.Telemetry.Enable, (s, v) => s.Telemetry.Enable = v, "Enable telemetry.", null),
                Flag("telemetry.enableMetrics", Restart, s => s.Telemetry.EnableMetrics, (s, v) => s.Telemetry.EnableMetrics = v, "Emit metrics.", null),
                Flag("telemetry.enableTraces", Restart, s => s.Telemetry.EnableTraces, (s, v) => s.Telemetry.EnableTraces = v, "Emit traces.", null),
                Flag("telemetry.propagateContext", Restart, s => s.Telemetry.PropagateContext, (s, v) => s.Telemetry.PropagateContext = v, "Adopt inbound W3C trace context.", null),
                Text("telemetry.otlpEndpoint", Restart, s => s.Telemetry.OtlpEndpoint, (s, v) => s.Telemetry.OtlpEndpoint = v, "OTLP gRPC collector endpoint, for example http://127.0.0.1:4317. Empty turns OTLP export off.", SettingsTextFormatEnum.Any, "MUXCLOUD_OTLP_ENDPOINT"),
                Flag("telemetry.otlpTracesOnly", Restart, s => s.Telemetry.OtlpTracesOnly, (s, v) => s.Telemetry.OtlpTracesOnly = v, "Send only traces over OTLP, for an endpoint such as Tempo that accepts nothing else.", "MUXCLOUD_OTLP_TRACES_ONLY"),
                Flag("telemetry.prometheusEnable", Restart, s => s.Telemetry.PrometheusEnable, (s, v) => s.Telemetry.PrometheusEnable = v, "Serve an internal Prometheus scrape endpoint at /metrics on its own port. Never expose it publicly.", "MUXCLOUD_PROMETHEUS_ENABLE"),
                Text("telemetry.prometheusHostname", Restart, s => s.Telemetry.PrometheusHostname, (s, v) => s.Telemetry.PrometheusHostname = v, "Host name the scrape endpoint answers to; the container name inside Docker. No wildcards.", SettingsTextFormatEnum.Hostname, "MUXCLOUD_PROMETHEUS_HOSTNAME"),
                Number("telemetry.prometheusPort", Restart, 1, 65535, s => s.Telemetry.PrometheusPort, (s, v) => s.Telemetry.PrometheusPort = (int)v, "Scrape endpoint port.", "MUXCLOUD_PROMETHEUS_PORT"),
                Text("telemetry.lokiEndpoint", Restart, s => s.Telemetry.LokiEndpoint, (s, v) => s.Telemetry.LokiEndpoint = v, "Loki OTLP endpoint for server logs, for example http://127.0.0.1:3100/otlp. Empty turns log export off.", SettingsTextFormatEnum.Any, "MUXCLOUD_LOKI_ENDPOINT"),

                Flag("push.enabled", Live, s => s.Push.Enabled, (s, v) => s.Push.Enabled = v, "Send mobile push notifications.", "MUXCLOUD_PUSH_ENABLED"),
                Secret("push.expoAccessToken", Live, s => s.Push.ExpoAccessToken, (s, v) => s.Push.ExpoAccessToken = v, "Expo access token, needed only with Expo enhanced push security.", SettingsTextFormatEnum.Any, "MUXCLOUD_EXPO_ACCESS_TOKEN"),
                Text("push.expoUrl", Live, s => s.Push.ExpoUrl, (s, v) => s.Push.ExpoUrl = v, "Expo push send endpoint.", SettingsTextFormatEnum.Url, null),
                Number("push.maxDevicesPerUser", Live, 1, 1000, s => s.Push.MaxDevicesPerUser, (s, v) => s.Push.MaxDevicesPerUser = (int)v, "Most devices one user may register.", null),

                Text("clients.minimumWebVersion", Live, s => s.Clients.MinimumWebVersion, (s, v) => s.Clients.MinimumWebVersion = v, "Lowest web dashboard version accepted (X-Mux-Client web/...); older ones get 426. Empty accepts every version.", SettingsTextFormatEnum.Any, null),
                Text("clients.minimumMobileVersion", Live, s => s.Clients.MinimumMobileVersion, (s, v) => s.Clients.MinimumMobileVersion = v, "Lowest mobile app version accepted (X-Mux-Client mobile/...); older ones get 426. Empty accepts every version.", SettingsTextFormatEnum.Any, null),
                Text("clients.minimumUnidentifiedVersion", Live, s => s.Clients.MinimumUnidentifiedVersion, (s, v) => s.Clients.MinimumUnidentifiedVersion = v, "Lowest version assumed acceptable for clients without X-Mux-Client (counted as 2.0.0). Empty accepts them.", SettingsTextFormatEnum.Any, null)
            };
        }

        private static SettingsField Text(string path, SettingsApplyModeEnum mode, Func<MuxCloudSettings, string> get, Action<MuxCloudSettings, string> set, string description, SettingsTextFormatEnum format, string? env)
        {
            return new SettingsField(path, SettingsFieldTypeEnum.String, mode, s => get(s), (s, v) => set(s, ((string?)v ?? String.Empty).Trim()), description, format: format, environmentVariable: env);
        }

        private static SettingsField Domains(string path, Func<MuxCloudSettings, List<string>> get, Action<MuxCloudSettings, List<string>> set, string description)
        {
            return new SettingsField(path, SettingsFieldTypeEnum.StringList, Live, s => new List<string>(get(s)), (s, v) => set(s, new List<string>((List<string>)v!)), description, format: SettingsTextFormatEnum.Hostname);
        }

        private static SettingsField Secret(string path, SettingsApplyModeEnum mode, Func<MuxCloudSettings, string> get, Action<MuxCloudSettings, string> set, string description, SettingsTextFormatEnum format, string? env)
        {
            return new SettingsField(path, SettingsFieldTypeEnum.String, mode, s => get(s), (s, v) => set(s, (string?)v ?? String.Empty), description, secret: true, format: format, environmentVariable: env);
        }

        private static SettingsField Number(string path, SettingsApplyModeEnum mode, long minimum, long maximum, Func<MuxCloudSettings, long> get, Action<MuxCloudSettings, long> set, string description, string? env)
        {
            return new SettingsField(path, SettingsFieldTypeEnum.Integer, mode, s => get(s), (s, v) => set(s, Math.Clamp(Convert.ToInt64(v, System.Globalization.CultureInfo.InvariantCulture), minimum, maximum)), description, minimum: minimum, maximum: maximum, environmentVariable: env);
        }

        private static SettingsField Flag(string path, SettingsApplyModeEnum mode, Func<MuxCloudSettings, bool> get, Action<MuxCloudSettings, bool> set, string description, string? env)
        {
            return new SettingsField(path, SettingsFieldTypeEnum.Boolean, mode, s => get(s), (s, v) => set(s, v is bool b && b), description, environmentVariable: env);
        }

        private static SettingsField Choice<TEnum>(string path, SettingsApplyModeEnum mode, Func<MuxCloudSettings, TEnum> get, Action<MuxCloudSettings, TEnum> set, string description, string? env) where TEnum : struct, Enum
        {
            List<string> names = Enum.GetNames<TEnum>().Select(n => JsonNamingPolicy.CamelCase.ConvertName(n)).ToList();
            return new SettingsField(path, SettingsFieldTypeEnum.Enum, mode, s => JsonNamingPolicy.CamelCase.ConvertName(get(s).ToString()), (s, v) => set(s, Enum.Parse<TEnum>((string?)v ?? String.Empty, true)), description, allowedValues: names, environmentVariable: env);
        }

        #endregion
    }
}
