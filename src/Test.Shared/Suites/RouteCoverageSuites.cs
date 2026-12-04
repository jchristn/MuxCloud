namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Responses;
    using MuxCloud.Server.Http;
    using Test.Shared.RouteCoverage;
    using Touchstone.Core;

    /// <summary>
    /// The route coverage gate (ENDPOINT_SYNC_PLAN.md P5.2, audit BTA-11, and the every-route sweep P3.8 left to P5.2):
    /// it walks the OpenAPI document and requires, for every REST route, an anonymous case, a non-admin case, and a
    /// wrong-tenant case (<see cref="RouteCoverageMatrix"/>), then runs them all against one two-tenant world.
    /// </summary>
    public static class RouteCoverageSuites
    {
        #region Private-Members

        private const string _Suite = "RouteCoverage";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Route coverage suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor RouteCoverage()
        {
            return new TestSuiteDescriptor(_Suite, "Every route: anonymous, non-admin, and wrong-tenant cases", new List<TestCaseDescriptor>
            {
                Cases.Async(_Suite, "RequestsInSessionTenant", "A request made in a team tenant is recorded in that tenant's request history, not the user's personal tenant", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        const string email = "team@example.com";
                        const string password = "route coverage 123";
                        await f.CreateVerifiedUserAsync(email, password, token).ConfigureAwait(false);
                        string personal = await TenancyFlows.HomeTenantAsync(f, email, token).ConfigureAwait(false);
                        TenantDto team;
                        using (HttpClient home = f.BearerClient((await f.MobileLoginAsync(email, password, token).ConfigureAwait(false)).AccessToken)) team = await TenancyFlows.CreateTeamAsync(home, "Team", token).ConfigureAwait(false);
                        using (HttpClient client = f.BearerClient((await f.MobileLoginAsync(email, password, token, team.TenantId).ConfigureAwait(false)).AccessToken))
                        {
                            HttpResponseMessage response = await client.GetAsync("/v3.0/api/machines", token).ConfigureAwait(false);
                            string requestId = response.Headers.GetValues("X-Request-Id").First();
                            TestAssert.True(await TestWait.UntilAsync(() => f.Server.Database.RequestHistory.ReadAsync(requestId, token).Result != null, token).ConfigureAwait(false), "the request is recorded");
                            TestAssert.Equal(team.TenantId, (await f.Server.Database.RequestHistory.ReadAsync(requestId, token).ConfigureAwait(false))!.TenantId, "recorded in the session's tenant");
                            TestAssert.True(await f.Server.Database.RequestHistory.ReadAsync(personal, requestId, token).ConfigureAwait(false) == null, "not in the personal tenant");
                            TestAssert.True(await TenancyFlows.MentionsAsync(await client.GetAsync("/v3.0/api/request-history", token).ConfigureAwait(false), requestId, token).ConfigureAwait(false), "the team's request history lists it");
                        }
                    }
                }),
                Cases.Async(_Suite, "OpenApiMatchesRouteTable", "The OpenAPI document lists exactly the REST routes the server registered", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        List<OpenApiOperation> operations = await OperationsAsync(f, token).ConfigureAwait(false);
                        List<string> documented = operations.Select(o => o.ToString()).OrderBy(s => s, StringComparer.Ordinal).ToList();
                        List<string> registered = f.Server.Routes.All.Select(r => r.Method.ToString().ToUpperInvariant() + " " + r.Path).OrderBy(s => s, StringComparer.Ordinal).ToList();
                        TestAssert.Equal(documented.Count, documented.Distinct(StringComparer.Ordinal).Count(), "each operation is documented once");
                        TestAssert.Equal(String.Join("\n", registered), String.Join("\n", documented), "documented versus registered routes");
                    }
                }),
                Cases.Async(_Suite, "EveryRouteHasCases", "Every documented route has an anonymous, a non-admin, and a wrong-tenant case, and the table has no stale entries", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        List<OpenApiOperation> operations = await OperationsAsync(f, token).ConfigureAwait(false);
                        HashSet<RequestTypeEnum> seen = new HashSet<RequestTypeEnum>();
                        foreach (OpenApiOperation op in operations)
                        {
                            RequestTypeEnum type = WrongTenantSweep.RequestTypeOf(f, op);
                            seen.Add(type);
                            TestAssert.True(RouteCoverageMatrix.All.TryGetValue(type, out RouteCoverageEntry? entry), op + " (" + type + ") has an entry in RouteCoverageMatrix");
                            OperationScope scope = OperationScopeMap.Get(type);
                            TestAssert.Equal(scope.Access == OperationAccessEnum.Anonymous, entry!.AnonymousStatus.HasValue, op + ": an anonymous route pins its anonymous status, an authenticated one answers 401");
                            bool wrongTenant = entry.Probes.Count > 0 || entry.ListExcludesOtherTenant;
                            TestAssert.True(wrongTenant != (entry.NotTenantScopedReason != null), op + ": a wrong-tenant case, or the reason it has none, but not both");
                            TestAssert.True(!entry.ListExcludesOtherTenant || op.Method == "GET", op + ": only GET routes are list-checked");
                            List<string> parameters = RouteRequests.Parameters(op.Path);
                            foreach (WrongTenantProbe probe in entry.Probes)
                            {
                                foreach (string name in probe.PathParameters.Keys) TestAssert.True(parameters.Contains(name), op + " probe '" + probe.Description + "' fills {" + name + "}, which the route has");
                            }

                            TestAssert.True(NonAdminCase(scope).Length > 0, op + " has a non-admin case");
                        }

                        List<RequestTypeEnum> stale = RouteCoverageMatrix.All.Keys.Where(k => !seen.Contains(k)).ToList();
                        TestAssert.True(stale.Count == 0, "entries for routes that are not documented: " + String.Join(", ", stale));
                        TestAssert.True(operations.Count >= 90, "the gate walks every route (" + operations.Count + ")");
                    }
                }),
                Cases.Async(_Suite, "AnonymousSweep", "Every documented route answers an anonymous caller: 401 when it needs a signed-in caller, and its pinned status otherwise", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        List<OpenApiOperation> operations = await OperationsAsync(f, token).ConfigureAwait(false);
                        List<string> mismatches = new List<string>();
                        using (HttpClient anonymous = f.BearerClient(null))
                        {
                            foreach (OpenApiOperation op in operations)
                            {
                                RouteCoverageEntry entry = RouteCoverageMatrix.All[WrongTenantSweep.RequestTypeOf(f, op)];
                                HttpRequestMessage request = RouteRequests.Create(op.Method, RouteRequests.Concrete(op.Path, RouteRequests.NoRecord), "x", op.Method == "GET" || op.Method == "DELETE" ? null : new { });
                                HttpResponseMessage response = await anonymous.SendAsync(request, token).ConfigureAwait(false);
                                int expected = entry.AnonymousStatus ?? 401;
                                if ((int)response.StatusCode != expected) mismatches.Add(op + ": expected " + expected + ", got " + (int)response.StatusCode + " " + await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
                            }
                        }

                        TestAssert.True(mismatches.Count == 0, "anonymous answers:\n" + String.Join("\n", mismatches));
                    }
                }),
                Cases.Async(_Suite, "NonAdminSweep", "System routes refuse tenant owners and viewers; tenant routes refuse every built-in role their permission leaves out; open routes let a viewer in", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        RouteCoverageWorld w = await RouteCoverageWorld.CreateAsync(f, token).ConfigureAwait(false);
                        List<OpenApiOperation> operations = await OperationsAsync(f, token).ConfigureAwait(false);
                        int denials = 0;
                        foreach (OpenApiOperation op in operations)
                        {
                            OperationScope scope = OperationScopeMap.Get(WrongTenantSweep.RequestTypeOf(f, op));
                            string[] roles = NonAdminCase(scope);
                            if (roles[0] == "anonymous") continue;
                            string path = RouteRequests.Concrete(op.Path, w.TenantId);
                            if (roles[0] == "open")
                            {
                                if (op.Method != "GET") continue;
                                using (HttpClient viewer = f.BearerClient(w.RoleTokens[RoleNames.Viewer]))
                                {
                                    HttpResponseMessage allowed = await viewer.SendAsync(RouteRequests.Create(op.Method, path, w.Password), token).ConfigureAwait(false);
                                    TestAssert.True(allowed.StatusCode != HttpStatusCode.Unauthorized && allowed.StatusCode != HttpStatusCode.Forbidden, op + " lets a viewer in: " + (int)allowed.StatusCode);
                                }

                                continue;
                            }

                            foreach (string role in roles)
                            {
                                using (HttpClient client = f.BearerClient(w.RoleTokens[role]))
                                {
                                    HttpResponseMessage denied = await client.SendAsync(RouteRequests.Create(op.Method, path, w.Password), token).ConfigureAwait(false);
                                    TestAssert.Equal(HttpStatusCode.Forbidden, denied.StatusCode, op + " as " + role + ": " + await denied.Content.ReadAsStringAsync(token).ConfigureAwait(false));
                                    denials++;
                                }
                            }
                        }

                        TestAssert.True(denials >= 60, "role denials checked (" + denials + ")");
                        await WrongTenantSweep.IntactAsync(f, w, token).ConfigureAwait(false);
                    }
                }),
                Cases.Async(_Suite, "CredentialSweep", "An API key credential is refused (403) on every session-only route and accepted on the others", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        RouteCoverageWorld w = await RouteCoverageWorld.CreateAsync(f, token).ConfigureAwait(false);
                        List<OpenApiOperation> operations = await OperationsAsync(f, token).ConfigureAwait(false);
                        int refused = 0;
                        using (HttpClient client = f.BearerClient(null))
                        {
                            client.DefaultRequestHeaders.Add(CredentialAuthenticator.AccessKeyHeader, w.CallerCredential.Credential.AccessKey);
                            client.DefaultRequestHeaders.Add(CredentialAuthenticator.SecretKeyHeader, w.CallerCredential.SecretKey);
                            foreach (OpenApiOperation op in operations)
                            {
                                OperationScope scope = OperationScopeMap.Get(WrongTenantSweep.RequestTypeOf(f, op));
                                if (scope.Access == OperationAccessEnum.Anonymous || !scope.SessionOnly) continue;
                                HttpResponseMessage response = await client.SendAsync(RouteRequests.Create(op.Method, RouteRequests.Concrete(op.Path, w.TenantId), w.Password), token).ConfigureAwait(false);
                                TestAssert.Equal(HttpStatusCode.Forbidden, response.StatusCode, op + " with a credential: " + await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
                                refused++;
                            }

                            TestAssert.True(refused >= 15, "session-only routes checked (" + refused + ")");
                            TestAssert.Equal(HttpStatusCode.OK, (await client.GetAsync("/v3.0/api/machines", token).ConfigureAwait(false)).StatusCode, "the credential works where sessions are not required");
                        }
                    }
                }),
                Cases.Async(_Suite, "WrongTenantSweep", "Lists leave out the other tenant, every probe naming its records is refused, and its records are intact afterwards", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        RouteCoverageWorld w = await RouteCoverageWorld.CreateAsync(f, token).ConfigureAwait(false);
                        List<OpenApiOperation> operations = await OperationsAsync(f, token).ConfigureAwait(false);
                        int lists = await WrongTenantSweep.ListsAsync(f, w, operations, token).ConfigureAwait(false);
                        int probes = await WrongTenantSweep.ProbesAsync(f, w, operations, token).ConfigureAwait(false);
                        TestAssert.True(lists >= 15 && probes >= 40, "lists checked (" + lists + ") and probes sent (" + probes + ")");
                        await WrongTenantSweep.IntactAsync(f, w, token).ConfigureAwait(false);
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        // The documented API routes; the document's own two routes (the JSON and the Swagger page) are not API routes.
        private static async Task<List<OpenApiOperation>> OperationsAsync(ServerFixture f, CancellationToken token)
        {
            using (HttpClient client = f.BearerClient(null))
            {
                List<OpenApiOperation> all = await OpenApiOperations.ReadAsync(client, token).ConfigureAwait(false);
                List<string> other = all.Where(o => !o.Path.StartsWith("/v3.0/", StringComparison.Ordinal)).Select(o => o.ToString()).OrderBy(s => s, StringComparer.Ordinal).ToList();
                TestAssert.Equal("GET /openapi.json,GET /swagger", String.Join(",", other), "the only documented routes outside /v3.0 are the document's own");
                return all.Where(o => o.Path.StartsWith("/v3.0/", StringComparison.Ordinal)).ToList();
            }
        }

        // The non-admin case of a route: "anonymous" for an anonymous route; "open" when every built-in tenant role may
        // call it; otherwise the tenant roles that must be refused (for a system route, the owner and the viewer).
        private static string[] NonAdminCase(OperationScope scope)
        {
            if (scope.Access == OperationAccessEnum.Anonymous) return new[] { "anonymous" };
            if (scope.Access == OperationAccessEnum.System) return new[] { RoleNames.Owner, RoleNames.Viewer };
            if (scope.Access == OperationAccessEnum.Authenticated || scope.Permission == null) return new[] { "open" };
            string[] lacking = BuiltInRoles.All.Where(r => r.Scope == "tenant" && !r.Allow.Contains(scope.Permission)).Select(r => r.Name).ToArray();
            return lacking.Length > 0 ? lacking : new[] { "open" };
        }

        #endregion
    }
}
