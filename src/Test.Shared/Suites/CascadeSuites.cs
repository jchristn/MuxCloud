namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;
    using Touchstone.Core;

    /// <summary>
    /// Cascading deletes, one case per parent (machine, user, tenant, account, plan). Each case builds two complete account
    /// graphs, deletes a parent in the first, and checks that its rows are gone and the second graph is untouched.
    /// </summary>
    public static class CascadeSuites
    {
        #region Private-Members

        private static readonly string[] _TenantTables = new[] { "machine_connections", "machines", "auth_sessions", "one_time_tokens", "devices", "users", "subscriptions" };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Cascade suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Cascade()
        {
            const string suite = "Cascade";
            return new TestSuiteDescriptor(suite, "Cascading deletes (" + TestDatabase.Provider + ")", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "Machine", "Deleting a machine removes its connection history and nothing else", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        await BuildAsync(f.Db, "a", token).ConfigureAwait(false);
                        await BuildAsync(f.Db, "b", token).ConfigureAwait(false);
                        await f.Db.Cascades.DeleteMachineAsync("ten_a", "mch_a", token).ConfigureAwait(false);
                        TestAssert.Equal(0L, await CountAsync(f.Db, "machines", "id", "mch_a", token).ConfigureAwait(false), "machine gone");
                        TestAssert.Equal(0L, await CountAsync(f.Db, "machine_connections", "machine_id", "mch_a", token).ConfigureAwait(false), "connections gone");
                        TestAssert.Equal(1L, await CountAsync(f.Db, "users", "id", "usr_a", token).ConfigureAwait(false), "owner kept");
                        await AssertIntactAsync(f.Db, "b", token).ConfigureAwait(false);
                    }
                }),
                Cases.Async(suite, "User", "Deleting a user removes their rows; deleting the owner through the account service removes the account too", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        await BuildAsync(f.Db, "a", token).ConfigureAwait(false);
                        await BuildAsync(f.Db, "b", token).ConfigureAwait(false);
                        await BuildAsync(f.Db, "c", token).ConfigureAwait(false);
                        await f.Db.Cascades.DeleteUserAsync("ten_a", "usr_a", null, token).ConfigureAwait(false);
                        foreach (string table in new[] { "machine_connections", "machines", "auth_sessions", "one_time_tokens", "devices", "users" })
                        {
                            TestAssert.Equal(0L, await CountAsync(f.Db, table, "tenant_id", "ten_a", token).ConfigureAwait(false), table + " of the user gone");
                        }

                        TestAssert.Equal(1L, await CountAsync(f.Db, "accounts", "id", "acct_a", token).ConfigureAwait(false), "account kept without an owned account id");
                        User owner = (await f.Db.Users.ReadAsync("usr_c", token).ConfigureAwait(false))!;
                        await f.Accounts.DeleteUserAsync(owner, f.Machines, token).ConfigureAwait(false);
                        await AssertGoneAsync(f.Db, "c", token).ConfigureAwait(false);
                        await AssertIntactAsync(f.Db, "b", token).ConfigureAwait(false);
                    }
                }),
                Cases.Async(suite, "Tenant", "Deleting a tenant removes everything scoped to it and keeps the account", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        await BuildAsync(f.Db, "a", token).ConfigureAwait(false);
                        await BuildAsync(f.Db, "b", token).ConfigureAwait(false);
                        await f.Db.Cascades.DeleteTenantAsync("ten_a", token).ConfigureAwait(false);
                        foreach (string table in _TenantTables) TestAssert.Equal(0L, await CountAsync(f.Db, table, "tenant_id", "ten_a", token).ConfigureAwait(false), table + " of the tenant gone");
                        TestAssert.Equal(0L, await CountAsync(f.Db, "tenants", "id", "ten_a", token).ConfigureAwait(false), "tenant gone");
                        TestAssert.Equal(1L, await CountAsync(f.Db, "accounts", "id", "acct_a", token).ConfigureAwait(false), "account kept");
                        TestAssert.Equal(1L, await CountAsync(f.Db, "entitlement_overrides", "account_id", "acct_a", token).ConfigureAwait(false), "account overrides kept");
                        await AssertIntactAsync(f.Db, "b", token).ConfigureAwait(false);
                    }
                }),
                Cases.Async(suite, "Account", "Deleting an account removes its tenants, users, subscriptions, and overrides, but keeps a protected tenant", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        await BuildAsync(f.Db, "a", token).ConfigureAwait(false);
                        await BuildAsync(f.Db, "b", token).ConfigureAwait(false);
                        await f.Db.Tenants.CreateAsync(new Tenant { Id = "ten_a_kept", AccountId = "acct_a", Name = "kept", IsProtected = true }, token).ConfigureAwait(false);
                        await f.Db.Cascades.DeleteAccountAsync("acct_a", token).ConfigureAwait(false);
                        await AssertGoneAsync(f.Db, "a", token).ConfigureAwait(false);
                        TestAssert.Equal(1L, await CountAsync(f.Db, "tenants", "id", "ten_a_kept", token).ConfigureAwait(false), "protected tenant kept");
                        await AssertIntactAsync(f.Db, "b", token).ConfigureAwait(false);
                    }
                }),
                Cases.Async(suite, "Plan", "A plan in use is refused; an unused plan goes with its features; a missing plan reports false", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        await BuildAsync(f.Db, "a", token).ConfigureAwait(false);
                        bool refused = false;
                        try
                        {
                            await f.Db.Cascades.DeletePlanAsync("pln_a", token).ConfigureAwait(false);
                        }
                        catch (InvalidOperationException)
                        {
                            refused = true;
                        }

                        TestAssert.True(refused, "a plan with a subscription is refused");
                        TestAssert.Equal(1L, await CountAsync(f.Db, "plan_features", "plan_id", "pln_a", token).ConfigureAwait(false), "features kept after a refusal");
                        await f.Db.Executor.ExecuteAsync("DELETE FROM subscriptions WHERE plan_id = @p", new SqlParameters().Add("p", "pln_a"), token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Cascades.DeletePlanAsync("pln_a", token).ConfigureAwait(false), "unused plan deleted");
                        TestAssert.Equal(0L, await CountAsync(f.Db, "plan_features", "plan_id", "pln_a", token).ConfigureAwait(false), "features gone");
                        TestAssert.Equal(0L, await CountAsync(f.Db, "plans", "id", "pln_a", token).ConfigureAwait(false), "plan gone");
                        TestAssert.True(!await f.Db.Cascades.DeletePlanAsync("pln_a", token).ConfigureAwait(false), "missing plan");
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static async Task BuildAsync(DatabaseDriverBase db, string n, CancellationToken token)
        {
            string account = "acct_" + n;
            string tenant = "ten_" + n;
            string user = "usr_" + n;
            string machine = "mch_" + n;
            Plan plan = new Plan { Id = "pln_" + n, Code = "plan-" + n, Name = "Plan " + n };
            plan.Features.Add(new PlanFeature { FeatureKey = "web.access" });
            await db.Plans.CreateAsync(plan, token).ConfigureAwait(false);
            await db.Accounts.CreateAsync(new Account { Id = account, Name = n, OwnerUserId = user }, token).ConfigureAwait(false);
            await db.Tenants.CreateAsync(new Tenant { Id = tenant, AccountId = account, Name = n }, token).ConfigureAwait(false);
            await db.Users.CreateAsync(new User { Id = user, TenantId = tenant, AccountId = account, Email = n + "@example.com", EmailNormalized = n + "@example.com", PasswordHash = "h", PasswordSalt = "s", PasswordAlgorithm = "a", PasswordIterations = 1 }, token).ConfigureAwait(false);
            await db.Machines.CreateAsync(new Machine { Id = machine, TenantId = tenant, UserId = user, Name = n, Fingerprint = "fp-" + n }, token).ConfigureAwait(false);
            await db.MachineConnections.CreateAsync(new MachineConnection { TenantId = tenant, MachineId = machine, NodeId = "node" }, token).ConfigureAwait(false);
            await db.Sessions.CreateAsync(new AuthSession { TenantId = tenant, UserId = user, AccountId = account, RefreshTokenHash = "rt-" + n, RefreshExpiresUtc = DateTime.UtcNow.AddDays(1) }, token).ConfigureAwait(false);
            await db.OneTimeTokens.CreateAsync(new OneTimeToken { TenantId = tenant, UserId = user, TokenHash = "ott-" + n, ExpiresUtc = DateTime.UtcNow.AddDays(1) }, token).ConfigureAwait(false);
            await db.Devices.CreateAsync(new Device { TenantId = tenant, UserId = user, ExpoPushToken = "ExponentPushToken[" + n + "]" }, token).ConfigureAwait(false);
            await db.Subscriptions.CreateAsync(new Subscription { AccountId = account, TenantId = tenant, PlanId = plan.Id }, token).ConfigureAwait(false);
            await db.EntitlementOverrides.CreateAsync(new EntitlementOverride { AccountId = account, FeatureKey = "web.access", Reason = "test" }, token).ConfigureAwait(false);
        }

        private static async Task AssertIntactAsync(DatabaseDriverBase db, string n, CancellationToken token)
        {
            foreach (string table in _TenantTables) TestAssert.Equal(1L, await CountAsync(db, table, "tenant_id", "ten_" + n, token).ConfigureAwait(false), table + " of graph " + n + " intact");
            TestAssert.Equal(1L, await CountAsync(db, "tenants", "id", "ten_" + n, token).ConfigureAwait(false), "tenant " + n + " intact");
            TestAssert.Equal(1L, await CountAsync(db, "accounts", "id", "acct_" + n, token).ConfigureAwait(false), "account " + n + " intact");
            TestAssert.Equal(1L, await CountAsync(db, "entitlement_overrides", "account_id", "acct_" + n, token).ConfigureAwait(false), "overrides " + n + " intact");
            TestAssert.Equal(1L, await CountAsync(db, "plan_features", "plan_id", "pln_" + n, token).ConfigureAwait(false), "plan " + n + " intact");
        }

        private static async Task AssertGoneAsync(DatabaseDriverBase db, string n, CancellationToken token)
        {
            foreach (string table in _TenantTables) TestAssert.Equal(0L, await CountAsync(db, table, "tenant_id", "ten_" + n, token).ConfigureAwait(false), table + " of graph " + n + " gone");
            TestAssert.Equal(0L, await CountAsync(db, "tenants", "id", "ten_" + n, token).ConfigureAwait(false), "tenant " + n + " gone");
            TestAssert.Equal(0L, await CountAsync(db, "accounts", "id", "acct_" + n, token).ConfigureAwait(false), "account " + n + " gone");
            TestAssert.Equal(0L, await CountAsync(db, "entitlement_overrides", "account_id", "acct_" + n, token).ConfigureAwait(false), "overrides " + n + " gone");
            TestAssert.Equal(0L, await CountAsync(db, "subscriptions", "account_id", "acct_" + n, token).ConfigureAwait(false), "subscriptions " + n + " gone");
        }

        private static Task<long> CountAsync(DatabaseDriverBase db, string table, string column, string value, CancellationToken token)
        {
            return db.Executor.ScalarAsync("SELECT COUNT(*) FROM " + table + " WHERE " + column + " = @v", new SqlParameters().Add("v", value), token);
        }

        #endregion
    }
}
