namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Database.Interfaces;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Models;
    using Touchstone.Core;

    /// <summary>
    /// Provider contracts (ENDPOINT_SYNC_PLAN.md P5.2, audit BTA-10): one case per <c>I*Methods</c> data access interface,
    /// named after it, calling every method on the selected engine, with a cross-tenant (or cross-account, cross-user)
    /// negative for every scoped overload. The provider matrix in CI runs this suite on all four engines.
    /// </summary>
    public static class ProviderContractSuites
    {
        #region Private-Members

        private const string _Suite = "ProviderContract";
        private const string _TenantA = "ten_contract_a";
        private const string _TenantB = "ten_contract_b";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Provider contract suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor ProviderContract()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>
            {
                Cases.Sync(_Suite, "EveryInterfaceHasCase", "Every I*Methods interface in MuxCloud.Core.Database.Interfaces has a contract case named after it", () =>
                {
                    HashSet<string> caseIds = new HashSet<string>(ProviderContract().Cases.Select(c => c.CaseId), StringComparer.Ordinal);
                    List<string> interfaces = typeof(IUserMethods).Assembly.GetTypes().Where(t => t.IsInterface && t.Namespace == typeof(IUserMethods).Namespace && t.Name.StartsWith('I') && t.Name.EndsWith("Methods", StringComparison.Ordinal)).Select(t => t.Name).ToList();
                    TestAssert.True(interfaces.Count >= 19, "interfaces found (" + interfaces.Count + ")");
                    foreach (string name in interfaces) TestAssert.True(caseIds.Contains(name), name + " has a contract case");
                }),
                Cases.Async(_Suite, nameof(IAccountMethods), "Accounts: create, read, update, and delete round trip every column", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        Account account = await f.Db.Accounts.CreateAsync(new Account { Name = "Contract", OwnerUserId = "usr_contract" }, token).ConfigureAwait(false);
                        Account? back = await f.Db.Accounts.ReadAsync(account.Id, token).ConfigureAwait(false);
                        TestAssert.True(back != null && back.Name == "Contract" && back.OwnerUserId == "usr_contract" && back.Active && !back.IsProtected, "round trip");
                        back!.Name = "Renamed";
                        back.Active = false;
                        await f.Db.Accounts.UpdateAsync(back, token).ConfigureAwait(false);
                        Account? updated = await f.Db.Accounts.ReadAsync(account.Id, token).ConfigureAwait(false);
                        TestAssert.True(updated!.Name == "Renamed" && !updated.Active, "updated");
                        await f.Db.Accounts.DeleteAsync(account.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Accounts.ReadAsync(account.Id, token).ConfigureAwait(false) == null, "deleted");
                    }
                }),
                Cases.Async(_Suite, nameof(ITenantMethods), "Tenants: create, read, the protected system tenant, update, and delete", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        Tenant tenant = await f.Db.Tenants.CreateAsync(new Tenant { AccountId = "acct_contract", Name = "Team", IsPersonal = false }, token).ConfigureAwait(false);
                        Tenant? back = await f.Db.Tenants.ReadAsync(tenant.Id, token).ConfigureAwait(false);
                        TestAssert.True(back != null && back.Name == "Team" && back.AccountId == "acct_contract" && !back.IsPersonal && !back.IsProtected, "round trip");
                        Tenant? system = await f.Db.Tenants.ReadProtectedAsync(token).ConfigureAwait(false);
                        TestAssert.True(system != null && system.IsProtected && system.Id != tenant.Id, "the seeded system tenant is the protected one");
                        back!.Name = "Renamed";
                        await f.Db.Tenants.UpdateAsync(back, token).ConfigureAwait(false);
                        TestAssert.Equal("Renamed", (await f.Db.Tenants.ReadAsync(tenant.Id, token).ConfigureAwait(false))!.Name, "updated");
                        await f.Db.Tenants.DeleteAsync(tenant.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Tenants.ReadAsync(tenant.Id, token).ConfigureAwait(false) == null, "deleted");
                        TestAssert.True(await f.Db.Tenants.ReadAsync(system!.Id, token).ConfigureAwait(false) != null, "other tenants untouched");
                    }
                }),
                Cases.Async(_Suite, nameof(IUserMethods), "Users: the tenant-scoped read and delete never reach another tenant's user", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        long before = await f.Db.Users.CountAsync(token).ConfigureAwait(false);
                        User a = await f.Db.Users.CreateAsync(NewUser(_TenantA, "contract-a@example.com"), token).ConfigureAwait(false);
                        TestAssert.Equal(a.Id, (await f.Db.Users.ReadAsync(a.Id, token).ConfigureAwait(false))!.Id, "read by id");
                        TestAssert.Equal(a.Id, (await f.Db.Users.ReadAsync(_TenantA, a.Id, token).ConfigureAwait(false))!.Id, "read in its tenant");
                        TestAssert.True(await f.Db.Users.ReadAsync(_TenantB, a.Id, token).ConfigureAwait(false) == null, "cross-tenant read is null");
                        TestAssert.Equal(a.Id, (await f.Db.Users.ReadByEmailAsync("contract-a@example.com", token).ConfigureAwait(false))!.Id, "read by email");
                        a.LastName = "Lovelace";
                        await f.Db.Users.UpdateAsync(a, token).ConfigureAwait(false);
                        TestAssert.Equal("Lovelace", (await f.Db.Users.ReadAsync(a.Id, token).ConfigureAwait(false))!.LastName, "updated");
                        TestAssert.Equal(1L, (await f.Db.Users.EnumerateAsync("contract-a", new ListQuery(), token).ConfigureAwait(false)).TotalCount, "search");
                        TestAssert.Equal(before + 1, await f.Db.Users.CountAsync(token).ConfigureAwait(false), "count");
                        await f.Db.Users.DeleteAsync(_TenantB, a.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Users.ReadAsync(a.Id, token).ConfigureAwait(false) != null, "cross-tenant delete leaves the user");
                        await f.Db.Users.DeleteAsync(_TenantA, a.Id, token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Users.ReadAsync(a.Id, token).ConfigureAwait(false) == null, "deleted in its tenant");
                    }
                }),
                Cases.Async(_Suite, nameof(ITenantMembershipMethods), "Memberships: reads, lists, pages, and owner counts stay within their tenant and user", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        Tenant ta = await f.Db.Tenants.CreateAsync(new Tenant { AccountId = "acct_a", Name = "A" }, token).ConfigureAwait(false);
                        Tenant tb = await f.Db.Tenants.CreateAsync(new Tenant { AccountId = "acct_b", Name = "B" }, token).ConfigureAwait(false);
                        User ua = await f.Db.Users.CreateAsync(NewUser(ta.Id, "member-a@example.com"), token).ConfigureAwait(false);
                        User ub = await f.Db.Users.CreateAsync(NewUser(tb.Id, "member-b@example.com"), token).ConfigureAwait(false);
                        TenantMembership ma = await f.Db.Memberships.CreateAsync(new TenantMembership { TenantId = ta.Id, UserId = ua.Id, Role = "owner" }, token).ConfigureAwait(false);
                        await f.Db.Memberships.CreateAsync(new TenantMembership { TenantId = tb.Id, UserId = ub.Id, Role = "owner" }, token).ConfigureAwait(false);
                        TestAssert.Equal(ma.Id, (await f.Db.Memberships.ReadAsync(ta.Id, ua.Id, token).ConfigureAwait(false))!.Id, "read");
                        TestAssert.True(await f.Db.Memberships.ReadAsync(tb.Id, ua.Id, token).ConfigureAwait(false) == null, "no membership in the other tenant");
                        ma.Role = "admin";
                        await f.Db.Memberships.UpdateAsync(ma, token).ConfigureAwait(false);
                        TestAssert.Equal("admin", (await f.Db.Memberships.ReadAsync(ta.Id, ua.Id, token).ConfigureAwait(false))!.Role, "updated");
                        TestAssert.Equal(ta.Id, (await f.Db.Memberships.ListForUserAsync(ua.Id, token).ConfigureAwait(false)).Single().TenantId, "list for user");
                        TestAssert.Equal(ua.Id, (await f.Db.Memberships.ListForTenantAsync(ta.Id, token).ConfigureAwait(false)).Single().UserId, "list for tenant");
                        PagedResult<TenantMember> members = await f.Db.Memberships.EnumerateMembersAsync(ta.Id, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.True(members.TotalCount == 1 && members.Items[0].Email == "member-a@example.com", "members page joins profiles, one tenant only");
                        PagedResult<UserTenant> tenants = await f.Db.Memberships.EnumerateTenantsAsync(ua.Id, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.True(tenants.TotalCount == 1 && tenants.Items[0].TenantName == "A", "tenants page joins names, one user only");
                        TestAssert.Equal("A", (await f.Db.Memberships.ListTenantsAsync(ua.Id, token).ConfigureAwait(false)).Single().TenantName, "list tenants");
                        TestAssert.Equal(0L, await f.Db.Memberships.CountOwnersAsync(ta.Id, token).ConfigureAwait(false), "no owner left in A");
                        TestAssert.Equal(1L, await f.Db.Memberships.CountOwnersAsync(tb.Id, token).ConfigureAwait(false), "B keeps its owner");
                        TestAssert.True(!await f.Db.Memberships.DeleteAsync(tb.Id, ua.Id, token).ConfigureAwait(false), "deleting a membership in the wrong tenant reports false");
                        TestAssert.True(await f.Db.Memberships.DeleteAsync(ta.Id, ua.Id, token).ConfigureAwait(false), "deleted");
                        TestAssert.True(await f.Db.Memberships.ReadAsync(tb.Id, ub.Id, token).ConfigureAwait(false) != null, "the other tenant's membership is untouched");
                    }
                }),
                Cases.Async(_Suite, nameof(IRoleMethods), "Roles: seeded built-ins, custom roles, permissions, and grants round trip", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        Role? owner = await f.Db.Roles.ReadRoleByNameAsync("owner", token).ConfigureAwait(false);
                        TestAssert.True(owner != null && owner.IsBuiltIn && owner.IsProtected, "built-in owner seeded and protected");
                        Role custom = await f.Db.Roles.CreateRoleAsync(new Role { Name = "contract", DisplayName = "Contract", Description = "d" }, token).ConfigureAwait(false);
                        TestAssert.Equal(custom.Id, (await f.Db.Roles.ReadRoleByNameAsync("contract", token).ConfigureAwait(false))!.Id, "custom role read");
                        TestAssert.True((await f.Db.Roles.EnumerateRolesAsync(new ListQuery { PageSize = 100 }, token).ConfigureAwait(false)).Items.Any(r => r.Id == custom.Id), "enumerated");
                        Permission permission = await f.Db.Roles.CreatePermissionAsync(new Permission { Name = "contract.read", Description = "d" }, token).ConfigureAwait(false);
                        TestAssert.True((await f.Db.Roles.ListPermissionsAsync(token).ConfigureAwait(false)).Any(p => p.Id == permission.Id), "permission listed");
                        RolePermission grant = await f.Db.Roles.CreateGrantAsync(new RolePermission { RoleId = custom.Id, PermissionId = permission.Id }, token).ConfigureAwait(false);
                        grant.Effect = "deny";
                        await f.Db.Roles.UpdateGrantAsync(grant, token).ConfigureAwait(false);
                        TestAssert.Equal("deny", (await f.Db.Roles.ReadGrantAsync(custom.Id, permission.Id, token).ConfigureAwait(false))!.Effect, "grant updated");
                        TestAssert.True(await f.Db.Roles.ReadGrantAsync(owner!.Id, permission.Id, token).ConfigureAwait(false) == null, "another role has no such grant");
                        TestAssert.True((await f.Db.Roles.ListGrantsAsync(token).ConfigureAwait(false)).Any(g => g.Role == "contract" && g.Permission == "contract.read"), "grants listed by name");
                    }
                }),
                Cases.Async(_Suite, nameof(IInvitationMethods), "Invitations: the tenant-scoped reads and pages never reach another tenant's invitation", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        DateTime now = DateTime.UtcNow;
                        Invitation invitation = await f.Db.Invitations.CreateAsync(new Invitation { TenantId = _TenantA, Email = "Zed@Example.com", EmailNormalized = "zed@example.com", InvitedByUserId = "usr_a", ExpiresUtc = now.AddDays(1) }, token).ConfigureAwait(false);
                        TestAssert.Equal(invitation.Id, (await f.Db.Invitations.ReadAsync(invitation.Id, token).ConfigureAwait(false))!.Id, "read by id");
                        TestAssert.Equal(invitation.Id, (await f.Db.Invitations.ReadAsync(_TenantA, invitation.Id, token).ConfigureAwait(false))!.Id, "read in its tenant");
                        TestAssert.True(await f.Db.Invitations.ReadAsync(_TenantB, invitation.Id, token).ConfigureAwait(false) == null, "cross-tenant read is null");
                        TestAssert.Equal(invitation.Id, (await f.Db.Invitations.ReadPendingAsync(_TenantA, "zed@example.com", now, token).ConfigureAwait(false))!.Id, "pending read");
                        TestAssert.True(await f.Db.Invitations.ReadPendingAsync(_TenantB, "zed@example.com", now, token).ConfigureAwait(false) == null, "no pending invitation in the other tenant");
                        TestAssert.Equal(1L, (await f.Db.Invitations.EnumerateForTenantAsync(_TenantA, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "tenant page");
                        TestAssert.Equal(0L, (await f.Db.Invitations.EnumerateForTenantAsync(_TenantB, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "the other tenant's page is empty");
                        TestAssert.Equal(1L, (await f.Db.Invitations.EnumeratePendingForEmailAsync("zed@example.com", now, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "inbox");
                        TestAssert.Equal(0L, (await f.Db.Invitations.EnumeratePendingForEmailAsync("other@example.com", now, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "another address sees nothing");
                        invitation.Status = "accepted";
                        TestAssert.True(await f.Db.Invitations.UpdateAsync(invitation, true, token).ConfigureAwait(false), "pending update applies");
                        TestAssert.True(!await f.Db.Invitations.UpdateAsync(invitation, true, token).ConfigureAwait(false), "a second pending-only update does not");
                        TestAssert.Equal(0L, (await f.Db.Invitations.EnumeratePendingForEmailAsync("zed@example.com", now, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "accepted invitations leave the inbox");
                    }
                }),
                Cases.Async(_Suite, nameof(ICredentialMethods), "Credentials: pages and revoke-all are scoped to the tenant and user they name", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        Credential a = await f.Db.Credentials.CreateAsync(new Credential { TenantId = _TenantA, UserId = "usr_a", Name = "a", AccessKey = "access_contract_a", SecretEncrypted = "x" }, token).ConfigureAwait(false);
                        Credential b = await f.Db.Credentials.CreateAsync(new Credential { TenantId = _TenantB, UserId = "usr_a", Name = "b", AccessKey = "access_contract_b", SecretEncrypted = "x" }, token).ConfigureAwait(false);
                        TestAssert.Equal(a.Id, (await f.Db.Credentials.ReadAsync(a.Id, token).ConfigureAwait(false))!.Id, "read");
                        TestAssert.Equal(b.Id, (await f.Db.Credentials.ReadByAccessKeyAsync("access_contract_b", token).ConfigureAwait(false))!.Id, "read by access key");
                        a.Name = "renamed";
                        await f.Db.Credentials.UpdateAsync(a, token).ConfigureAwait(false);
                        await f.Db.Credentials.TouchAsync(a.Id, DateTime.UtcNow, token).ConfigureAwait(false);
                        Credential? touched = await f.Db.Credentials.ReadAsync(a.Id, token).ConfigureAwait(false);
                        TestAssert.True(touched!.Name == "renamed" && touched.LastUsedUtc.HasValue, "updated and touched");
                        PagedResult<Credential> inA = await f.Db.Credentials.EnumerateAsync(_TenantA, "usr_a", false, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.True(inA.TotalCount == 1 && inA.Items[0].Id == a.Id, "the tenant page holds only that tenant's credential");
                        TestAssert.Equal(2L, (await f.Db.Credentials.EnumerateAsync(null, "usr_a", false, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "every tenant (administrators)");
                        TestAssert.Equal(1, await f.Db.Credentials.RevokeAllForUserAsync(_TenantB, "usr_a", DateTime.UtcNow, token).ConfigureAwait(false), "revoke in one tenant");
                        TestAssert.True((await f.Db.Credentials.ReadAsync(a.Id, token).ConfigureAwait(false))!.RevokedUtc == null, "the other tenant's credential is live");
                        TestAssert.Equal(0L, (await f.Db.Credentials.EnumerateAsync(_TenantB, "usr_a", false, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "revoked ones are hidden");
                        TestAssert.Equal(1L, (await f.Db.Credentials.EnumerateAsync(_TenantB, "usr_a", true, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "unless asked for");
                    }
                }),
                Cases.Async(_Suite, nameof(IMfaMethods), "MFA: factors and recovery codes belong to one user; another user's codes never match", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        MfaFactor factor = await f.Db.Mfa.ReplaceFactorAsync(new MfaFactor { UserId = "usr_a", SecretEncrypted = "s" }, token).ConfigureAwait(false);
                        TestAssert.Equal(factor.Id, (await f.Db.Mfa.ReadFactorAsync("usr_a", token).ConfigureAwait(false))!.Id, "read");
                        TestAssert.True(await f.Db.Mfa.ReadFactorAsync("usr_b", token).ConfigureAwait(false) == null, "another user has none");
                        factor.ConfirmedUtc = DateTime.UtcNow;
                        await f.Db.Mfa.UpdateFactorAsync(factor, token).ConfigureAwait(false);
                        TestAssert.True((await f.Db.Mfa.ReadFactorAsync("usr_a", token).ConfigureAwait(false))!.ConfirmedUtc.HasValue, "confirmed");
                        TestAssert.True(await f.Db.Mfa.AdvanceStepAsync(factor.Id, 10, token).ConfigureAwait(false), "a newer step advances");
                        TestAssert.True(!await f.Db.Mfa.AdvanceStepAsync(factor.Id, 10, token).ConfigureAwait(false), "the same step does not");
                        await f.Db.Mfa.ReplaceRecoveryCodesAsync("usr_a", new List<MfaRecoveryCode> { new MfaRecoveryCode { UserId = "usr_a", CodeHash = "h1" }, new MfaRecoveryCode { UserId = "usr_a", CodeHash = "h2" } }, token).ConfigureAwait(false);
                        TestAssert.Equal(2L, await f.Db.Mfa.CountUnusedRecoveryCodesAsync("usr_a", token).ConfigureAwait(false), "two codes");
                        TestAssert.True(!await f.Db.Mfa.UseRecoveryCodeAsync("usr_b", "h1", DateTime.UtcNow, token).ConfigureAwait(false), "another user cannot use the code");
                        TestAssert.True(await f.Db.Mfa.UseRecoveryCodeAsync("usr_a", "h1", DateTime.UtcNow, token).ConfigureAwait(false), "used once");
                        TestAssert.True(!await f.Db.Mfa.UseRecoveryCodeAsync("usr_a", "h1", DateTime.UtcNow, token).ConfigureAwait(false), "never twice");
                        await f.Db.Mfa.DeleteForUserAsync("usr_b", token).ConfigureAwait(false);
                        TestAssert.Equal(1L, await f.Db.Mfa.CountUnusedRecoveryCodesAsync("usr_a", token).ConfigureAwait(false), "deleting another user's leaves these");
                        await f.Db.Mfa.DeleteForUserAsync("usr_a", token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Mfa.ReadFactorAsync("usr_a", token).ConfigureAwait(false) == null && await f.Db.Mfa.CountUnusedRecoveryCodesAsync("usr_a", token).ConfigureAwait(false) == 0, "deleted");
                    }
                }),
                Cases.Async(_Suite, nameof(IAuthSessionMethods), "Sessions: revoke-all, active pages, and deletes are scoped to the tenant they name", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        DateTime later = DateTime.UtcNow.AddDays(1);
                        AuthSession a = await f.Db.Sessions.CreateAsync(new AuthSession { TenantId = _TenantA, UserId = "usr_a", RefreshTokenHash = "ra", PreviousRefreshTokenHash = "pa", RefreshExpiresUtc = later }, token).ConfigureAwait(false);
                        AuthSession b = await f.Db.Sessions.CreateAsync(new AuthSession { TenantId = _TenantB, UserId = "usr_a", RefreshTokenHash = "rb", RefreshExpiresUtc = later }, token).ConfigureAwait(false);
                        TestAssert.Equal(a.Id, (await f.Db.Sessions.ReadAsync(a.Id, token).ConfigureAwait(false))!.Id, "read");
                        TestAssert.Equal(a.Id, (await f.Db.Sessions.ReadByRefreshHashAsync("ra", token).ConfigureAwait(false))!.Id, "current hash");
                        TestAssert.Equal(a.Id, (await f.Db.Sessions.ReadByPreviousRefreshHashAsync("pa", token).ConfigureAwait(false))!.Id, "previous hash");
                        a.DeviceName = "laptop";
                        await f.Db.Sessions.UpdateAsync(a, token).ConfigureAwait(false);
                        await f.Db.Sessions.TouchAsync(a.Id, DateTime.UtcNow, token).ConfigureAwait(false);
                        TestAssert.Equal("laptop", (await f.Db.Sessions.ReadAsync(a.Id, token).ConfigureAwait(false))!.DeviceName, "updated");
                        TestAssert.Equal(a.Id, (await f.Db.Sessions.EnumerateActiveAsync(_TenantA, "usr_a", DateTime.UtcNow, new ListQuery(), token).ConfigureAwait(false)).Items.Single().Id, "active page holds one tenant");
                        TestAssert.Equal(2L, (await f.Db.Sessions.EnumerateActiveAsync(null, "usr_a", DateTime.UtcNow, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "every tenant");
                        TestAssert.Equal(1, await f.Db.Sessions.RevokeAllForUserAsync(_TenantB, "usr_a", null, "test", DateTime.UtcNow, token).ConfigureAwait(false), "revoke in one tenant");
                        TestAssert.True((await f.Db.Sessions.ReadAsync(a.Id, token).ConfigureAwait(false))!.RevokedUtc == null, "the other tenant's session is live");
                        await f.Db.Sessions.DeleteForUserAsync(_TenantB, "usr_a", token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.Sessions.ReadAsync(b.Id, token).ConfigureAwait(false) == null && await f.Db.Sessions.ReadAsync(a.Id, token).ConfigureAwait(false) != null, "delete in one tenant only");
                    }
                }),
                Cases.Async(_Suite, nameof(IOneTimeTokenMethods), "One-time tokens: single use, expiry, and per-tenant deletes", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        DateTime now = DateTime.UtcNow;
                        OneTimeToken a = await f.Db.OneTimeTokens.CreateAsync(new OneTimeToken { TenantId = _TenantA, UserId = "usr_a", Purpose = OneTimeTokenPurposeEnum.PasswordReset, TokenHash = "hash_a", ExpiresUtc = now.AddHours(1) }, token).ConfigureAwait(false);
                        await f.Db.OneTimeTokens.CreateAsync(new OneTimeToken { TenantId = _TenantB, UserId = "usr_a", TokenHash = "hash_b", ExpiresUtc = now.AddHours(1) }, token).ConfigureAwait(false);
                        await f.Db.OneTimeTokens.CreateAsync(new OneTimeToken { TenantId = _TenantA, UserId = "usr_a", TokenHash = "hash_old", ExpiresUtc = now.AddHours(-2) }, token).ConfigureAwait(false);
                        OneTimeToken? back = await f.Db.OneTimeTokens.ReadByHashAsync("hash_a", token).ConfigureAwait(false);
                        TestAssert.True(back != null && back.Purpose == OneTimeTokenPurposeEnum.PasswordReset, "read by hash with its purpose");
                        TestAssert.True(await f.Db.OneTimeTokens.MarkUsedAsync(a.Id, now, token).ConfigureAwait(false), "used");
                        TestAssert.True(!await f.Db.OneTimeTokens.MarkUsedAsync(a.Id, now, token).ConfigureAwait(false), "never twice");
                        TestAssert.Equal(1, await f.Db.OneTimeTokens.DeleteExpiredAsync(now.AddHours(-1), token).ConfigureAwait(false), "expired deleted");
                        await f.Db.OneTimeTokens.DeleteForUserAsync(_TenantB, "usr_a", token).ConfigureAwait(false);
                        TestAssert.True(await f.Db.OneTimeTokens.ReadByHashAsync("hash_b", token).ConfigureAwait(false) == null, "deleted in its tenant");
                        TestAssert.True(await f.Db.OneTimeTokens.ReadByHashAsync("hash_a", token).ConfigureAwait(false) != null, "the other tenant's token is kept");
                    }
                })
            };
            cases.AddRange(ProviderContractResourceCases.All(_Suite, _TenantA, _TenantB));
            return new TestSuiteDescriptor(_Suite, "Provider contracts (" + TestDatabase.Provider + ")", cases);
        }

        /// <summary>
        /// A user row for contract cases.
        /// </summary>
        /// <param name="tenantId">Home tenant.</param>
        /// <param name="email">Email; also the normalized email.</param>
        /// <returns>User, not yet stored.</returns>
        public static User NewUser(string tenantId, string email)
        {
            return new User { TenantId = tenantId, AccountId = "acct_contract", Email = email, EmailNormalized = email, FirstName = "Contract", PasswordHash = "h", PasswordSalt = "s", PasswordAlgorithm = "x", PasswordIterations = 1 };
        }

        #endregion
    }
}
