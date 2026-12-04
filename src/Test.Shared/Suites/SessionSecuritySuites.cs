namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Services;
    using MuxCloud.Core.Settings;
    using MuxCloud.Server.Http;
    using Touchstone.Core;

    /// <summary>
    /// Session columns, tenant and account active checks, shorter administrator sessions, revocation auditing, and the
    /// audit store API, on the selected engine.
    /// </summary>
    public static class SessionSecuritySuites
    {
        #region Private-Members

        private const string _Password = "correct horse battery";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Session security suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor SessionSecurity()
        {
            const string suite = "SessionSecurity";
            return new TestSuiteDescriptor(suite, "Session security and the audit store", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "SessionColumns", "Sessions record account, principal type, scheme, and access expiry; administrators get shorter sessions", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        User user = await CreateUserAsync(f, "ada@example.com", token).ConfigureAwait(false);
                        LoginResult mobile = await f.Sessions.LoginAsync(new LoginRequest { Email = "ada@example.com", Password = _Password, Client = "mobile" }, "1.1.1.1", "ua", token).ConfigureAwait(false);
                        AuthSession stored = (await f.Db.Sessions.ReadAsync(mobile.Session.Id, token).ConfigureAwait(false))!;
                        TestAssert.True(stored.AccountId == user.AccountId && stored.PrincipalType == "User" && stored.AuthScheme == "Bearer" && stored.Active && !stored.IsProtected, "user session columns");
                        TestAssert.True(Near(stored.AccessExpiresUtc, DateTime.UtcNow.AddMinutes(60)) && Near(mobile.AccessTokenExpiresUtc, stored.AccessExpiresUtc), "60 minute access token recorded");
                        TestAssert.True(Near(stored.RefreshExpiresUtc, DateTime.UtcNow.AddDays(30)), "30 day session");
                        LoginResult web = await f.Sessions.LoginAsync(new LoginRequest { Email = "ada@example.com", Password = _Password }, "1.1.1.1", "ua", token).ConfigureAwait(false);
                        TestAssert.Equal("Cookie", web.Session.AuthScheme, "web sessions use cookies");
                        LoginResult admin = await f.Sessions.LoginAsync(new LoginRequest { Email = TestSettings.AdminEmail, Password = TestSettings.AdminPassword }, "1.1.1.1", "ua", token).ConfigureAwait(false);
                        TestAssert.Equal("Administrator", admin.Session.PrincipalType, "administrator principal");
                        TestAssert.True(Near(admin.AccessTokenExpiresUtc, DateTime.UtcNow.AddMinutes(15)), "15 minute administrator access token");
                        TestAssert.True(Near(admin.RefreshTokenExpiresUtc, DateTime.UtcNow.AddHours(12)), "12 hour administrator session");
                        LoginResult refreshed = await f.Sessions.RefreshAsync(admin.RefreshToken, "1.1.1.1", token).ConfigureAwait(false);
                        TestAssert.True(Near(refreshed.RefreshTokenExpiresUtc, DateTime.UtcNow.AddHours(12)) && Near(refreshed.AccessTokenExpiresUtc, DateTime.UtcNow.AddMinutes(15)), "refresh keeps administrator lifetimes");
                    }
                }),
                Cases.Sync(suite, "AccessTokenClamp", "Access token minutes clamp to 15..60, administrator minutes to 5..60", () =>
                {
                    AuthSettings auth = new AuthSettings { AccessTokenMinutes = 5, AdminAccessTokenMinutes = 1, AdminSessionHours = 0 };
                    TestAssert.True(auth.AccessTokenMinutes == 15 && auth.AdminAccessTokenMinutes == 5 && auth.AdminSessionHours == 1, "lower clamps");
                    auth.AccessTokenMinutes = 1440;
                    auth.AdminAccessTokenMinutes = 1440;
                    TestAssert.True(auth.AccessTokenMinutes == 60 && auth.AdminAccessTokenMinutes == 60, "upper clamps");
                }),
                Cases.Async(suite, "InactiveTenantAndAccount", "A disabled tenant or account ends its sessions and blocks sign in and refresh", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        User user = await CreateUserAsync(f, "bob@example.com", token).ConfigureAwait(false);
                        LoginResult login = await f.Sessions.LoginAsync(new LoginRequest { Email = "bob@example.com", Password = _Password, Client = "mobile" }, "1.1.1.1", "ua", token).ConfigureAwait(false);
                        TestAssert.True(await f.Sessions.ValidateAccessTokenAsync(login.AccessToken, token).ConfigureAwait(false) != null, "valid before");
                        Tenant tenant = (await f.Db.Tenants.ReadAsync(user.TenantId, token).ConfigureAwait(false))!;
                        tenant.Active = false;
                        await f.Db.Tenants.UpdateAsync(tenant, token).ConfigureAwait(false);
                        f.Sessions.Status.InvalidateTenant(tenant.Id);
                        await AssertLockedOutAsync(f, user, login, "tenant", token).ConfigureAwait(false);
                        tenant.Active = true;
                        await f.Db.Tenants.UpdateAsync(tenant, token).ConfigureAwait(false);
                        f.Sessions.Status.InvalidateTenant(tenant.Id);
                        TestAssert.True(await f.Sessions.ValidateAccessTokenAsync(login.AccessToken, token).ConfigureAwait(false) != null, "valid again with the tenant enabled");
                        Account account = (await f.Db.Accounts.ReadAsync(user.AccountId, token).ConfigureAwait(false))!;
                        account.Active = false;
                        await f.Db.Accounts.UpdateAsync(account, token).ConfigureAwait(false);
                        f.Sessions.Status.InvalidateAccount(account.Id);
                        await AssertLockedOutAsync(f, user, login, "account", token).ConfigureAwait(false);
                    }
                }),
                Cases.Async(suite, "RevocationAudited", "Signing out and revoking a session write session.revoke audit records", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        User user = await CreateUserAsync(f, "cy@example.com", token).ConfigureAwait(false);
                        LoginResult first = await f.Sessions.LoginAsync(new LoginRequest { Email = "cy@example.com", Password = _Password }, "1.1.1.1", "ua", token).ConfigureAwait(false);
                        LoginResult second = await f.Sessions.LoginAsync(new LoginRequest { Email = "cy@example.com", Password = _Password }, "1.1.1.1", "ua", token).ConfigureAwait(false);
                        await f.Sessions.RevokeSessionAsync(first.Session, "signed out", "1.1.1.1", token).ConfigureAwait(false);
                        await f.Sessions.RevokeSessionAsync(user, second.Session.Id, token).ConfigureAwait(false);
                        PagedResult<AuditRecord> revokes = await f.Db.Audit.EnumerateAsync(new AuditFilter { EventType = "session.revoke", TenantId = user.TenantId }, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.Equal(2L, revokes.TotalCount, "two revocations audited");
                        TestAssert.True(revokes.Items.Any(r => r.ResourceId == first.Session.Id && r.Message == "signed out" && r.SourceIp == "1.1.1.1"), "sign-out record");
                        TestAssert.True(!(await f.Db.Sessions.ReadAsync(first.Session.Id, token).ConfigureAwait(false))!.Active, "revoked session inactive");
                    }
                }),
                Cases.Async(suite, "AuditStore", "Audit records are read, searched, and deleted within a tenant, by filter, and by age", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        AuditService audit = new AuditService(f.Db);
                        AuditRecord a1 = new AuditRecord { TenantId = "ten_a", EventType = "x.one", Result = "denied", SourceIp = "9.9.9.9", StatusCode = 403, Method = "GET", Path = "/p", CreatedUtc = DateTime.UtcNow.AddDays(-40) };
                        AuditRecord a2 = new AuditRecord { TenantId = "ten_a", EventType = "x.two" };
                        AuditRecord b1 = new AuditRecord { TenantId = "ten_b", EventType = "x.one" };
                        foreach (AuditRecord r in new[] { a1, a2, b1 }) await audit.WriteAsync(r, token).ConfigureAwait(false);
                        AuditRecord? back = await audit.ReadAsync("ten_a", a1.Id, token).ConfigureAwait(false);
                        TestAssert.True(back != null && back.StatusCode == 403 && back.Method == "GET" && back.Path == "/p" && back.SourceIp == "9.9.9.9", "new columns round trip");
                        TestAssert.True(await audit.ReadAsync("ten_b", a1.Id, token).ConfigureAwait(false) == null, "another tenant reads nothing");
                        TestAssert.True(await audit.ReadAsync(null, b1.Id, token).ConfigureAwait(false) != null, "control plane reads any tenant");
                        TestAssert.Equal(1L, (await audit.EnumerateAsync(new AuditFilter { TenantId = "ten_a", Result = "denied" }, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "result filter");
                        TestAssert.True(!await audit.DeleteAsync("ten_b", a2.Id, token).ConfigureAwait(false), "delete never crosses tenants");
                        TestAssert.True(await audit.DeleteAsync("ten_a", a2.Id, token).ConfigureAwait(false), "delete within tenant");
                        TestAssert.Equal(1, await audit.DeleteOlderThanAsync(DateTime.UtcNow.AddDays(-30), token).ConfigureAwait(false), "retention cutoff");
                        TestAssert.Equal(1, await audit.DeleteByFilterAsync(new AuditFilter { TenantId = "ten_b", EventType = "x.one" }, token).ConfigureAwait(false), "delete by filter");
                        TestAssert.Equal(0L, (await audit.EnumerateAsync(new AuditFilter { EventType = "x.one" }, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "all gone");
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static async Task<User> CreateUserAsync(CoreFixture f, string email, CancellationToken token)
        {
            User user = await f.Signups.SignupAsync(new SignupRequest { Email = email, Password = _Password, AcceptTerms = true }, "203.0.113.1", token).ConfigureAwait(false);
            await f.Signups.VerifyEmailAsync(RecordingNotifier.TokenFrom(f.Notifier.LastVerificationLink), token).ConfigureAwait(false);
            return (await f.Db.Users.ReadAsync(user.Id, token).ConfigureAwait(false))!;
        }

        private static async Task AssertLockedOutAsync(CoreFixture f, User user, LoginResult login, string what, CancellationToken token)
        {
            TestAssert.True(await f.Sessions.ValidateAccessTokenAsync(login.AccessToken, token).ConfigureAwait(false) == null, "access token refused with the " + what + " disabled");
            TestAssert.True(await f.Sessions.ValidateSessionAsync(user.TenantId, user.Id, login.Session.Id, token).ConfigureAwait(false) == null, "session refused with the " + what + " disabled");
            MuxCloudException? refresh = await CatchAsync(() => f.Sessions.RefreshAsync(login.RefreshToken, "1.1.1.1", token)).ConfigureAwait(false);
            TestAssert.Equal(401, refresh == null ? 0 : ErrorMapper.StatusCode(refresh), "refresh refused with the " + what + " disabled");
            MuxCloudException? signIn = await CatchAsync(() => f.Sessions.LoginAsync(new LoginRequest { Email = user.Email, Password = _Password }, "1.1.1.1", "ua", token)).ConfigureAwait(false);
            TestAssert.Equal("AccountDisabled", signIn?.ErrorCode, "sign in refused with the " + what + " disabled");
        }

        private static async Task<MuxCloudException?> CatchAsync(Func<Task> action)
        {
            try
            {
                await action().ConfigureAwait(false);
                return null;
            }
            catch (MuxCloudException e)
            {
                return e;
            }
        }

        private static bool Near(DateTime actual, DateTime expected)
        {
            return Math.Abs((actual - expected).TotalSeconds) < 30;
        }

        #endregion
    }
}
