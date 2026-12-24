namespace Test.Shared
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Security;
    using MuxCloud.Core.Services;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// A seeded database with the Core services wired together, for service-level tests.
    /// </summary>
    public sealed class CoreFixture : IDisposable
    {
        #region Public-Members

        /// <summary>
        /// Settings (fast password hashing).
        /// </summary>
        public MuxCloudSettings Settings { get; }

        /// <summary>
        /// Database.
        /// </summary>
        public DatabaseDriverBase Db { get; }

        /// <summary>
        /// Notifications.
        /// </summary>
        public RecordingNotifier Notifier { get; } = new RecordingNotifier();

        /// <summary>
        /// Account service.
        /// </summary>
        public AccountService Accounts { get; }

        /// <summary>
        /// Signup service.
        /// </summary>
        public SignupService Signups { get; }

        /// <summary>
        /// Operator notifications.
        /// </summary>
        public AdminNotificationService Admins { get; }

        /// <summary>
        /// Mail domain lookup used by signup.
        /// </summary>
        public FakeMailDomainResolver Resolver { get; } = new FakeMailDomainResolver();

        /// <summary>
        /// CAPTCHA provider used by signup.
        /// </summary>
        public FakeCaptchaVerifier Captcha { get; } = new FakeCaptchaVerifier();

        /// <summary>
        /// Session service.
        /// </summary>
        public SessionService Sessions { get; }

        /// <summary>
        /// Password service.
        /// </summary>
        public PasswordService Passwords { get; }

        /// <summary>
        /// Entitlement service.
        /// </summary>
        public EntitlementService Entitlements { get; }

        /// <summary>
        /// Machine service.
        /// </summary>
        public MachineService Machines { get; }

        #endregion

        #region Constructors-and-Factories

        private CoreFixture(MuxCloudSettings settings, DatabaseDriverBase db)
        {
            Settings = settings;
            Db = db;
            TokenProtector protector = new TokenProtector(settings.Auth.SigningKey);
            AuditService audit = new AuditService(db);
            Entitlements = new EntitlementService(db) { CacheLifetime = TimeSpan.Zero };
            OneTimeTokenService oneTimeTokens = new OneTimeTokenService(db, settings.Signup);
            AnonymousEmailGuard guard = new AnonymousEmailGuard(settings);
            Admins = new AdminNotificationService(db, settings, Notifier, audit);
            AttemptLimiter anonymousLimiter = new AttemptLimiter(settings.Auth.AnonymousRequestsPerHour, TimeSpan.FromHours(1), TimeSpan.FromHours(1));
            Sessions = new SessionService(db, settings, protector, audit);
            Passwords = new PasswordService(db, settings, Notifier, audit, Sessions, oneTimeTokens, anonymousLimiter, guard, Admins);
            Signups = new SignupService(db, settings, Notifier, audit, Passwords, oneTimeTokens, anonymousLimiter, guard, new EmailDomainScreen(settings, Resolver), new SignupCaptcha(settings, Captcha), Admins);
            Accounts = new AccountService(db, Notifier, audit);
            Machines = new MachineService(db, settings, protector, Sessions, Entitlements, Notifier, audit);
        }

        /// <summary>
        /// Create a fixture on a new database.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <param name="configure">Changes the settings first, or null.</param>
        /// <returns>Fixture.</returns>
        public static async Task<CoreFixture> CreateAsync(CancellationToken token, Action<MuxCloudSettings>? configure = null)
        {
            MuxCloudSettings settings = TestSettings.Create(await TestDatabase.CreateAsync(token).ConfigureAwait(false));
            configure?.Invoke(settings);
            DatabaseDriverBase db = await DatabaseDriverFactory.CreateAndInitializeAsync(settings.Database, token).ConfigureAwait(false);
            await DatabaseSeeder.SeedAsync(db, settings, null, token).ConfigureAwait(false);
            return new CoreFixture(settings, db);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// A principal for a user acting in a tenant (default their personal tenant), as session validation builds it.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <param name="tenantId">Tenant, or null for the user's personal tenant.</param>
        /// <returns>Principal.</returns>
        /// <exception cref="InvalidOperationException">The user is not an active member of the tenant.</exception>
        public async Task<AuthenticatedPrincipal> PrincipalAsync(User user, CancellationToken token, string? tenantId = null)
        {
            AuthSession session = new AuthSession { TenantId = tenantId ?? user.TenantId, UserId = user.Id };
            return await Sessions.PrincipalForAsync(session, token).ConfigureAwait(false) ?? throw new InvalidOperationException("Not an active member.");
        }

        /// <summary>
        /// Release the database.
        /// </summary>
        public void Dispose()
        {
            Db.Dispose();
            TestDatabase.ReleasePools();
        }

        #endregion
    }
}
