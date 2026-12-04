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
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using Touchstone.Core;

    /// <summary>
    /// Tenant scoping (ENDPOINT_SYNC_PLAN.md P3.8): machine permissions (relay.own versus relay.any, manage.own versus
    /// manage), enrollment tenant resolution, events and relay scoped to the session's tenant, and cross-tenant negatives
    /// on every tenant, machine, and credential route.
    /// </summary>
    public static class TenancyScopeSuites
    {
        #region Private-Members

        private const string _Bob = "bob@example.com";
        private const string _Carol = "carol@example.com";
        private const string _Dave = "dave@example.com";
        private const string _Password = "tenant password 123";
        private static readonly TimeSpan _Wait = TestWait.Timeout;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Tenant scope suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor TenancyScope()
        {
            const string suite = "TenancyScope";
            return new TestSuiteDescriptor(suite, "Machines, events, and routes scoped to the session's tenant", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "MachinePermissions", "Members relay to and manage the machines they enrolled; owners relay to and manage every machine; viewers only read", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync(_Carol, _Password, token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync(_Dave, _Password, token).ConfigureAwait(false);
                        TenantDto team;
                        using (HttpClient h = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).AccessToken)) team = await TenancyFlows.CreateTeamAsync(h, "Studio", token).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token, team.TenantId).ConfigureAwait(false)).AccessToken))
                        {
                            LoginResponse carol = await TenancyFlows.JoinAsync(f, b, team.TenantId, _Carol, _Password, "member", token).ConfigureAwait(false);
                            LoginResponse dave = await TenancyFlows.JoinAsync(f, b, team.TenantId, _Dave, _Password, "viewer", token).ConfigureAwait(false);
                            using (HttpClient anon = f.BearerClient(null))
                            {
                                EnrollRequest ambiguous = new EnrollRequest { Email = _Carol, Password = _Password, MachineName = "x", Fingerprint = "fp-ambiguous-0001" };
                                HttpResponseMessage pick = await anon.PostAsync("/v3.0/api/machines/enroll", ServerFixture.Json(ambiguous), token).ConfigureAwait(false);
                                TestAssert.Equal(HttpStatusCode.Conflict, pick.StatusCode, "several tenants need a tenant");
                                TestAssert.True((await pick.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("TenantSelectionRequired", StringComparison.Ordinal), "TenantSelectionRequired");
                                EnrollRequest viewer = new EnrollRequest { Email = _Dave, Password = _Password, MachineName = "x", Fingerprint = "fp-viewer-00000001", TenantId = team.TenantId };
                                TestAssert.Equal(HttpStatusCode.Forbidden, (await anon.PostAsync("/v3.0/api/machines/enroll", ServerFixture.Json(viewer), token).ConfigureAwait(false)).StatusCode, "viewers cannot enroll");
                                EnrollRequest byName = new EnrollRequest { Email = _Carol, Password = _Password, MachineName = "named", Fingerprint = "fp-byname-00000001", TenantId = "Studio" };
                                TestAssert.Equal(HttpStatusCode.Created, (await anon.PostAsync("/v3.0/api/machines/enroll", ServerFixture.Json(byName), token).ConfigureAwait(false)).StatusCode, "tenant by name");
                            }

                            EnrollResponse mine = await f.EnrollAsync(_Carol, _Password, "carol-box", token, team.TenantId).ConfigureAwait(false);
                            EnrollResponse owners = await f.EnrollAsync(_Bob, _Password, "bob-box", token, team.TenantId).ConfigureAwait(false);
                            using (HttpClient c = f.BearerClient(carol.AccessToken))
                            using (HttpClient d = f.BearerClient(dave.AccessToken))
                            {
                                string list = await (await c.GetAsync("/v3.0/api/machines", token).ConfigureAwait(false)).Content.ReadAsStringAsync(token).ConfigureAwait(false);
                                TestAssert.True(list.Contains(mine.MachineId, StringComparison.Ordinal) && list.Contains(owners.MachineId, StringComparison.Ordinal), "tenant-wide list");
                                TestAssert.Equal(HttpStatusCode.ServiceUnavailable, (await c.GetAsync("/m/" + mine.MachineId + "/v3.0/api/health", token).ConfigureAwait(false)).StatusCode, "relay.own: own machine passes (offline)");
                                TestAssert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/m/" + owners.MachineId + "/v3.0/api/health", token).ConfigureAwait(false)).StatusCode, "relay.own: another member's machine refused");
                                TestAssert.Equal(HttpStatusCode.ServiceUnavailable, (await b.GetAsync("/m/" + mine.MachineId + "/v3.0/api/health", token).ConfigureAwait(false)).StatusCode, "relay.any: owner passes");
                                TestAssert.Equal(HttpStatusCode.Forbidden, (await d.GetAsync("/m/" + mine.MachineId + "/v3.0/api/health", token).ConfigureAwait(false)).StatusCode, "viewer cannot relay");
                                TestAssert.Equal(HttpStatusCode.OK, (await d.GetAsync("/v3.0/api/machines/" + mine.MachineId, token).ConfigureAwait(false)).StatusCode, "viewer reads");
                                TestAssert.Equal(HttpStatusCode.Forbidden, (await c.PutAsync("/v3.0/api/machines/" + owners.MachineId, ServerFixture.Json(new RenameRequest { Name = "mine now" }), token).ConfigureAwait(false)).StatusCode, "manage.own: another member's machine refused");
                                TestAssert.Equal(HttpStatusCode.OK, (await c.PutAsync("/v3.0/api/machines/" + mine.MachineId, ServerFixture.Json(new RenameRequest { Name = "carol laptop" }), token).ConfigureAwait(false)).StatusCode, "manage.own: own machine renamed");
                                TestAssert.Equal(HttpStatusCode.Forbidden, (await d.PostAsync("/v3.0/api/machines/" + mine.MachineId + "/revoke", null, token).ConfigureAwait(false)).StatusCode, "viewer cannot revoke");
                                TestAssert.Equal(HttpStatusCode.OK, (await b.PostAsync("/v3.0/api/machines/" + mine.MachineId + "/revoke", null, token).ConfigureAwait(false)).StatusCode, "manage: owner revokes any machine");
                            }
                        }
                    }
                }),
                Cases.Async(suite, "EventsScoped", "The events socket hears only the session tenant's machines", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        EnrollResponse other = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "admin-box", token).ConfigureAwait(false);
                        EnrollResponse own = await f.EnrollAsync(_Bob, _Password, "bob-box", token).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).AccessToken))
                        await using (WsClient events = new WsClient())
                        {
                            HttpResponseMessage ticket = await b.PostAsync("/v3.0/api/ws-tickets", null, token).ConfigureAwait(false);
                            string value = Uri.EscapeDataString((await ServerFixture.ReadAsync<WsTicketResponse>(ticket, token).ConfigureAwait(false)).Ticket);
                            await events.ConnectAsync(f.BaseUrl.Replace("http://", "ws://", StringComparison.Ordinal) + "/v3.0/events?ticket=" + value, null, null, token).ConfigureAwait(false);
                            TestAssert.True(await events.WaitForAsync("server.connected", _Wait, token).ConfigureAwait(false) != null, "connected");
                            await using (FakeMachine admins = new FakeMachine(f.BaseUrl, other.MachineId, other.MachineSecret))
                            await using (FakeMachine bobs = new FakeMachine(f.BaseUrl, own.MachineId, own.MachineSecret))
                            {
                                await admins.ConnectAsync(token).ConfigureAwait(false);
                                TestAssert.True(await admins.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "other tenant's machine online");
                                await bobs.ConnectAsync(token).ConfigureAwait(false);
                                TestAssert.True(await events.WaitForAsync(own.MachineId, _Wait, token).ConfigureAwait(false) != null, "own machine.online heard");
                                TestAssert.True(!events.Messages.Any(m => m.Contains(other.MachineId, StringComparison.Ordinal)), "the other tenant's machine is never heard");
                                TestAssert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/m/" + other.MachineId + "/v3.0/api/health", token).ConfigureAwait(false)).StatusCode, "relay to the other tenant's online machine is 404");
                            }
                        }
                    }
                }),
                Cases.Async(suite, "CrossTenantNegatives", "Every tenant route answers 404 for another tenant's id, and every machine and credential item route answers 404 for another tenant's item", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        EnrollResponse machine = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "admin-box", token).ConfigureAwait(false);
                        CredentialCreatedResponse credential;
                        using (HttpClient a = f.BearerClient(admin.AccessToken))
                        {
                            credential = await ServerFixture.ReadAsync<CredentialCreatedResponse>(await a.PostAsync("/v3.0/api/account/credentials", ServerFixture.Json(new CredentialCreateRequest { Name = "ci" }), token).ConfigureAwait(false), token).ConfigureAwait(false);
                        }

                        Dictionary<string, string> items = new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            { "/v3.0/api/tenants/{id}", admin.Tenant!.TenantId },
                            { "/v3.0/api/machines/{id}", machine.MachineId },
                            { "/v3.0/api/account/credentials/{id}", credential.Credential.Id }
                        };
                        int checkedRoutes = 0;
                        using (HttpClient b = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).AccessToken))
                        {
                            foreach (OperationScope scope in OperationScopeMap.All.Where(s => s.Path.StartsWith("/v3.0/api/", StringComparison.Ordinal)))
                            {
                                KeyValuePair<string, string> item = items.FirstOrDefault(p => scope.Path.StartsWith(p.Key, StringComparison.Ordinal));
                                if (item.Key == null) continue;
                                string path = scope.Path.Replace("{id}", item.Value, StringComparison.Ordinal).Replace("{userId}", "usr_x", StringComparison.Ordinal).Replace("{invitationId}", "inv_x", StringComparison.Ordinal);
                                HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(scope.Method), path);
                                if (scope.Method != "GET") request.Content = ServerFixture.Json(new { name = "x", password = _Password, role = "viewer", email = "x@example.com", userId = "usr_x" });
                                HttpResponseMessage response = await b.SendAsync(request, token).ConfigureAwait(false);
                                TestAssert.Equal(HttpStatusCode.NotFound, response.StatusCode, scope.Method + " " + scope.Path);
                                checkedRoutes++;
                            }

                            TestAssert.Equal(HttpStatusCode.NotFound, (await b.GetAsync("/m/" + machine.MachineId + "/v3.0/api/health", token).ConfigureAwait(false)).StatusCode, "relay");
                            TestAssert.True(checkedRoutes >= 19, "swept " + checkedRoutes + " routes");
                        }

                        TestAssert.True((await f.Server.Database.Machines.ReadAsync(machine.MachineId, token).ConfigureAwait(false))!.RevokedUtc == null, "nothing changed");
                        TestAssert.True((await f.Server.Database.Credentials.ReadAsync(credential.Credential.Id, token).ConfigureAwait(false))!.RevokedUtc == null, "credential intact");
                    }
                })
            });
        }

        #endregion
    }
}
