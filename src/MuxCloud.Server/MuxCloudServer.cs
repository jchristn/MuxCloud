namespace MuxCloud.Server
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Security;
    using MuxCloud.Core.Services;
    using MuxCloud.Core.Services.Implementations;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;
    using MuxCloud.Core.Telemetry;
    using MuxCloud.Email;
    using MuxCloud.Protocol;
    using MuxCloud.Server.Events;
    using MuxCloud.Server.Http;
    using MuxCloud.Server.Relay;
    using MuxCloud.Server.Routes;
    using MuxCloud.Server.Services;
    using MuxCloud.Server.Tunnel;
    using WatsonWebserver;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// The Mux Cloud host: REST API, machine tunnels, the relay, account events, and the dashboard, on one Watson server
    /// and one origin.
    /// Thread safety: start and stop from one thread; everything else is safe concurrently.
    /// </summary>
    public class MuxCloudServer : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Settings.
        /// </summary>
        public MuxCloudSettings Settings { get; }

        /// <summary>
        /// Database (available after <see cref="StartAsync"/>).
        /// </summary>
        public DatabaseDriverBase Database
        {
            get { return _Database ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Account service: profile, deletion, and administrative user updates.
        /// </summary>
        public AccountService Accounts
        {
            get { return _Accounts ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Signup service: signup and email verification.
        /// </summary>
        public SignupService Signups
        {
            get { return _Signups ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Session service: sign in, refresh, validation, and revocation.
        /// </summary>
        public SessionService Sessions
        {
            get { return _Sessions ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Password service: forgot, reset, change, and administrative set.
        /// </summary>
        public PasswordService Passwords
        {
            get { return _Passwords ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Machine service.
        /// </summary>
        public MachineService Machines
        {
            get { return _Machines ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Entitlement service.
        /// </summary>
        public EntitlementService Entitlements
        {
            get { return _Entitlements ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Audit service.
        /// </summary>
        public AuditService Audit
        {
            get { return _Audit ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Email service.
        /// </summary>
        public EmailService Email { get; }

        /// <summary>
        /// Push device service (available after <see cref="StartAsync"/>). Replace its Sender in tests.
        /// </summary>
        public DeviceService Devices
        {
            get { return _Devices ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Tenant lifecycle and member service (available after <see cref="StartAsync"/>).
        /// </summary>
        public TenantService Tenants
        {
            get { return _Tenants ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Tenant invitation service (available after <see cref="StartAsync"/>).
        /// </summary>
        public InvitationService Invitations
        {
            get { return _Invitations ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// API key credential service (available after <see cref="StartAsync"/>).
        /// </summary>
        public CredentialService Credentials
        {
            get { return _Credentials ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Authenticates requests that carry an API key credential.
        /// </summary>
        public CredentialAuthenticator CredentialAuth { get; }

        /// <summary>
        /// Billing provider.
        /// </summary>
        public IBillingProvider Billing { get; set; } = new NullBillingProvider();

        /// <summary>
        /// Machine, account, and entitlement event fan-out (available after <see cref="StartAsync"/>).
        /// </summary>
        public MachineEventFanout Fanout
        {
            get { return _Fanout ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Audits denied requests, with flood control.
        /// </summary>
        public DenialAuditor Denials
        {
            get { return _Denials ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Per-IP budget for the authentication routes.
        /// </summary>
        public AuthRateLimiter AuthLimiter
        {
            get { return _AuthLimiter ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Request history capture.
        /// </summary>
        public RequestHistoryService RequestHistory
        {
            get { return _RequestHistory ?? throw new InvalidOperationException("The server has not started."); }
        }

        /// <summary>
        /// Live machine tunnels.
        /// </summary>
        public ConnectionRegistry Registry { get; } = new ConnectionRegistry();

        /// <summary>
        /// Every registered REST route.
        /// </summary>
        public RouteTable Routes { get; } = new RouteTable();

        /// <summary>
        /// Account event sockets.
        /// </summary>
        public EventHub Events { get; } = new EventHub();

        /// <summary>
        /// WebSocket tickets.
        /// </summary>
        public TicketStore Tickets { get; } = new TicketStore();

        /// <summary>
        /// Origin rules.
        /// </summary>
        public OriginPolicy Origins { get; }

        /// <summary>
        /// Runtime settings management (updates, field metadata, restart requests).
        /// </summary>
        public RuntimeSettingsService RuntimeSettings { get; }

        /// <summary>
        /// Dashboard files.
        /// </summary>
        public DashboardFiles Dashboard { get; }

        /// <summary>
        /// URL the listener answers on, for example http://127.0.0.1:8800.
        /// </summary>
        public string BaseUrl
        {
            get { return (Settings.Rest.Ssl ? "https" : "http") + "://" + (Settings.Rest.Hostname == "0.0.0.0" || Settings.Rest.Hostname == "*" ? "127.0.0.1" : Settings.Rest.Hostname) + ":" + Settings.Rest.Port; }
        }

        /// <summary>
        /// Start time.
        /// </summary>
        public DateTime StartedUtc { get; private set; } = DateTime.UtcNow;

        /// <summary>
        /// Log sink for informational lines.
        /// </summary>
        public Action<string>? Logger { get; set; } = null;

        /// <summary>
        /// Log sink for errors.
        /// </summary>
        public Action<string>? ErrorLogger { get; set; } = null;

        #endregion

        #region Private-Members

        private readonly CancellationTokenSource _Stopping = new CancellationTokenSource();
        private DatabaseDriverBase? _Database = null;
        private AccountService? _Accounts = null;
        private SignupService? _Signups = null;
        private SessionService? _Sessions = null;
        private PasswordService? _Passwords = null;
        private MachineService? _Machines = null;
        private EntitlementService? _Entitlements = null;
        private AuditService? _Audit = null;
        private RequestHistoryService? _RequestHistory = null;
        private DenialAuditor? _Denials = null;
        private AuthRateLimiter? _AuthLimiter = null;
        private DeviceService? _Devices = null;
        private TenantService? _Tenants = null;
        private InvitationService? _Invitations = null;
        private CredentialService? _Credentials = null;
        private MachineEventFanout? _Fanout = null;
        private ExpoPushSender? _ExpoSender = null;
        private Webserver? _Webserver = null;
        private Task? _Maintenance = null;
        private TelemetryCollector? _Telemetry = null;
        private readonly List<IDisposable> _Gauges = new List<IDisposable>();
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <exception cref="ArgumentNullException">settings is null.</exception>
        public MuxCloudServer(MuxCloudSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            Settings = settings;
            Origins = new OriginPolicy(settings.Server);
            CredentialAuth = new CredentialAuthenticator(this);
            RuntimeSettings = new RuntimeSettingsService(settings);
            Dashboard = new DashboardFiles(settings.Server.DashboardDirectory);
            Email = new EmailService(settings) { Log = (string line) => Log(line) };
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Initialize the database, seed, and start listening.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task StartAsync(CancellationToken token = default)
        {
            StartedUtc = DateTime.UtcNow;
            _Database = await DatabaseDriverFactory.CreateAndInitializeAsync(Settings.Database, token).ConfigureAwait(false);
            Log("database " + _Database.DatabaseType + " ready" + (_Database.AppliedMigrations.Count > 0 ? ", applied migrations " + String.Join(",", _Database.AppliedMigrations) : String.Empty));
            await DatabaseSeeder.SeedAsync(_Database, Settings, (string line) => Log(line), token).ConfigureAwait(false);
            await _Database.MachineConnections.CloseOpenAsync(Settings.Server.NodeId, DateTime.UtcNow, token).ConfigureAwait(false);

            TokenProtector protector = new TokenProtector(Settings.Auth.SigningKey);
            _Audit = new AuditService(_Database) { OnError = (string line) => LogError(line) };
            _Denials = new DenialAuditor(_Audit, Settings.Auth.DenialAuditsPerIpPerMinute);
            _AuthLimiter = new AuthRateLimiter(Settings.Auth.IpAuthRequestsPerWindow, TimeSpan.FromSeconds(Settings.Auth.IpAuthWindowSeconds));
            _Entitlements = new EntitlementService(_Database);
            OneTimeTokenService oneTimeTokens = new OneTimeTokenService(_Database);
            AttemptLimiter anonymousLimiter = new AttemptLimiter(Settings.Auth.AnonymousRequestsPerHour, TimeSpan.FromHours(1), TimeSpan.FromHours(1));
            _Sessions = new SessionService(_Database, Settings, protector, _Audit);
            _Passwords = new PasswordService(_Database, Settings, Email, _Audit, _Sessions, oneTimeTokens, anonymousLimiter);
            _Signups = new SignupService(_Database, Settings, Email, _Audit, _Passwords, oneTimeTokens, anonymousLimiter);
            _Accounts = new AccountService(_Database, Email, _Audit);
            _Machines = new MachineService(_Database, Settings, protector, _Sessions, _Entitlements, Email, _Audit);
            _Tenants = new TenantService(_Database, _Sessions, _Machines, _Audit);
            _Invitations = new InvitationService(_Database, Settings, Email, _Sessions, _Audit);
            _Credentials = new CredentialService(_Database, protector, _Sessions, _Audit);
            _RequestHistory = new RequestHistoryService(_Database, Settings.RequestHistory, (string line) => LogError(line));
            _ExpoSender = new ExpoPushSender(Settings.Push);
            _Devices = new DeviceService(_Database, Settings.Push, _Entitlements, _ExpoSender, _Sessions.Authorization) { Log = (string line) => LogError(line) };
            _Fanout = new MachineEventFanout(this);
            _Gauges.Add(TunnelMetrics.Online.Register(() => Registry.Count));
            _Gauges.Add(EventMetrics.Subscribers.Register(() => Events.Count));
            _Telemetry = TelemetryCollector.Start(Settings.Telemetry, Settings.Server.NodeId, (string line) => LogError(line));
            if (_Telemetry.Exports.Count > 0) Log("telemetry exporting " + String.Join(", ", _Telemetry.Exports));

            _Webserver = BuildWebserver();
            _Webserver.Start(_Stopping.Token);
            MaintenanceLoop maintenance = new MaintenanceLoop(_Database, _RequestHistory, (string line) => Log(line), (string line) => LogError(line));
            _Maintenance = Task.Run(() => maintenance.RunAsync(_Stopping.Token), CancellationToken.None);
            Log("listening on " + BaseUrl + " (public " + Settings.Server.PublicUrl + ")" + (Dashboard.Available ? ", dashboard from " + Dashboard.Root : ", no dashboard at " + Dashboard.Root));
        }

        /// <summary>
        /// Drain tunnels (machines reconnect after the drain delay) and stop listening.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            try
            {
                await Registry.DrainAsync(Settings.Tunnel.DrainRetryAfterSeconds).ConfigureAwait(false);
            }
            catch (Exception e)
            {
                LogError("drain failed: " + e.Message);
            }

            try
            {
                _Stopping.Cancel();
                if (_Webserver != null && _Webserver.IsListening) _Webserver.Stop();
            }
            catch (Exception e)
            {
                LogError("stop failed: " + e.Message);
            }
        }

        /// <summary>
        /// Write an informational log line.
        /// </summary>
        /// <param name="line">Line.</param>
        public void Log(string line)
        {
            try
            {
                Logger?.Invoke(line);
                _Telemetry?.Log(line);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Write an error log line.
        /// </summary>
        /// <param name="line">Line.</param>
        public void LogError(string line)
        {
            try
            {
                (ErrorLogger ?? Logger)?.Invoke(line);
                _Telemetry?.LogError(line);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Release resources.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Private-Methods

        /// <summary>
        /// Release resources.
        /// </summary>
        /// <param name="disposing">Whether managed resources are released.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing)
            {
                try
                {
                    _Stopping.Cancel();
                    if (_Webserver != null && _Webserver.IsListening) _Webserver.Stop();
                    _Webserver?.Dispose();
                }
                catch (Exception)
                {
                }

                foreach (IDisposable gauge in _Gauges) gauge.Dispose();
                _Gauges.Clear();
                _Telemetry?.Dispose();
                _ExpoSender?.Dispose();
                _Database?.Dispose();
                _Stopping.Dispose();
            }

            _Disposed = true;
        }

        private Webserver BuildWebserver()
        {
            WebserverSettings settings = new WebserverSettings(Settings.Rest.Hostname, Settings.Rest.Port, Settings.Rest.Ssl);
            settings.Headers.DefaultHeaders.Clear();
            settings.WebSockets.Enable = true;
            settings.WebSockets.MaxMessageSize = 32 * 1024 * 1024;
            settings.Telemetry.Enable = Settings.Telemetry.Enable;
            settings.Telemetry.EnableMetrics = Settings.Telemetry.EnableMetrics;
            settings.Telemetry.EnableTraces = Settings.Telemetry.EnableTraces;
            settings.Telemetry.PropagateContext = Settings.Telemetry.PropagateContext;
            Webserver app = new Webserver(settings, DefaultRouteAsync);
            RequestPipeline pipeline = new RequestPipeline(this);
            app.Routes.PreRouting = pipeline.PreRoutingAsync;
            app.Routes.AuthenticateRequest = (HttpContextBase ctx) => pipeline.AuthenticateAsync(ctx, app.Routes.PostAuthentication);
            app.Routes.Preflight = PreflightAsync;
            app.Routes.PostRouting = PostRoutingAsync;
            ConfigureOpenApi(app);

            new HealthRoutes(this).Register(app);
            new AuthRoutes(this).Register(app);
            new AccountRoutes(this).Register(app);
            new MachineRoutes(this).Register(app);
            new BillingRoutes(this).Register(app);
            new TicketRoutes(this).Register(app);
            new SettingsRoutes(this).Register(app);
            new DeviceRoutes(this).Register(app);
            new AdminRoutes(this).Register(app);
            new RequestHistoryRoutes(this).Register(app);
            new AuditRoutes(this).Register(app);
            new TenantRoutes(this).Register(app);
            new SecurityRoutes(this).Register(app);

            TunnelEndpoint tunnel = new TunnelEndpoint(this);
            app.WebSocket(TunnelProtocol.TunnelPath, tunnel.HandleAsync);
            app.WebSocket(TunnelEndpoint.LegacyPath, tunnel.HandleLegacyAsync);
            app.WebSocket("/v3.0/events", new EventsEndpoint(this).HandleAsync);
            app.WebSocket(RelayWebSocketHandler.Path, new RelayWebSocketHandler(this).HandleAsync);
            return app;
        }

        private void ConfigureOpenApi(Webserver app)
        {
            OpenApiSettings openApi = new OpenApiSettings
            {
                DocumentPath = "/openapi.json",
                SwaggerUiPath = "/swagger",
                EnableSwaggerUi = true,
                Info = new OpenApiInfo
                {
                    Title = "Mux Cloud API",
                    Version = MuxCloud.Core.Constants.Version,
                    Description = "Accounts, machines, billing, and the relay to your mux machines. See REST_API.md and WEBSOCKETS_API.md."
                },
                IncludePreAuthRoutes = true,
                IncludePostAuthRoutes = true,
                IncludeContentRoutes = false
            };
            openApi.SecuritySchemes["bearerAuth"] = new OpenApiSecurityScheme { Type = "http", Scheme = "bearer", BearerFormat = "opaque", Description = "Access token from POST /v3.0/api/auth/login with client mobile." };
            openApi.SecuritySchemes["accessKey"] = new OpenApiSecurityScheme { Type = "apiKey", In = "header", Name = "x-access-key", Description = "API key credential: x-access-key with x-secret-key, or with x-date, x-nonce, and x-signature (see REST_API.md)." };
            openApi.SecuritySchemes["cookieAuth"] = new OpenApiSecurityScheme { Type = "apiKey", In = "cookie", Name = MuxCloud.Core.Constants.SessionCookieName, Description = "Session cookie set by POST /v3.0/api/auth/login with client web." };
            app.UseOpenApi(openApi);
        }

        private async Task DefaultRouteAsync(HttpContextBase ctx)
        {
            string path = ctx.Request.Url.RawWithoutQuery ?? "/";
            if (RelayHandler.TryParse(path, out string machineId, out string localPath))
            {
                RelayHandler relay = new RelayHandler(this);
                await Api.RunAsync(ctx, this, (RequestContext rc) => relay.HandleAsync(ctx, rc, machineId, localPath)).ConfigureAwait(false);
                return;
            }

            bool api = path.StartsWith("/v3.0/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/v1.0/", StringComparison.OrdinalIgnoreCase);
            if (!api && (ctx.Request.Method == HttpMethod.GET || ctx.Request.Method == HttpMethod.HEAD))
            {
                try
                {
                    if (await Dashboard.TryServeAsync(ctx).ConfigureAwait(false)) return;
                }
                catch (Exception e)
                {
                    LogError("dashboard file failed for " + path + ": " + e.Message);
                }
            }

            RequestContext context = await RequestContextFactory.GetAsync(ctx, this).ConfigureAwait(false);
            await Api.SendErrorAsync(ctx, context, 404, MuxCloud.Core.Exceptions.ErrorCodes.NotFound, "No route for " + ctx.Request.Method + " " + path + ".").ConfigureAwait(false);
        }

        private async Task PreflightAsync(HttpContextBase ctx)
        {
            ApplyCors(ctx);
            ctx.Response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, PUT, DELETE, OPTIONS, HEAD");
            ctx.Response.Headers.Add("Access-Control-Allow-Headers", "Content-Type, Authorization, X-Api-Key, X-Mux-Client, X-Correlation-Id");
            ctx.Response.Headers.Add("Access-Control-Max-Age", "86400");
            ctx.Response.StatusCode = 204;
            await ctx.Response.Send(ctx.Token).ConfigureAwait(false);
        }

        private Task PostRoutingAsync(HttpContextBase ctx)
        {
            try
            {
                ctx.Timestamp.End = DateTime.UtcNow;
                ApplyCors(ctx);
                RequestContext? rc = ctx.Metadata as RequestContext;
                string path = rc != null && rc.IsRelay ? "/m/{machineId}/*" : (ctx.Request.Url.RawWithoutQuery ?? String.Empty);
                Log(ctx.Request.Method + " " + path + " " + ctx.Response.StatusCode + " (" + (ctx.Timestamp.TotalMs.HasValue ? ctx.Timestamp.TotalMs.Value.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) : "?") + "ms)");
                _RequestHistory?.Capture(ctx);
            }
            catch (Exception e)
            {
                LogError("post-routing failed: " + e.Message);
            }

            return Task.CompletedTask;
        }

        private void ApplyCors(HttpContextBase ctx)
        {
            string? origin = ctx.Request.RetrieveHeaderValue("Origin");
            if (String.IsNullOrEmpty(origin) || !Origins.IsAllowed(origin) || ctx.Response.ResponseStarted) return;
            ctx.Response.Headers.Add("Access-Control-Allow-Origin", origin);
            ctx.Response.Headers.Add("Access-Control-Allow-Credentials", "true");
            ctx.Response.Headers.Add("Vary", "Origin");
            ctx.Response.Headers.Add("Access-Control-Expose-Headers", "X-Request-Id, X-Correlation-Id, Retry-After");
        }

        #endregion
    }
}
