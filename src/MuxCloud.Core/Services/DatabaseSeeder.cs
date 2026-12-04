namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Database.Implementations.Rows;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Security;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Idempotent first-boot seed: the protected system account, tenant, and administrator, and the free plan, which
    /// enables every feature. Runs on every start and only creates what is missing.
    /// Thread safety: call once at startup.
    /// </summary>
    public static class DatabaseSeeder
    {
        #region Public-Methods

        /// <summary>
        /// Seed missing records.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="settings">Settings.</param>
        /// <param name="log">Receives one line per created record; a generated administrator password is reported here once.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">db or settings is null.</exception>
        public static async Task SeedAsync(DatabaseDriverBase db, MuxCloudSettings settings, Action<string>? log, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(settings);
            Plan? free = await db.Plans.ReadByCodeAsync(Constants.FreePlanCode, token).ConfigureAwait(false);
            if (free == null)
            {
                free = new Plan { Code = Constants.FreePlanCode, Name = "Free", PriceCents = 0, Currency = "usd", BillingInterval = "month", Active = true, IsPublic = true };
                foreach (string key in Constants.FeatureKeys) free.Features.Add(new PlanFeature { FeatureKey = key, LimitValue = null });
                await db.Plans.CreateAsync(free, token).ConfigureAwait(false);
                log?.Invoke("seeded plan " + free.Code);
            }

            await SeedFeatureKeysAsync(db, Constants.FeatureKeyIntroductions, log, token).ConfigureAwait(false);
            await RbacSeeder.SeedAsync(db, log, token).ConfigureAwait(false);

            Tenant? tenant = await db.Tenants.ReadProtectedAsync(token).ConfigureAwait(false);
            if (tenant == null)
            {
                Account account = new Account { Name = "System", IsProtected = true };
                tenant = new Tenant { AccountId = account.Id, Name = "System", IsProtected = true };
                await db.Accounts.CreateAsync(account, token).ConfigureAwait(false);
                await db.Tenants.CreateAsync(tenant, token).ConfigureAwait(false);
                await db.Subscriptions.CreateAsync(new Subscription { AccountId = account.Id, TenantId = tenant.Id, PlanId = free.Id }, token).ConfigureAwait(false);
                log?.Invoke("seeded system tenant " + tenant.Id);
            }

            string adminEmail = AccountInput.NormalizeEmail(settings.Admin.Email);
            User? admin = await db.Users.ReadByEmailAsync(adminEmail, token).ConfigureAwait(false);
            if (admin == null)
            {
                string password = settings.Admin.Password;
                bool generated = String.IsNullOrEmpty(password);
                if (generated) password = SecretHash.CreateToken(String.Empty, 20);
                PasswordHasher hasher = new PasswordHasher { Iterations = settings.Auth.PasswordIterations };
                hasher.Hash(password, out string hash, out string salt);
                admin = new User
                {
                    TenantId = tenant.Id,
                    AccountId = tenant.AccountId,
                    Email = settings.Admin.Email,
                    EmailNormalized = adminEmail,
                    FirstName = "Mux Cloud",
                    LastName = "Administrator",
                    PasswordHash = hash,
                    PasswordSalt = salt,
                    PasswordAlgorithm = Constants.PasswordAlgorithm,
                    PasswordIterations = hasher.Iterations,
                    EmailVerifiedUtc = DateTime.UtcNow,
                    IsAdmin = true,
                    IsTenantAdmin = true,
                    IsProtected = true
                };
                await db.Users.CreateAsync(admin, token).ConfigureAwait(false);
                await db.Memberships.CreateAsync(new TenantMembership { TenantId = tenant.Id, UserId = admin.Id, Role = RoleNames.Owner, IsProtected = true }, token).ConfigureAwait(false);
                log?.Invoke("seeded administrator " + admin.Email + (generated ? " with generated password " + password + " (shown once; change it)" : String.Empty));
            }
        }

        /// <summary>
        /// Add introduced feature keys to existing plans. A key is added to a plan that lacks it when the plan was last
        /// updated before the key's migration was applied; a plan edited afterwards keeps what the administrator chose.
        /// Idempotent and safe to run on every start.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="introductions">Introduced keys.</param>
        /// <param name="log">Receives one line per plan updated, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Feature rows added.</returns>
        /// <exception cref="ArgumentNullException">db or introductions is null.</exception>
        public static async Task<int> SeedFeatureKeysAsync(DatabaseDriverBase db, IReadOnlyList<FeatureKeyIntroduction> introductions, Action<string>? log, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(introductions);
            if (introductions.Count == 0) return 0;
            int added = 0;
            List<Plan> plans = await db.Plans.EnumerateAsync(true, token).ConfigureAwait(false);
            foreach (FeatureKeyIntroduction introduction in introductions)
            {
                List<DateTime> applied = await db.Executor.QueryAsync("SELECT applied_utc FROM schema_migrations WHERE version = @v", new SqlParameters().Add("v", introduction.MigrationVersion), reader => Converters.Utc(reader, "applied_utc"), token).ConfigureAwait(false);
                if (applied.Count == 0) continue;
                foreach (Plan plan in plans)
                {
                    if (plan.LastUpdateUtc >= applied[0] || plan.Features.Exists(f => f.FeatureKey == introduction.Key)) continue;
                    PlanFeature feature = new PlanFeature { PlanId = plan.Id, FeatureKey = introduction.Key, LimitValue = introduction.LimitValue };
                    await db.Executor.ExecuteAsync(PlanFeatureRow.Insert, PlanFeatureRow.Parameters(feature), token).ConfigureAwait(false);
                    plan.Features.Add(feature);
                    added++;
                    log?.Invoke("added feature " + introduction.Key + " to plan " + plan.Code);
                }
            }

            return added;
        }

        #endregion
    }
}
