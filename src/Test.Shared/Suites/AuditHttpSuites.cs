namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using Touchstone.Core;

    /// <summary>
    /// The tenant-scoped audit and request history routes, denial auditing with flood control, and the per-IP limit on
    /// the authentication routes, against a real server.
    /// </summary>
    public static class AuditHttpSuites
    {
        #region Private-Members

        private const string _BobEmail = "bob@example.com";
        private const string _BobPassword = "bob password 123";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Audit over HTTP suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor AuditHttp()
        {
            const string suite = "AuditHttp";
            return new TestSuiteDescriptor(suite, "Audit and request history over HTTP", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "DenialsAudited", "401, 403, and cross-tenant 404 write authorization.denied records with request detail", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_BobEmail, _BobPassword, token).ConfigureAwait(false);
                        LoginResponse bob = await f.MobileLoginAsync(_BobEmail, _BobPassword, token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient anon = f.BearerClient(null))
                        using (HttpClient b = f.BearerClient(bob.AccessToken))
                        using (HttpClient a = f.BearerClient(admin.AccessToken))
                        {
                            HttpRequestMessage traced = new HttpRequestMessage(HttpMethod.Get, "/v3.0/api/account");
                            traced.Headers.Add("X-Correlation-Id", "corr-123");
                            traced.Headers.Add("traceparent", "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01");
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await anon.SendAsync(traced, token).ConfigureAwait(false)).StatusCode, "anonymous refused");
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("/v3.0/api/admin/stats", token).ConfigureAwait(false)).StatusCode, "non-admin refused");
                            List<AuditRecordDto> denied = await ListAsync(a, "/v3.0/api/audit?eventType=authorization.denied&pageSize=100", token).ConfigureAwait(false);
                            AuditRecordDto unauth = denied.Single(r => r.StatusCode == 401);
                            TestAssert.True(unauth.Result == "denied" && unauth.Method == "GET" && unauth.Path == "/v3.0/api/account" && unauth.PrincipalType == "Anonymous" && unauth.AuthnResult == "NotFound" && unauth.RequiredPermission == "authenticated", "401 detail");
                            TestAssert.True(unauth.CorrelationId == "corr-123" && unauth.TraceId == "0af7651916cd43dd8448eb211c80319c", "correlation and trace identifiers");
                            AuditRecordDto forbidden = denied.Single(r => r.StatusCode == 403);
                            TestAssert.True(forbidden.TenantId.Length > 0 && forbidden.SessionId.Length > 0 && forbidden.AuthnResult == "Success" && forbidden.AuthzResult == "DeniedImplicit" && forbidden.RequiredPermission == "system.admin" && forbidden.AuthScheme == "Bearer", "403 detail");
                            List<AuditRecordDto> adminRecords = await ListAsync(a, "/v3.0/api/audit?userId=" + denied.Select(r => r.UserId).First(u => u.Length > 0) + "&pageSize=5", token).ConfigureAwait(false);
                            TestAssert.True(adminRecords.Count > 0, "user filter");
                            TestAssert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/v3.0/api/audit/" + unauth.Id, token).ConfigureAwait(false)).StatusCode, "another tenant's record is not found");
                            List<AuditRecordDto> notFound = await ListAsync(a, "/v3.0/api/audit?eventType=authorization.denied&pageSize=100", token).ConfigureAwait(false);
                            TestAssert.True(notFound.Any(r => r.StatusCode == 404 && r.RequestType == "AuditRead" && r.AuthzResult == "NotFound"), "cross-tenant 404 audited");
                        }
                    }
                }),
                Cases.Async(suite, "DenialFloodControl", "Denials beyond the per-IP budget are not recorded", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token, (MuxCloud.Core.Settings.MuxCloudSettings s) => s.Auth.DenialAuditsPerIpPerMinute = 3).ConfigureAwait(false))
                    {
                        using (HttpClient anon = f.BearerClient(null))
                        {
                            for (int i = 0; i < 8; i++) TestAssert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/v3.0/api/account", token).ConfigureAwait(false)).StatusCode, "refused " + i);
                        }

                        PagedResult<AuditRecord> rows = await f.Server.Database.Audit.EnumerateAsync(new AuditFilter { EventType = "authorization.denied" }, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.Equal(3L, rows.TotalCount, "three recorded, five suppressed");
                    }
                }),
                Cases.Async(suite, "AuditRoutesScoped", "Members see only their tenant's audit records; owners and administrators delete; /admin/audit is gone", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_BobEmail, _BobPassword, token).ConfigureAwait(false);
                        LoginResponse bob = await f.MobileLoginAsync(_BobEmail, _BobPassword, token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient(bob.AccessToken))
                        using (HttpClient a = f.BearerClient(admin.AccessToken))
                        {
                            List<AuditRecordDto> mine = await ListAsync(b, "/v3.0/api/audit?pageSize=100", token).ConfigureAwait(false);
                            string bobTenant = mine.First(r => r.EventType == "auth.login").TenantId;
                            TestAssert.True(mine.Count > 0 && mine.All(r => r.TenantId == bobTenant), "own tenant only");
                            TestAssert.True(mine.Where(r => r.UserId.Length > 0).All(r => r.Principal == _BobEmail), "own principal shown");
                            List<AuditRecordDto> all = await ListAsync(a, "/v3.0/api/audit?pageSize=100", token).ConfigureAwait(false);
                            TestAssert.True(all.Any(r => r.TenantId != bobTenant), "administrators see every tenant");
                            TestAssert.True((await ListAsync(a, "/v3.0/api/audit?pageSize=100&tenantId=" + bobTenant, token).ConfigureAwait(false)).All(r => r.TenantId == bobTenant), "administrators filter by tenant");
                            string other = all.First(r => r.TenantId != bobTenant && r.TenantId.Length > 0).TenantId;
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("/v3.0/api/audit?tenantId=" + other, token).ConfigureAwait(false)).StatusCode, "another tenant refused");
                            TestAssert.Equal(HttpStatusCode.OK, (await b.GetAsync("/v3.0/api/audit/" + mine[0].Id, token).ConfigureAwait(false)).StatusCode, "own record readable");
                            TestAssert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync("/v3.0/api/audit/" + mine[0].Id, token).ConfigureAwait(false)).StatusCode, "an owner deletes their tenant's record");
                            TestAssert.Equal(HttpStatusCode.NotFound, (await a.GetAsync("/v3.0/api/admin/audit", token).ConfigureAwait(false)).StatusCode, "/admin/audit removed");
                            TestAssert.Equal(HttpStatusCode.BadRequest, (await a.DeleteAsync("/v3.0/api/audit", token).ConfigureAwait(false)).StatusCode, "unfiltered delete refused");
                            TestAssert.Equal(HttpStatusCode.NoContent, (await a.DeleteAsync("/v3.0/api/audit/" + mine[1].Id, token).ConfigureAwait(false)).StatusCode, "administrator deletes one");
                            TestAssert.Equal(HttpStatusCode.NotFound, (await a.DeleteAsync("/v3.0/api/audit/" + mine[1].Id, token).ConfigureAwait(false)).StatusCode, "already gone");
                            HttpResponseMessage bulk = await a.DeleteAsync("/v3.0/api/audit?tenantId=" + bobTenant, token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, bulk.StatusCode, "delete by filter");
                            TestAssert.Equal(mine.Count + 1, (await ServerFixture.ReadAsync<DeletedCountResponse>(bulk, token).ConfigureAwait(false)).DeletedCount, "deleted count: the remaining records, the denial since, and the two authz.bypass records of the administrator's reads of this tenant");
                        }
                    }
                }),
                Cases.Async(suite, "RequestHistoryScoped", "Users see, summarize, and delete only their tenant's request history", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_BobEmail, _BobPassword, token).ConfigureAwait(false);
                        LoginResponse bob = await f.MobileLoginAsync(_BobEmail, _BobPassword, token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient(bob.AccessToken))
                        using (HttpClient a = f.BearerClient(admin.AccessToken))
                        {
                            for (int i = 0; i < 3; i++) await b.GetAsync("/v3.0/api/account", token).ConfigureAwait(false);
                            for (int i = 0; i < 2; i++) await a.GetAsync("/v3.0/api/account", token).ConfigureAwait(false);
                            await Task.Delay(300, token).ConfigureAwait(false);
                            PagedResult<RequestHistoryEntry> mine = await ServerFixture.ReadAsync<PagedResult<RequestHistoryEntry>>(await b.GetAsync("/v3.0/api/request-history?pathContains=api/account&pageSize=50", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.Equal(3L, mine.TotalCount, "own tenant's requests only");
                            PagedResult<RequestHistoryEntry> all = await ServerFixture.ReadAsync<PagedResult<RequestHistoryEntry>>(await a.GetAsync("/v3.0/api/request-history?pathContains=api/account&pageSize=50", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.True(all.TotalCount >= 5, "administrators see every tenant");
                            RequestHistoryEntry adminEntry = all.Items.First(e => e.TenantId != mine.Items[0].TenantId);
                            TestAssert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/v3.0/api/request-history/" + adminEntry.Id, token).ConfigureAwait(false)).StatusCode, "another tenant's entry is not found");
                            TestAssert.Equal(HttpStatusCode.NotFound, (await b.DeleteAsync("/v3.0/api/request-history/" + adminEntry.Id, token).ConfigureAwait(false)).StatusCode, "another tenant's entry cannot be deleted");
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("/v3.0/api/request-history?tenantId=" + adminEntry.TenantId, token).ConfigureAwait(false)).StatusCode, "another tenant refused");
                            DateTime now = DateTime.UtcNow;
                            string range = "fromUtc=" + Uri.EscapeDataString(now.AddMinutes(-10).ToString("O")) + "&toUtc=" + Uri.EscapeDataString(now.AddMinutes(1).ToString("O")) + "&bucketMinutes=1&pathContains=api/account";
                            RequestHistorySummary summary = await ServerFixture.ReadAsync<RequestHistorySummary>(await b.GetAsync("/v3.0/api/request-history/summary?" + range, token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.True(summary.TotalCount == 3 && summary.TotalSuccess == 3 && summary.Buckets.Count == 11 && summary.Buckets.Sum(x => x.SuccessCount) == 3, "own tenant summary with empty buckets");
                            TestAssert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync("/v3.0/api/request-history/" + mine.Items[0].Id, token).ConfigureAwait(false)).StatusCode, "own entry deleted");
                        }
                    }
                }),
                Cases.Async(suite, "IpRateLimited", "Sign-in beyond the per-IP budget gets 429 with Retry-After and an audit record", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token, (MuxCloud.Core.Settings.MuxCloudSettings s) => s.Auth.IpAuthRequestsPerWindow = 3).ConfigureAwait(false))
                    {
                        using (HttpClient anon = f.BearerClient(null))
                        {
                            for (int i = 0; i < 3; i++)
                            {
                                HttpResponseMessage wrong = await anon.PostAsync("/v3.0/api/auth/login", ServerFixture.Json(new LoginRequest { Email = "nobody" + i + "@example.com", Password = "whatever pw" }), token).ConfigureAwait(false);
                                TestAssert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode, "within budget " + i);
                            }

                            HttpResponseMessage limited = await anon.PostAsync("/v3.0/api/auth/login", ServerFixture.Json(new LoginRequest { Email = "nobody@example.com", Password = "whatever pw" }), token).ConfigureAwait(false);
                            TestAssert.Equal((HttpStatusCode)429, limited.StatusCode, "over budget");
                            TestAssert.True(limited.Headers.RetryAfter != null, "Retry-After");
                            HttpResponseMessage signup = await anon.PostAsync("/v3.0/api/auth/signup", ServerFixture.Json(new SignupRequest { Email = "new@example.com", Password = "long enough pw", AcceptTerms = true }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Created, signup.StatusCode, "each route has its own budget");
                        }

                        PagedResult<AuditRecord> rows = await f.Server.Database.Audit.EnumerateAsync(new AuditFilter { EventType = "rate_limit.exceeded" }, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.True(rows.TotalCount == 1 && rows.Items[0].StatusCode == 429 && rows.Items[0].Path == "/v3.0/api/auth/login", "429 audited");
                        PagedResult<AuditRecord> denied = await f.Server.Database.Audit.EnumerateAsync(new AuditFilter { EventType = "authorization.denied" }, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.Equal(0L, denied.TotalCount, "wrong passwords are audited by sign-in, not as denials");
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static async Task<List<AuditRecordDto>> ListAsync(HttpClient client, string url, CancellationToken token)
        {
            HttpResponseMessage response = await client.GetAsync(url, token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, "GET " + url);
            return (await ServerFixture.ReadAsync<PagedResult<AuditRecordDto>>(response, token).ConfigureAwait(false)).Items;
        }

        #endregion
    }
}
