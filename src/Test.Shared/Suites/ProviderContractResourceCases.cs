namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using MuxCloud.Core;
    using MuxCloud.Core.Database.Interfaces;
    using MuxCloud.Core.Models;
    using Touchstone.Core;

    /// <summary>
    /// The provider contract cases for tenant resources, billing, logs, and cascades; part of
    /// <see cref="ProviderContractSuites.ProviderContract"/>.
    /// </summary>
    public static class ProviderContractResourceCases
    {
        #region Public-Methods

        /// <summary>
        /// The cases.
        /// </summary>
        /// <param name="suite">Suite identifier.</param>
        /// <param name="tenantA">The first tenant id the cases use.</param>
        /// <param name="tenantB">The second tenant id, for the cross-tenant negatives.</param>
        /// <returns>Cases.</returns>
        public static List<TestCaseDescriptor> All(string suite, string tenantA, string tenantB)
        {
            return new List<TestCaseDescriptor>
            {
                Cases.Async(suite, nameof(IMachineMethods), "Machines: every tenant-scoped read, list, count, summary, and delete stays in its tenant", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        long before = await f.Db.Machines.CountAsync(token).ConfigureAwait(false);
                        Machine a = await f.Db.Machines.CreateAsync(new Machine { TenantId = tenantA, UserId = "usr_a", Name = "alpha", Fingerprint = "fp-contract-a-0001" }, token).ConfigureAwait(false);
                        Machine b = await f.Db.Machines.CreateAsync(new Machine { TenantId = tenantB, UserId = "usr_a", Name = "beta", Fingerprint = "fp-contract-b-0001" }, token).ConfigureAwait(false);
                        TestAssert.Equal(a.Id, (await f.Db.Machines.ReadAsync(a.Id, token).ConfigureAwait(false))!.Id, "read by id");
                        TestAssert.True(await f.Db.Machines.ReadAsync(tenantB, a.Id, token).ConfigureAwait(false) == null, "cross-tenant read is null");
                        TestAssert.True(await f.Db.Machines.ReadByFingerprintAsync(tenantB, "usr_a", "fp-contract-a-0001", token).ConfigureAwait(false) == null, "cross-tenant fingerprint is null");
                        TestAssert.Equal(a.Id, (await f.Db.Machines.ReadByFingerprintAsync(tenantA, "usr_a", "fp-contract-a-0001", token).ConfigureAwait(false))!.Id, "fingerprint in its tenant");
                        a.Name = "alpha two";
                        await f.Db.Machines.UpdateAsync(a, token).ConfigureAwait(false);
                        DateTime now = DateTime.UtcNow;
                        await f.Db.Machines.UpdateConnectedAsync(a.Id, "3.0.0", 3, "alpha.local", "TestOS", now, token).ConfigureAwait(false);
                        await f.Db.Machines.UpdateStatusAsync(a.Id, 1, 2, true, "3.0.0", now, token).ConfigureAwait(false);
                        await f.Db.Machines.TouchAsync(a.Id, now, token).ConfigureAwait(false);
                        Machine? connected = await f.Db.Machines.ReadAsync(tenantA, a.Id, token).ConfigureAwait(false);
                        TestAssert.True(connected!.Name == "alpha two" && connected.ProtocolVersion == 3 && connected.Hostname == "alpha.local" && connected.ActiveRuns == 1 && connected.AwaitingApproval == 2, "updates, connection, and status");
                        await f.Db.Machines.UpdateDisconnectedAsync(a.Id, now, token).ConfigureAwait(false);
                        PagedResult<Machine> inA = await f.Db.Machines.EnumerateAsync(new MachineFilter { TenantId = tenantA }, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.True(inA.TotalCount == 1 && inA.Items[0].Id == a.Id, "enumerate holds one tenant");
                        TestAssert.Equal(1L, (await f.Db.Machines.SummaryAsync(new MachineFilter { TenantId = tenantB }, token).ConfigureAwait(false)).Total, "summary counts one tenant");
                        TestAssert.Equal(b.Id, (await f.Db.Machines.ListForUserAsync(tenantB, "usr_a", token).ConfigureAwait(false)).Single().Id, "list for user in one tenant");
                        TestAssert.Equal(2, (await f.Db.Machines.ListForUserAsync(null, "usr_a", token).ConfigureAwait(false)).Count, "list for user everywhere");
                        TestAssert.Equal(1L, await f.Db.Machines.CountActiveAsync(tenantA, "usr_a", token).ConfigureAwait(false), "count active in one tenant");
                        TestAssert.Equal(before + 2, await f.Db.Machines.CountAsync(token).ConfigureAwait(false), "count");
                        await f.Db.Machines.DeleteAsync(tenantB, a.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Machines.ReadAsync(a.Id, token).ConfigureAwait(false) != null, "cross-tenant delete leaves the machine");
                        await f.Db.Machines.DeleteAsync(tenantA, a.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Machines.ReadAsync(a.Id, token).ConfigureAwait(false) == null, "deleted in its tenant");
                    }
                }),
                Cases.Async(suite, nameof(IMachineConnectionMethods), "Machine connections: history pages and deletes stay in their tenant; a node's open rows close", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        MachineConnection open = await f.Db.MachineConnections.CreateAsync(new MachineConnection { TenantId = tenantA, MachineId = "mch_a", NodeId = "node_1", RemoteIp = "127.0.0.1", ProtocolVersion = 3, MuxVersion = "3.0.0" }, token).ConfigureAwait(false);
                        MachineConnection closed = await f.Db.MachineConnections.CreateAsync(new MachineConnection { TenantId = tenantA, MachineId = "mch_a", NodeId = "node_2" }, token).ConfigureAwait(false);
                        closed.DisconnectedUtc = DateTime.UtcNow;
                        closed.CloseCode = 1000;
                        closed.BytesIn = 42;
                        await f.Db.MachineConnections.UpdateAsync(closed, token).ConfigureAwait(false);
                        PagedResult<MachineConnection> history = await f.Db.MachineConnections.EnumerateAsync(tenantA, "mch_a", new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.True(history.TotalCount == 2 && history.Items.Any(c => c.Id == closed.Id && c.CloseCode == 1000 && c.BytesIn == 42), "history with updates");
                        TestAssert.Equal(0L, (await f.Db.MachineConnections.EnumerateAsync(tenantB, "mch_a", new ListQuery(), token).ConfigureAwait(false)).TotalCount, "cross-tenant history is empty");
                        TestAssert.Equal(1, await f.Db.MachineConnections.CloseOpenAsync("node_1", DateTime.UtcNow, token).ConfigureAwait(false), "the node's open row closes");
                        await f.Db.MachineConnections.DeleteForMachineAsync(tenantB, "mch_a", token).ConfigureAwait(false);
                        TestAssert.Equal(2L, (await f.Db.MachineConnections.EnumerateAsync(tenantA, "mch_a", new ListQuery(), token).ConfigureAwait(false)).TotalCount, "cross-tenant delete leaves the history");
                        await f.Db.MachineConnections.DeleteForMachineAsync(tenantA, "mch_a", token).ConfigureAwait(false);
                        TestAssert.Equal(0L, (await f.Db.MachineConnections.EnumerateAsync(tenantA, "mch_a", new ListQuery(), token).ConfigureAwait(false)).TotalCount, "deleted");
                        TestAssert.True(open.Id != closed.Id, "distinct ids");
                    }
                }),
                Cases.Async(suite, nameof(IDeviceMethods), "Devices: tenant-scoped reads, lists, pages, and deletes never reach another tenant's device", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        Device a = await f.Db.Devices.CreateAsync(new Device { TenantId = tenantA, UserId = "usr_a", ExpoPushToken = "ExponentPushToken[contract]", Platform = "ios", Name = "phone" }, token).ConfigureAwait(false);
                        Device b = await f.Db.Devices.CreateAsync(new Device { TenantId = tenantB, UserId = "usr_a", ExpoPushToken = "ExponentPushToken[contract]", Platform = "ios" }, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Devices.ReadAsync(tenantB, a.Id, token).ConfigureAwait(false) == null, "cross-tenant read is null");
                        TestAssert.Equal(b.Id, (await f.Db.Devices.ReadByTokenAsync(tenantB, "usr_a", "ExponentPushToken[contract]", token).ConfigureAwait(false))!.Id, "token lookup in one tenant");
                        a.Name = "renamed";
                        await f.Db.Devices.UpdateAsync(a, token).ConfigureAwait(false);
                        TestAssert.Equal("renamed", (await f.Db.Devices.ReadAsync(tenantA, a.Id, token).ConfigureAwait(false))!.Name, "updated");
                        TestAssert.Equal(a.Id, (await f.Db.Devices.ListForUserAsync(tenantA, "usr_a", token).ConfigureAwait(false)).Single().Id, "list in one tenant");
                        TestAssert.Equal(1L, (await f.Db.Devices.EnumerateAsync(tenantB, "usr_a", new ListQuery(), token).ConfigureAwait(false)).TotalCount, "page in one tenant");
                        TestAssert.True(!await f.Db.Devices.DeleteAsync(tenantB, a.Id, token).ConfigureAwait(false), "cross-tenant delete reports false");
                        await f.Db.Devices.DeleteForUserAsync(tenantB, "usr_a", token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Devices.ReadAsync(tenantA, a.Id, token).ConfigureAwait(false) != null, "the other tenant's device is kept");
                        TestAssert.Equal(1, await f.Db.Devices.DeleteByTokenAsync("ExponentPushToken[contract]", token).ConfigureAwait(false), "an unregistered token goes everywhere");
                    }
                }),
                Cases.Async(suite, nameof(IAuditMethods), "Audit: tenant-scoped reads, filters, and deletes never reach another tenant's records", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        AuditRecord a = await f.Db.Audit.CreateAsync(new AuditRecord { TenantId = tenantA, UserId = "usr_a", EventType = "contract.event", Message = "a" }, token).ConfigureAwait(false);
                        AuditRecord b = await f.Db.Audit.CreateAsync(new AuditRecord { TenantId = tenantB, UserId = "usr_a", EventType = "contract.event", Message = "b" }, token).ConfigureAwait(false);
                        await f.Db.Audit.CreateAsync(new AuditRecord { TenantId = tenantA, EventType = "contract.old", CreatedUtc = DateTime.UtcNow.AddDays(-10) }, token).ConfigureAwait(false);
                        TestAssert.Equal(a.Id, (await f.Db.Audit.ReadAsync(a.Id, token).ConfigureAwait(false))!.Id, "read by id");
                        TestAssert.True(await f.Db.Audit.ReadAsync(tenantB, a.Id, token).ConfigureAwait(false) == null, "cross-tenant read is null");
                        TestAssert.Equal(1L, (await f.Db.Audit.EnumerateAsync(new AuditFilter { TenantId = tenantB, EventType = "contract.event" }, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "filter holds one tenant");
                        TestAssert.True(!await f.Db.Audit.DeleteAsync(tenantB, a.Id, token).ConfigureAwait(false), "cross-tenant delete reports false");
                        TestAssert.Equal(1, await f.Db.Audit.DeleteByFilterAsync(new AuditFilter { TenantId = tenantB, EventType = "contract.event" }, token).ConfigureAwait(false), "filtered delete in one tenant");
                        TestAssert.True(await f.Db.Audit.ReadAsync(a.Id, token).ConfigureAwait(false) != null && await f.Db.Audit.ReadAsync(b.Id, token).ConfigureAwait(false) == null, "only the named tenant's record went");
                        TestAssert.Equal(1, await f.Db.Audit.DeleteOlderThanAsync(DateTime.UtcNow.AddDays(-5), token).ConfigureAwait(false), "retention");
                        TestAssert.True(await f.Db.Audit.DeleteAsync(tenantA, a.Id, token).ConfigureAwait(false), "deleted in its tenant");
                    }
                }),
                Cases.Async(suite, nameof(IRequestHistoryMethods), "Request history: tenant-scoped reads, filters, summaries, and deletes never reach another tenant's requests", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        DateTime now = DateTime.UtcNow;
                        RequestHistoryEntry a = await f.Db.RequestHistory.CreateAsync(new RequestHistoryEntry { TenantId = tenantA, Method = "GET", Path = "/v3.0/api/machines", StatusCode = 200, DurationMs = 1, CreatedUtc = now.AddMinutes(-1) }, token).ConfigureAwait(false);
                        RequestHistoryEntry b = await f.Db.RequestHistory.CreateAsync(new RequestHistoryEntry { TenantId = tenantB, Method = "GET", Path = "/v3.0/api/machines", StatusCode = 500, DurationMs = 1, CreatedUtc = now.AddMinutes(-1) }, token).ConfigureAwait(false);
                        RequestHistoryEntry old = await f.Db.RequestHistory.CreateAsync(new RequestHistoryEntry { TenantId = tenantA, Method = "GET", Path = "/old", StatusCode = 200, CreatedUtc = now.AddDays(-10) }, token).ConfigureAwait(false);
                        TestAssert.Equal(a.Id, (await f.Db.RequestHistory.ReadAsync(a.Id, token).ConfigureAwait(false))!.Id, "read by id");
                        TestAssert.True(await f.Db.RequestHistory.ReadAsync(tenantB, a.Id, token).ConfigureAwait(false) == null, "cross-tenant read is null");
                        TestAssert.Equal(1L, (await f.Db.RequestHistory.EnumerateAsync(new RequestHistoryFilter { TenantId = tenantB }, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "filter holds one tenant");
                        List<RequestHistoryBucket> buckets = await f.Db.RequestHistory.SummarizeAsync(new RequestHistoryFilter { TenantId = tenantA }, now.AddHours(-1), now.AddMinutes(1), 3600, token).ConfigureAwait(false);
                        TestAssert.True(buckets.Sum(x => x.SuccessCount) == 1 && buckets.Sum(x => x.FailureCount) == 0, "summary counts one tenant");
                        TestAssert.True(!await f.Db.RequestHistory.DeleteAsync(tenantB, a.Id, token).ConfigureAwait(false), "cross-tenant delete reports false");
                        TestAssert.Equal(1, await f.Db.RequestHistory.DeleteByFilterAsync(new RequestHistoryFilter { TenantId = tenantB }, token).ConfigureAwait(false), "filtered delete in one tenant");
                        TestAssert.True(await f.Db.RequestHistory.ReadAsync(a.Id, token).ConfigureAwait(false) != null && await f.Db.RequestHistory.ReadAsync(b.Id, token).ConfigureAwait(false) == null, "only the named tenant's request went");
                        TestAssert.Equal(1, await f.Db.RequestHistory.DeleteOlderThanAsync(now.AddDays(-5), token).ConfigureAwait(false), "retention");
                        TestAssert.True(await f.Db.RequestHistory.ReadAsync(old.Id, token).ConfigureAwait(false) == null, "old request pruned");
                        TestAssert.True(await f.Db.RequestHistory.DeleteAsync(a.Id, token).ConfigureAwait(false), "unscoped delete (administrators)");
                    }
                }),
                Cases.Async(suite, nameof(IPlanMethods), "Plans: global records; create, read by id and code, update, and both list forms", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        Plan plan = new Plan { Code = "contract", Name = "Contract", PriceCents = 500, Active = false };
                        plan.Features.Add(new PlanFeature { FeatureKey = Constants.FeatureMachinesMax, LimitValue = 3 });
                        await f.Db.Plans.CreateAsync(plan, token).ConfigureAwait(false);
                        TestAssert.Equal(plan.Id, (await f.Db.Plans.ReadAsync(plan.Id, token).ConfigureAwait(false))!.Id, "read");
                        Plan? byCode = await f.Db.Plans.ReadByCodeAsync("contract", token).ConfigureAwait(false);
                        TestAssert.True(byCode != null && byCode.Features.Single().LimitValue == 3, "read by code with features");
                        byCode!.Name = "Renamed";
                        await f.Db.Plans.UpdateAsync(byCode, token).ConfigureAwait(false);
                        TestAssert.Equal("Renamed", (await f.Db.Plans.ReadAsync(plan.Id, token).ConfigureAwait(false))!.Name, "updated");
                        TestAssert.True(!(await f.Db.Plans.EnumerateAsync(false, token).ConfigureAwait(false)).Any(p => p.Id == plan.Id), "inactive plans are hidden");
                        TestAssert.True((await f.Db.Plans.EnumerateAsync(true, token).ConfigureAwait(false)).Any(p => p.Id == plan.Id), "unless asked for");
                        TestAssert.True((await f.Db.Plans.EnumerateAsync(true, new ListQuery(), token).ConfigureAwait(false)).Items.Any(p => p.Id == plan.Id), "paged form");
                    }
                }),
                Cases.Async(suite, nameof(ISubscriptionMethods), "Subscriptions: per account; another account's list and delete never reach them", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        Subscription a = await f.Db.Subscriptions.CreateAsync(new Subscription { AccountId = "acct_a", TenantId = tenantA, PlanId = "pln_x" }, token).ConfigureAwait(false);
                        await f.Db.Subscriptions.CreateAsync(new Subscription { AccountId = "acct_b", TenantId = tenantB, PlanId = "pln_x" }, token).ConfigureAwait(false);
                        a.CancelAtPeriodEnd = true;
                        await f.Db.Subscriptions.UpdateAsync(a, token).ConfigureAwait(false);
                        Subscription mine = (await f.Db.Subscriptions.EnumerateForAccountAsync("acct_a", token).ConfigureAwait(false)).Single();
                        TestAssert.True(mine.Id == a.Id && mine.CancelAtPeriodEnd && mine.TenantId == tenantA, "one account's subscription, updated");
                        await f.Db.Subscriptions.DeleteForAccountAsync("acct_b", token).ConfigureAwait(false);
                        TestAssert.Equal(1, (await f.Db.Subscriptions.EnumerateForAccountAsync("acct_a", token).ConfigureAwait(false)).Count, "another account's delete leaves it");
                        TestAssert.Equal(0, (await f.Db.Subscriptions.EnumerateForAccountAsync("acct_b", token).ConfigureAwait(false)).Count, "deleted");
                    }
                }),
                Cases.Async(suite, nameof(IEntitlementOverrideMethods), "Entitlement overrides: per account; another account cannot list or delete them", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        EntitlementOverride a = await f.Db.EntitlementOverrides.CreateAsync(new EntitlementOverride { AccountId = "acct_a", FeatureKey = Constants.FeatureMachinesMax, LimitValue = 9, Reason = "contract" }, token).ConfigureAwait(false);
                        await f.Db.EntitlementOverrides.CreateAsync(new EntitlementOverride { AccountId = "acct_b", FeatureKey = Constants.FeatureMachinesMax, LimitValue = 1 }, token).ConfigureAwait(false);
                        TestAssert.Equal(9L, (await f.Db.EntitlementOverrides.EnumerateForAccountAsync("acct_a", token).ConfigureAwait(false)).Single().LimitValue ?? 0, "list for account");
                        TestAssert.Equal(1L, (await f.Db.EntitlementOverrides.EnumerateAsync("acct_b", new ListQuery(), token).ConfigureAwait(false)).TotalCount, "page for account");
                        TestAssert.True(!await f.Db.EntitlementOverrides.DeleteAsync("acct_b", a.Id, token).ConfigureAwait(false), "another account's delete reports false");
                        TestAssert.True(await f.Db.EntitlementOverrides.DeleteAsync("acct_a", a.Id, token).ConfigureAwait(false), "deleted");
                        await f.Db.EntitlementOverrides.DeleteForAccountAsync("acct_b", token).ConfigureAwait(false);
                        TestAssert.Equal(0L, (await f.Db.EntitlementOverrides.EnumerateAsync("acct_b", new ListQuery(), token).ConfigureAwait(false)).TotalCount, "deleted for account");
                    }
                }),
                Cases.Async(suite, nameof(ICascadeMethods), "Cascades: a machine delete naming another tenant changes nothing; a tenant delete leaves other tenants; a plan in use stays", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        Tenant ta = await f.Db.Tenants.CreateAsync(new Tenant { AccountId = "acct_a", Name = "A" }, token).ConfigureAwait(false);
                        Tenant tb = await f.Db.Tenants.CreateAsync(new Tenant { AccountId = "acct_b", Name = "B" }, token).ConfigureAwait(false);
                        Machine ma = await f.Db.Machines.CreateAsync(new Machine { TenantId = ta.Id, UserId = "usr_a", Name = "a", Fingerprint = "fp-cascade-a-0001" }, token).ConfigureAwait(false);
                        Machine mb = await f.Db.Machines.CreateAsync(new Machine { TenantId = tb.Id, UserId = "usr_b", Name = "b", Fingerprint = "fp-cascade-b-0001" }, token).ConfigureAwait(false);
                        await f.Db.MachineConnections.CreateAsync(new MachineConnection { TenantId = ta.Id, MachineId = ma.Id }, token).ConfigureAwait(false);
                        await f.Db.Cascades.DeleteMachineAsync(tb.Id, ma.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Machines.ReadAsync(ma.Id, token).ConfigureAwait(false) != null, "a machine delete naming another tenant leaves the machine");
                        TestAssert.Equal(1L, (await f.Db.MachineConnections.EnumerateAsync(ta.Id, ma.Id, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "and its history");
                        await f.Db.Cascades.DeleteMachineAsync(ta.Id, ma.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Machines.ReadAsync(ma.Id, token).ConfigureAwait(false) == null, "deleted in its tenant");
                        await f.Db.Cascades.DeleteTenantAsync(ta.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Tenants.ReadAsync(ta.Id, token).ConfigureAwait(false) == null && await f.Db.Tenants.ReadAsync(tb.Id, token).ConfigureAwait(false) != null, "a tenant delete leaves other tenants");
                        TestAssert.True(await f.Db.Machines.ReadAsync(mb.Id, token).ConfigureAwait(false) != null, "and their machines");
                        Account account = await f.Db.Accounts.CreateAsync(new Account { Name = "cascade" }, token).ConfigureAwait(false);
                        await f.Db.Cascades.DeleteAccountAsync(account.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Accounts.ReadAsync(account.Id, token).ConfigureAwait(false) == null && await f.Db.Tenants.ReadAsync(tb.Id, token).ConfigureAwait(false) != null, "an account delete leaves other accounts' tenants");
                        Plan plan = await f.Db.Plans.CreateAsync(new Plan { Code = "cascade", Name = "Cascade" }, token).ConfigureAwait(false);
                        await f.Db.Subscriptions.CreateAsync(new Subscription { AccountId = "acct_b", TenantId = tb.Id, PlanId = plan.Id }, token).ConfigureAwait(false);
                        await TestAssert.ThrowsAsync<InvalidOperationException>(() => f.Db.Cascades.DeletePlanAsync(plan.Id, token), "a plan in use is refused");
                        TestAssert.True(await f.Db.Plans.ReadAsync(plan.Id, token).ConfigureAwait(false) != null, "a plan in use stays");
                        TestAssert.True(!await f.Db.Cascades.DeletePlanAsync("pln_missing", token).ConfigureAwait(false), "a missing plan reports false");
                        User user = await f.Db.Users.CreateAsync(ProviderContractSuites.NewUser(tb.Id, "cascade@example.com"), token).ConfigureAwait(false);
                        await f.Db.Cascades.DeleteUserAsync(tb.Id, user.Id, null, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Users.ReadAsync(user.Id, token).ConfigureAwait(false) == null && await f.Db.Machines.ReadAsync(mb.Id, token).ConfigureAwait(false) != null, "a user delete (global by design) takes only that user's rows");
                    }
                })
            };
        }

        #endregion
    }
}
