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
    using MuxCloud.Core.Responses;
    using MuxCloud.Protocol;
    using MuxCloud.Server.Tunnel;
    using Touchstone.Core;

    /// <summary>
    /// Tunnel protocol 3 (ENDPOINT_SYNC_PLAN.md P3.13): the protocol 3 handshake, the 4426 close with the update message for
    /// version 1 and 2 hellos and for the mux 2.x tunnel path, the relay's explicit capability list, capability
    /// intersection including opt-in capabilities, <see cref="MachineTunnel.Supports"/>, and the tenant fields of the welcome
    /// with the tenant-bound machine credential.
    /// </summary>
    public static class TunnelProtocolSuites
    {
        #region Private-Members

        private const string _Bob = "bob@example.com";
        private const string _Carol = "carol@example.com";
        private const string _Password = "tenant password 123";
        private static readonly TimeSpan _Wait = TestWait.Timeout;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Tunnel protocol suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor TunnelProtocol3()
        {
            const string suite = "TunnelProtocol";
            return new TestSuiteDescriptor(suite, "Tunnel protocol 3 and capabilities", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "RelayCapabilitiesExplicit", "The relay advertises Base, adding only opt-in names it has turned on", () =>
                {
                    TestAssert.Equal(String.Join(",", TunnelCapabilities.Base), String.Join(",", TunnelEndpoint.RelayCapabilities(null)), "no opt-ins");
                    TestAssert.Equal("http.relay,http.streaming,http.cancel,ws.relay,machine.status", String.Join(",", TunnelCapabilities.Base), "base list");
                    List<string> withSync = TunnelEndpoint.RelayCapabilities(new[] { "x.future", TunnelCapabilities.HttpRelay, TunnelCapabilities.EndpointSync });
                    TestAssert.Equal(String.Join(",", TunnelCapabilities.Base) + "," + TunnelCapabilities.EndpointSync, String.Join(",", withSync), "sync opt-in, unknown and base names ignored");
                    TestAssert.True(!TunnelCapabilities.Base.Contains(TunnelCapabilities.EndpointSync), "sync is not a base capability");
                    TestAssert.True(TunnelCapabilities.OptIn.Contains(TunnelCapabilities.EndpointSync), "sync is opt-in");
                    TestAssert.Equal(String.Join(",", TunnelCapabilities.Base.Concat(TunnelCapabilities.OptIn)), String.Join(",", TunnelCapabilities.All), "All is Base then OptIn");
                    TestAssert.True(TunnelCapabilities.IsKnown(TunnelCapabilities.EndpointSync), "sync known");
                    TestAssert.True(!TunnelCapabilities.IsKnown("x.future"), "unknown name");
                    TestAssert.True(!TunnelCapabilities.IsKnown(null), "null name");
                }),

                Cases.Sync(suite, "CapabilityIntersection-OptIn", "An opt-in capability is negotiated only when both sides advertise it", () =>
                {
                    List<string> relayOn = TunnelEndpoint.RelayCapabilities(new[] { TunnelCapabilities.EndpointSync });
                    List<string> relayOff = TunnelEndpoint.RelayCapabilities(null);
                    List<string> machineOn = new List<string>(TunnelCapabilities.Base) { TunnelCapabilities.EndpointSync };
                    List<string> machineOff = new List<string>(TunnelCapabilities.Base);
                    TestAssert.True(TunnelProtocol.IntersectCapabilities(relayOn, machineOn).Contains(TunnelCapabilities.EndpointSync), "both sides");
                    TestAssert.True(!TunnelProtocol.IntersectCapabilities(relayOff, machineOn).Contains(TunnelCapabilities.EndpointSync), "machine only");
                    TestAssert.True(!TunnelProtocol.IntersectCapabilities(relayOn, machineOff).Contains(TunnelCapabilities.EndpointSync), "server only");
                    TestAssert.Equal(String.Join(",", TunnelCapabilities.Base), String.Join(",", TunnelProtocol.IntersectCapabilities(relayOn, machineOff)), "base kept");
                }),

                Cases.Async(suite, "Handshake-Protocol3", "A protocol 3 hello is welcomed with protocol 3 and the relay's base capabilities, never an opt-in the server has off", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token, (TunnelHelloPayload h) => h.Capabilities = new List<string>(TunnelCapabilities.All) { "x.future" }).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            TestAssert.Equal(3, machine.Welcome!.ProtocolVersion, "protocol version");
                            TestAssert.Equal(String.Join(",", TunnelCapabilities.Base), String.Join(",", machine.Welcome.Capabilities), "negotiated set");
                            MachineTunnel? tunnel = f.Server.Registry.Get(enrolled.MachineId);
                            TestAssert.True(tunnel != null, "registered");
                            TestAssert.True(!tunnel!.Supports(TunnelCapabilities.EndpointSync), "sync not negotiated");
                            TestAssert.True(!tunnel.Supports("x.future"), "unknown not negotiated");
                        }
                    }
                }),

                Cases.Sync(suite, "WelcomeTenantFields", "The welcome carries tenantId and tenantName, and a welcome without them (a relay before 3.0.0) parses to empty strings", () =>
                {
                    string json = TunnelProtocol.Serialize(TunnelProtocol.CreateWelcome(new TunnelWelcomePayload { ConnectionId = "mcn_1", TenantId = "ten_1", TenantName = "Studio" }));
                    TestAssert.True(json.Contains("\"tenantId\":\"ten_1\"", StringComparison.Ordinal) && json.Contains("\"tenantName\":\"Studio\"", StringComparison.Ordinal), "camelCase tenant fields");
                    TunnelWelcomePayload back = TunnelProtocol.Deserialize(json).Welcome!;
                    TestAssert.True(back.TenantId == "ten_1" && back.TenantName == "Studio", "round trip");
                    TunnelWelcomePayload old = TunnelProtocol.Deserialize("{\"type\":\"tunnel.welcome\",\"welcome\":{\"connectionId\":\"mcn_1\",\"protocolVersion\":3}}").Welcome!;
                    TestAssert.True(old.TenantId.Length == 0 && old.TenantName.Length == 0, "absent fields are empty, never null");
                    TestAssert.True(new TunnelWelcomePayload { TenantId = null!, TenantName = null! }.TenantName.Length == 0, "null coerces to empty");
                }),

                Cases.Async(suite, "Handshake-TenantFields", "A machine enrolled into a team tenant is welcomed with that tenant's id and name", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        TenantDto team;
                        using (HttpClient b = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).AccessToken)) team = await TenancyFlows.CreateTeamAsync(b, "Studio", token).ConfigureAwait(false);
                        EnrollResponse enrolled = await f.EnrollAsync(_Bob, _Password, "studio", token, team.TenantId).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            TestAssert.True(machine.Welcome!.TenantId == team.TenantId && machine.Welcome.TenantName == "Studio", "tenant fields");
                        }
                    }
                }),

                Cases.Async(suite, "Handshake-MembershipBound", "The machine credential is bound to its tenant: once the enrolling member is removed the machine is closed with 4403", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync(_Carol, _Password, token).ConfigureAwait(false);
                        TenantDto team;
                        using (HttpClient h = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).AccessToken)) team = await TenancyFlows.CreateTeamAsync(h, "Studio", token).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token, team.TenantId).ConfigureAwait(false)).AccessToken))
                        {
                            LoginResponse carol = await TenancyFlows.JoinAsync(f, b, team.TenantId, _Carol, _Password, "member", token).ConfigureAwait(false);
                            EnrollResponse enrolled = await f.EnrollAsync(_Carol, _Password, "carol-box", token, team.TenantId).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync("/v3.0/api/tenants/" + team.TenantId + "/members/" + carol.User.Id, token).ConfigureAwait(false)).StatusCode, "member removed");
                            await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                            {
                                await machine.ConnectAsync(token).ConfigureAwait(false);
                                TestAssert.Equal((int?)TunnelCloseCodes.Revoked, await machine.WaitClosedAsync(_Wait, token).ConfigureAwait(false), "closed 4403");
                                TestAssert.True(machine.Welcome == null, "never welcomed");
                            }
                        }
                    }
                }),

                Cases.Async(suite, "Supports", "MachineTunnel.Supports consults the negotiated set: a machine advertising a subset gets only that subset", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token, (TunnelHelloPayload h) => h.Capabilities = new List<string> { TunnelCapabilities.WsRelay, TunnelCapabilities.HttpRelay }).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            TestAssert.Equal(TunnelCapabilities.HttpRelay + "," + TunnelCapabilities.WsRelay, String.Join(",", machine.Welcome!.Capabilities), "welcome intersection");
                            MachineTunnel tunnel = f.Server.Registry.Get(enrolled.MachineId)!;
                            TestAssert.True(tunnel.Supports(TunnelCapabilities.HttpRelay), "http.relay");
                            TestAssert.True(tunnel.Supports(TunnelCapabilities.WsRelay), "ws.relay");
                            TestAssert.True(!tunnel.Supports(TunnelCapabilities.HttpStreaming), "http.streaming");
                            TestAssert.True(!tunnel.Supports(TunnelCapabilities.MachineStatus), "machine.status");
                            TestAssert.True(!tunnel.Supports(null), "null");
                            TestAssert.True(!tunnel.Supports(String.Empty), "empty");
                            TestAssert.True(!tunnel.Supports("HTTP.RELAY"), "ordinal comparison");
                        }
                    }
                }),

                Cases.Async(suite, "FramesIgnoredWithoutCapability", "A machine.status frame from a tunnel that did not negotiate machine.status is ignored", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token, (TunnelHelloPayload h) => h.Capabilities = new List<string> { TunnelCapabilities.HttpRelay }).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            await machine.SendStatusAsync(new MachineStatusPayload { ActiveRuns = 5, AwaitingApproval = 2 }, token).ConfigureAwait(false);
                            await Task.Delay(500, token).ConfigureAwait(false);
                            Machine? record = await f.Server.Database.Machines.ReadAsync(enrolled.MachineId, token).ConfigureAwait(false);
                            TestAssert.Equal(0, record!.ActiveRuns, "status not applied");
                            TestAssert.Equal(0, record.AwaitingApproval, "approvals not applied");
                        }
                    }
                }),

                Cases.Async(suite, "Version1HelloClosed4426", "A version-1 hello (mux 2.x) is closed with 4426 and the update message", async (CancellationToken token) =>
                {
                    await AssertUpgradeCloseAsync(1, null, token).ConfigureAwait(false);
                }),

                Cases.Async(suite, "Version2HelloClosed4426", "A version-2 hello is closed with 4426 and the update message", async (CancellationToken token) =>
                {
                    await AssertUpgradeCloseAsync(2, null, token).ConfigureAwait(false);
                }),

                Cases.Async(suite, "LegacyPathClosed4426", "A connection to the mux 2.x tunnel path is closed with 4426 and the update message", async (CancellationToken token) =>
                {
                    await AssertUpgradeCloseAsync(1, TunnelEndpoint.LegacyPath, token).ConfigureAwait(false);
                }),

                Cases.Sync(suite, "UpdateMessage", "The 4426 reason names the mux version to install", () =>
                {
                    TestAssert.Equal("Update mux to 3.0 to reconnect to Mux Cloud", TunnelProtocol.UnsupportedVersionReason, "reason");
                    TestAssert.Equal("/v1.0" + "/tunnel", TunnelEndpoint.LegacyPath, "legacy path");
                })
            });
        }

        #endregion

        #region Private-Methods

        private static async Task AssertUpgradeCloseAsync(int protocolVersion, string? path, CancellationToken token)
        {
            await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
            {
                EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "legacy", token).ConfigureAwait(false);
                await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret) { TunnelPath = path })
                {
                    await machine.ConnectAsync(token, (TunnelHelloPayload h) => h.ProtocolVersion = protocolVersion).ConfigureAwait(false);
                    TestAssert.Equal((int?)TunnelCloseCodes.UnsupportedVersion, await machine.WaitClosedAsync(_Wait, token).ConfigureAwait(false), "close code");
                    TestAssert.Equal(TunnelProtocol.UnsupportedVersionReason, machine.CloseReason, "close reason");
                    TestAssert.True(machine.Welcome == null, "no welcome");
                    TestAssert.True(!f.Server.Registry.IsOnline(enrolled.MachineId), "not registered");
                }
            }
        }

        #endregion
    }
}
