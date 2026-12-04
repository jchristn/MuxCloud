namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Responses;
    using MuxCloud.Protocol;
    using Touchstone.Core;

    /// <summary>
    /// The list surface (P3.7): every list route answers a page, sorts by its allow-list, filters before paging, and
    /// rejects malformed list parameters with the field named.
    /// </summary>
    public static class ListSuites
    {
        #region Private-Members

        private static readonly TimeSpan _Wait = TimeSpan.FromSeconds(10);

        #endregion

        #region Public-Methods

        /// <summary>
        /// List conventions suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor ListConventions()
        {
            const string suite = "ListConventions";
            return new TestSuiteDescriptor(suite, "List surface and query conventions", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "SortAllowList", "Sort fields map through the allow-list, nulls sort last, and id breaks ties", () =>
                {
                    ListQuery query = new ListQuery { SortBy = "EMAIL", SortDirection = SortDirectionEnum.Ascending };
                    TestAssert.True(ListSorts.Users.Allows("email") && !ListSorts.Users.Allows("password_hash") && !ListSorts.Users.Allows(null), "allow-list is case-insensitive and closed");
                    TestAssert.Equal("CASE WHEN email_normalized IS NULL THEN 1 ELSE 0 END ASC, email_normalized ASC, id ASC", ListSorts.Users.OrderBy(query), "explicit sort");
                    TestAssert.Equal("CASE WHEN created_utc IS NULL THEN 1 ELSE 0 END ASC, created_utc DESC, id DESC", ListSorts.Users.OrderBy(new ListQuery()), "default sort");
                    TestAssert.Equal("CASE WHEN price_cents IS NULL THEN 1 ELSE 0 END ASC, price_cents ASC, id ASC", ListSorts.Plans.OrderBy(new ListQuery { SortBy = "nope" }), "unknown field falls back to the default");
                    TestAssert.Equal(1000, new ListQuery { PageSize = 5000 }.PageSize, "page size clamped high");
                    TestAssert.Equal(1, new ListQuery { PageSize = 0 }.PageSize, "page size clamped low");
                    TestAssert.Equal(3L, new PagedResult<string> { PageSize = 10, TotalCount = 21 }.TotalPages, "total pages");
                    TestAssert.Equal(0L, new PagedResult<string> { PageSize = 10, TotalCount = 0 }.TotalPages, "no pages when empty");
                }),
                Cases.Async(suite, "EveryListPaged", "Every list route answers a page with items, pageNumber, pageSize, totalCount, and totalPages", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "paged", token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        User? admin = await f.Server.Database.Users.ReadByEmailAsync(TestSettings.AdminEmail.ToLowerInvariant(), token).ConfigureAwait(false);
                        TestAssert.True(admin != null, "admin exists");
                        string[] paths = new[]
                        {
                            "/v3.0/api/machines",
                            "/v3.0/api/machines/" + enrolled.MachineId + "/connections",
                            "/v3.0/api/devices",
                            "/v3.0/api/account/sessions",
                            "/v3.0/api/billing/plans",
                            "/v3.0/api/admin/users",
                            "/v3.0/api/admin/machines",
                            "/v3.0/api/admin/plans",
                            "/v3.0/api/admin/accounts/" + admin!.AccountId + "/overrides",
                            "/v3.0/api/audit",
                            "/v3.0/api/request-history",
                            "/v3.0/api/tenants",
                            "/v3.0/api/tenants/" + login.Tenant!.TenantId + "/members",
                            "/v3.0/api/tenants/" + login.Tenant!.TenantId + "/invitations",
                            "/v3.0/api/invitations",
                            "/v3.0/api/roles",
                            "/v3.0/api/account/credentials",
                            "/v3.0/api/admin/credentials"
                        };
                        using (HttpClient client = f.BearerClient(login.AccessToken))
                        {
                            foreach (string path in paths)
                            {
                                HttpResponseMessage response = await client.GetAsync(path + "?pageSize=2&sortDir=asc", token).ConfigureAwait(false);
                                TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, path);
                                JsonElement body = await BodyAsync(response, token).ConfigureAwait(false);
                                TestAssert.True(body.ValueKind == JsonValueKind.Object, path + " answers an object");
                                TestAssert.True(body.GetProperty("items").ValueKind == JsonValueKind.Array, path + " items");
                                TestAssert.Equal(1, body.GetProperty("pageNumber").GetInt32(), path + " pageNumber");
                                TestAssert.Equal(2, body.GetProperty("pageSize").GetInt32(), path + " pageSize");
                                long total = body.GetProperty("totalCount").GetInt64();
                                TestAssert.Equal((total + 1) / 2, body.GetProperty("totalPages").GetInt64(), path + " totalPages");
                                TestAssert.True(body.GetProperty("items").GetArrayLength() <= 2, path + " page size honored");
                            }

                            JsonElement big = await BodyAsync(await client.GetAsync("/v3.0/api/admin/users?pageSize=5000", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.Equal(1000, big.GetProperty("pageSize").GetInt32(), "page size clamped to 1000");
                        }
                    }
                }),
                Cases.Async(suite, "InvalidParameters", "Unknown sort fields, bad directions, malformed numbers, and inverted ranges answer 400 with the field", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient client = f.BearerClient(login.AccessToken))
                        {
                            await ExpectFieldAsync(client, "/v3.0/api/machines?sortBy=secret", "sortBy", "UnsupportedSort", token).ConfigureAwait(false);
                            await ExpectFieldAsync(client, "/v3.0/api/admin/users?sortBy=passwordHash", "sortBy", "UnsupportedSort", token).ConfigureAwait(false);
                            await ExpectFieldAsync(client, "/v3.0/api/devices?sortDir=sideways", "sortDir", "Invalid", token).ConfigureAwait(false);
                            await ExpectFieldAsync(client, "/v3.0/api/audit?pageNumber=two", "pageNumber", "Invalid", token).ConfigureAwait(false);
                            await ExpectFieldAsync(client, "/v3.0/api/machines?online=maybe", "online", "Invalid", token).ConfigureAwait(false);
                            await ExpectFieldAsync(client, "/v3.0/api/request-history?minDurationMs=fast", "minDurationMs", "Invalid", token).ConfigureAwait(false);
                            await ExpectFieldAsync(client, "/v3.0/api/request-history?statusCode=ok", "statusCode", "Invalid", token).ConfigureAwait(false);
                            await ExpectFieldAsync(client, "/v3.0/api/admin/users?fromUtc=2026-01-02T00:00:00Z&toUtc=2026-01-01T00:00:00Z", "toUtc", "Invalid", token).ConfigureAwait(false);
                            HttpResponseMessage sorted = await client.GetAsync("/v3.0/api/admin/users?sortBy=EMAIL&sortDir=DESC", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, sorted.StatusCode, "sort field and direction are case-insensitive");
                        }
                    }
                }),
                Cases.Async(suite, "MachinesFilteredBeforePaging", "Machine lists filter online in SQL before paging, totals count every match, and the summary counts all machines", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse alpha = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "alpha", token).ConfigureAwait(false);
                        EnrollResponse bravo = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "bravo", token).ConfigureAwait(false);
                        EnrollResponse charlie = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "Charlie", token).ConfigureAwait(false);
                        EnrollResponse delta = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "delta", token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient client = f.BearerClient(login.AccessToken))
                        {
                            TestAssert.Equal(HttpStatusCode.OK, (await client.PostAsync("/v3.0/api/machines/" + delta.MachineId + "/revoke", ServerFixture.Json(new { }), token).ConfigureAwait(false)).StatusCode, "revoke delta");
                            await using (FakeMachine machine = new FakeMachine(f.BaseUrl, charlie.MachineId, charlie.MachineSecret))
                            {
                                await machine.ConnectAsync(token).ConfigureAwait(false);
                                TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "charlie welcomed");
                                await machine.SendStatusAsync(new MachineStatusPayload { ActiveRuns = 2, AwaitingApproval = 1, RemoteToolApproval = false }, token).ConfigureAwait(false);
                                TestAssert.True(await TestWait.UntilAsync(() => SummaryAsync(client, token).Result.ActiveRuns == 2, token).ConfigureAwait(false), "status reported");

                                PagedResult<MachineDto> first = await PageAsync<MachineDto>(client, "/v3.0/api/machines?pageSize=1", token).ConfigureAwait(false);
                                TestAssert.Equal(3L, first.TotalCount, "revoked machines excluded by default");
                                TestAssert.Equal(3L, first.TotalPages, "three pages of one");
                                TestAssert.Equal(charlie.MachineId, first.Items.Single().Id, "default order puts the online machine first");

                                PagedResult<MachineDto> online = await PageAsync<MachineDto>(client, "/v3.0/api/machines?online=true&pageSize=1", token).ConfigureAwait(false);
                                TestAssert.Equal(1L, online.TotalCount, "online filter counts before paging");
                                PagedResult<MachineDto> offline = await PageAsync<MachineDto>(client, "/v3.0/api/machines?online=false&pageSize=1", token).ConfigureAwait(false);
                                TestAssert.Equal(2L, offline.TotalCount, "offline total counts every offline machine");
                                TestAssert.True(offline.Items.Single().Online == false, "offline page holds an offline machine");
                                PagedResult<MachineDto> second = await PageAsync<MachineDto>(client, "/v3.0/api/machines?online=false&pageSize=1&pageNumber=2", token).ConfigureAwait(false);
                                TestAssert.True(second.Items.Single().Id != offline.Items.Single().Id, "second offline page differs");

                                PagedResult<MachineDto> adminOffline = await PageAsync<MachineDto>(client, "/v3.0/api/admin/machines?online=false&pageSize=1", token).ConfigureAwait(false);
                                TestAssert.Equal(2L, adminOffline.TotalCount, "admin total is correct with the online filter");
                                TestAssert.Equal(1, adminOffline.Items.Count, "admin page is full");
                                PagedResult<MachineDto> adminAll = await PageAsync<MachineDto>(client, "/v3.0/api/admin/machines?includeRevoked=true", token).ConfigureAwait(false);
                                TestAssert.Equal(4L, adminAll.TotalCount, "includeRevoked");

                                PagedResult<MachineDto> byName = await PageAsync<MachineDto>(client, "/v3.0/api/machines?sortBy=name&sortDir=asc", token).ConfigureAwait(false);
                                TestAssert.Equal("alpha,bravo,Charlie", String.Join(",", byName.Items.Select(m => m.Name)), "name sort is case-insensitive");
                                PagedResult<MachineDto> byNameDesc = await PageAsync<MachineDto>(client, "/v3.0/api/machines?sortBy=name&sortDir=desc", token).ConfigureAwait(false);
                                TestAssert.Equal("Charlie,bravo,alpha", String.Join(",", byNameDesc.Items.Select(m => m.Name)), "descending name sort");
                                PagedResult<MachineDto> bySeen = await PageAsync<MachineDto>(client, "/v3.0/api/machines?sortBy=lastSeenUtc&sortDir=asc", token).ConfigureAwait(false);
                                TestAssert.Equal(3, bySeen.Items.Count, "last-seen sort tolerates nulls");
                                PagedResult<MachineDto> future = await PageAsync<MachineDto>(client, "/v3.0/api/machines?fromUtc=" + Uri.EscapeDataString(DateTime.UtcNow.AddHours(1).ToString("o")), token).ConfigureAwait(false);
                                TestAssert.Equal(0L, future.TotalCount, "fromUtc filters on creation time");

                                MachineSummary summary = await SummaryAsync(client, token).ConfigureAwait(false);
                                TestAssert.Equal(3L, summary.Total, "summary total");
                                TestAssert.Equal(1L, summary.Online, "summary online");
                                TestAssert.Equal(2L, summary.Offline, "summary offline");
                                TestAssert.Equal(1L, summary.Revoked, "summary revoked");
                                TestAssert.Equal(1L, summary.AwaitingApproval, "summary awaiting approval");
                                TestAssert.True(alpha.MachineId != bravo.MachineId, "distinct machines");
                            }
                        }
                    }
                }),
                Cases.Async(suite, "RequestHistoryFilters", "Request history filters by status range, failure, duration, and request id", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient client = f.BearerClient(login.AccessToken))
                        {
                            HttpResponseMessage missing = await client.GetAsync("/v3.0/api/machines/mch_missing", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.NotFound, missing.StatusCode, "a failing request");
                            string missingId = missing.Headers.GetValues("X-Request-Id").First();
                            HttpResponseMessage fine = await client.GetAsync("/v3.0/api/account", token).ConfigureAwait(false);
                            string fineId = fine.Headers.GetValues("X-Request-Id").First();
                            TestAssert.True(await TestWait.UntilAsync(() => PageAsync<RequestHistoryEntry>(client, "/v3.0/api/request-history?requestId=" + fineId, token).Result.TotalCount == 1, token).ConfigureAwait(false), "captured under its request id");

                            PagedResult<RequestHistoryEntry> byId = await PageAsync<RequestHistoryEntry>(client, "/v3.0/api/request-history?requestId=" + missingId, token).ConfigureAwait(false);
                            TestAssert.Equal(1L, byId.TotalCount, "request id filter");
                            TestAssert.Equal(404, byId.Items[0].StatusCode, "the entry is the failing request");
                            PagedResult<RequestHistoryEntry> failed = await PageAsync<RequestHistoryEntry>(client, "/v3.0/api/request-history?failed=true&pageSize=100", token).ConfigureAwait(false);
                            TestAssert.True(failed.TotalCount >= 1 && failed.Items.All(e => e.StatusCode >= 400), "failed filter");
                            PagedResult<RequestHistoryEntry> succeeded = await PageAsync<RequestHistoryEntry>(client, "/v3.0/api/request-history?failed=false&pageSize=100", token).ConfigureAwait(false);
                            TestAssert.True(succeeded.TotalCount >= 1 && succeeded.Items.All(e => e.StatusCode < 400), "success filter");
                            PagedResult<RequestHistoryEntry> range = await PageAsync<RequestHistoryEntry>(client, "/v3.0/api/request-history?statusMin=404&statusMax=404&pageSize=100", token).ConfigureAwait(false);
                            TestAssert.True(range.TotalCount >= 1 && range.Items.All(e => e.StatusCode == 404), "status range");
                            PagedResult<RequestHistoryEntry> slow = await PageAsync<RequestHistoryEntry>(client, "/v3.0/api/request-history?minDurationMs=600000", token).ConfigureAwait(false);
                            TestAssert.Equal(0L, slow.TotalCount, "minimum duration");
                            PagedResult<RequestHistoryEntry> quick = await PageAsync<RequestHistoryEntry>(client, "/v3.0/api/request-history?maxDurationMs=600000&sortBy=durationMs&sortDir=desc&pageSize=100", token).ConfigureAwait(false);
                            TestAssert.True(quick.TotalCount >= 2, "maximum duration");
                            for (int i = 1; i < quick.Items.Count; i++) TestAssert.True(quick.Items[i - 1].DurationMs >= quick.Items[i].DurationMs, "duration sort");
                        }
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static async Task ExpectFieldAsync(HttpClient client, string path, string field, string detailCode, CancellationToken token)
        {
            HttpResponseMessage response = await client.GetAsync(path, token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.BadRequest, response.StatusCode, path);
            JsonElement body = await BodyAsync(response, token).ConfigureAwait(false);
            TestAssert.Equal("BadRequest", body.GetProperty("code").GetString(), path + " code");
            TestAssert.Equal(field, body.GetProperty("field").GetString(), path + " field");
            TestAssert.Equal(detailCode, body.GetProperty("detailCode").GetString(), path + " detailCode");
        }

        private static async Task<PagedResult<T>> PageAsync<T>(HttpClient client, string path, CancellationToken token)
        {
            HttpResponseMessage response = await client.GetAsync(path, token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, path);
            return await ServerFixture.ReadAsync<PagedResult<T>>(response, token).ConfigureAwait(false);
        }

        private static async Task<MachineSummary> SummaryAsync(HttpClient client, CancellationToken token)
        {
            HttpResponseMessage response = await client.GetAsync("/v3.0/api/machines/summary", token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, "machine summary");
            return await ServerFixture.ReadAsync<MachineSummary>(response, token).ConfigureAwait(false);
        }

        private static async Task<JsonElement> BodyAsync(HttpResponseMessage response, CancellationToken token)
        {
            string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            using (JsonDocument document = JsonDocument.Parse(text))
            {
                return document.RootElement.Clone();
            }
        }

        #endregion
    }
}
