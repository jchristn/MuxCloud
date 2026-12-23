namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Protocol;
    using Touchstone.Core;

    /// <summary>
    /// End-to-end tunnel and relay suite against a real server: the tunnel handshake and lifecycle, the relay (REST, SSE,
    /// WebSocket), cancellation, isolation, machine sign-out, heartbeats, and account events.
    /// </summary>
    public static class TunnelSuites
    {
        #region Private-Members

        private static readonly TimeSpan _Wait = TestWait.Timeout;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Tunnel and relay suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Tunnel()
        {
            const string suite = "TunnelRelay";
            return new TestSuiteDescriptor(suite, "Tunnel and relay", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "HandshakeAndOnline", "An enrolled machine is welcomed, shows online, and the events socket hears about it", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient mobile = f.BearerClient(login.AccessToken))
                        {
                            await using (WsClient events = new WsClient())
                            {
                                await events.ConnectAsync(WsUrl(f, "/v3.0/events?ticket=" + await TicketAsync(mobile, token).ConfigureAwait(false)), null, null, token).ConfigureAwait(false);
                                TestAssert.True(await events.WaitForAsync("server.connected", _Wait, token).ConfigureAwait(false) != null, "events connected");
                                await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                                {
                                    await machine.ConnectAsync(token).ConfigureAwait(false);
                                    TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                                    TestAssert.Equal("studio", machine.Welcome!.MachineName, "welcome carries the cloud name");
                                    TestAssert.True(machine.Welcome.Capabilities.Contains(TunnelCapabilities.HttpStreaming), "capabilities");
                                    TestAssert.True(await events.WaitForAsync("machine.online", _Wait, token).ConfigureAwait(false) != null, "machine.online event");
                                    MachineDto dto = await ServerFixture.ReadAsync<MachineDto>(await mobile.GetAsync("/v3.0/api/machines/" + enrolled.MachineId, token).ConfigureAwait(false), token).ConfigureAwait(false);
                                    TestAssert.True(dto.Online && dto.MuxVersion == "2.0.0-test", "online with version");
                                    await machine.SendStatusAsync(new MachineStatusPayload { ActiveRuns = 2, AwaitingApproval = 1, RemoteToolApproval = false }, token).ConfigureAwait(false);
                                    TestAssert.True(await events.WaitForAsync("\"awaitingApproval\":1", _Wait, token).ConfigureAwait(false) != null, "machine.updated carries status");
                                }

                                TestAssert.True(await events.WaitForAsync("machine.offline", _Wait, token).ConfigureAwait(false) != null, "machine.offline event");
                            }
                        }
                    }
                }),
                Cases.Async(suite, "HandshakeFailures", "Bad first frame, wrong proof, skewed clock (retryable), replay, unknown and revoked machines are refused with their codes", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        TestAssert.Equal((int?)TunnelCloseCodes.BadHandshake, await RejectAsync(f, enrolled, token, null, "{\"type\":\"tunnel.ping\"}").ConfigureAwait(false), "non-hello first frame");
                        TestAssert.Equal((int?)TunnelCloseCodes.Unauthorized, await RejectAsync(f, new EnrollResponse { MachineId = enrolled.MachineId, MachineSecret = TunnelProof.CreateMachineSecret() }, token, null, null).ConfigureAwait(false), "wrong secret");
                        TestAssert.Equal((int?)TunnelCloseCodes.Unauthorized, await RejectAsync(f, new EnrollResponse { MachineId = "mch_unknown", MachineSecret = enrolled.MachineSecret }, token, null, null).ConfigureAwait(false), "unknown machine");
                        TestAssert.Equal((int?)TunnelCloseCodes.BadHandshake, await RejectAsync(f, enrolled, token, (TunnelHelloPayload h) =>
                        {
                            h.TimestampUtc = TunnelProof.FormatTimestamp(DateTime.UtcNow.AddMinutes(-10));
                            h.Proof = TunnelProof.ComputeProof(enrolled.MachineSecret, enrolled.MachineId, h.TimestampUtc, h.Nonce);
                        }, null).ConfigureAwait(false), "stale timestamp");
                        string ts = TunnelProof.FormatTimestamp(DateTime.UtcNow);
                        string nonce = TunnelProof.CreateNonce();
                        Action<TunnelHelloPayload> fixedNonce = (TunnelHelloPayload h) =>
                        {
                            h.TimestampUtc = ts;
                            h.Nonce = nonce;
                            h.Proof = TunnelProof.ComputeProof(enrolled.MachineSecret, enrolled.MachineId, ts, nonce);
                        };
                        await using (FakeMachine first = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await first.ConnectAsync(token, fixedNonce).ConfigureAwait(false);
                            TestAssert.True(await first.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "first use of the nonce works");
                        }

                        TestAssert.Equal((int?)TunnelCloseCodes.Unauthorized, await RejectAsync(f, enrolled, token, fixedNonce, null).ConfigureAwait(false), "replayed nonce");
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient mobile = f.BearerClient(login.AccessToken))
                        {
                            TestAssert.Equal(HttpStatusCode.OK, (await mobile.PostAsync("/v3.0/api/machines/" + enrolled.MachineId + "/revoke", null, token).ConfigureAwait(false)).StatusCode, "revoke");
                        }

                        TestAssert.Equal((int?)TunnelCloseCodes.Revoked, await RejectAsync(f, enrolled, token, null, null).ConfigureAwait(false), "revoked machine");
                    }
                }),
                Cases.Async(suite, "ReplacementKeepsNewest", "A second connection replaces the first with 4409 and the old cleanup never takes the machine offline", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        await using (FakeMachine a = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        await using (FakeMachine b = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await a.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await a.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "a welcomed");
                            b.Respond = (HttpRequestPayload r) => new FakeResponse { Chunks = new List<string> { "{\"from\":\"b\"}" } };
                            await b.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await b.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "b welcomed");
                            TestAssert.Equal((int?)TunnelCloseCodes.Replaced, await a.WaitClosedAsync(_Wait, token).ConfigureAwait(false), "a replaced");
                            await Task.Delay(500, token).ConfigureAwait(false);
                            TestAssert.True(f.Server.Registry.IsOnline(enrolled.MachineId), "still online after a's cleanup");
                            using (HttpClient mobile = f.BearerClient(login.AccessToken))
                            {
                                string body = await (await mobile.GetAsync("/m/" + enrolled.MachineId + "/v3.0/api/sessions", token).ConfigureAwait(false)).Content.ReadAsStringAsync(token).ConfigureAwait(false);
                                TestAssert.Equal("{\"from\":\"b\"}", body, "relay reaches b");
                            }
                        }
                    }
                }),
                Cases.Async(suite, "RelayRest", "Relayed REST passes method, path, query, and body, filters cloud headers, and returns the machine's response", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            machine.Respond = (HttpRequestPayload r) => new FakeResponse
                            {
                                StatusCode = 201,
                                Headers = new Dictionary<string, string> { { "X-Mux-Thing", "1" }, { "Set-Cookie", "machine=1" } },
                                Chunks = new List<string> { "{\"echo\":\"", Encoding.UTF8.GetString(Convert.FromBase64String(r.BodyBase64)), "\"}" }
                            };
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            using (HttpClient mobile = f.BearerClient(login.AccessToken))
                            {
                                HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Put, "/m/" + enrolled.MachineId + "/v3.0/api/sessions?x=1&y=two") { Content = new StringContent("hello", Encoding.UTF8, "text/plain") };
                                request.Headers.Add("X-Client-Header", "kept");
                                HttpResponseMessage response = await mobile.SendAsync(request, token).ConfigureAwait(false);
                                TestAssert.Equal(HttpStatusCode.Created, response.StatusCode, "machine status");
                                TestAssert.Equal("{\"echo\":\"hello\"}", await response.Content.ReadAsStringAsync(token).ConfigureAwait(false), "machine body");
                                TestAssert.True(response.Headers.Contains("X-Mux-Thing") && !response.Headers.Contains("Set-Cookie"), "response headers filtered");
                            }

                            HttpRequestPayload seen = machine.Requests.Single();
                            TestAssert.Equal("PUT", seen.Method, "method");
                            TestAssert.Equal("/v3.0/api/sessions", seen.Path, "machine-local path");
                            TestAssert.Equal("x=1&y=two", seen.Query, "query");
                            TestAssert.True(seen.Headers.ContainsKey("X-Client-Header") && !seen.Headers.ContainsKey("Authorization") && !seen.Headers.ContainsKey("Cookie"), "cloud credentials never reach the machine");
                        }
                    }
                }),
                Cases.Async(suite, "RelaySseStreams", "Server-sent events arrive at the client as the machine produces them", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            machine.Respond = (HttpRequestPayload r) => new FakeResponse { ContentType = "text/event-stream", ChunkDelayMs = 400, Chunks = new List<string> { "event: token\ndata: \"a\"\n\n", "event: token\ndata: \"b\"\n\n", "event: done\ndata: {}\n\n" } };
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            using (HttpClient mobile = f.BearerClient(login.AccessToken))
                            {
                                HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "/m/" + enrolled.MachineId + "/v3.0/api/chat/stream") { Content = ServerFixture.Json(new { messages = new[] { "hi" } }) };
                                Stopwatch watch = Stopwatch.StartNew();
                                HttpResponseMessage response = await mobile.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
                                TestAssert.True(response.Content.Headers.ContentType?.MediaType == "text/event-stream", "event stream content type");
                                Stream stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                                byte[] buffer = new byte[4096];
                                List<long> arrivals = new List<long>();
                                StringBuilder all = new StringBuilder();
                                int n;
                                while ((n = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
                                {
                                    arrivals.Add(watch.ElapsedMilliseconds);
                                    all.Append(Encoding.UTF8.GetString(buffer, 0, n));
                                }

                                TestAssert.True(all.ToString().Contains("event: done", StringComparison.Ordinal), "full stream");
                                TestAssert.True(arrivals.Count >= 2, "arrived in more than one piece: " + arrivals.Count);
                                TestAssert.True(arrivals.Last() - arrivals.First() >= 500, "pieces spread over time: " + String.Join(",", arrivals));
                            }
                        }
                    }
                }),
                Cases.Async(suite, "RelayWebSocket", "A relayed WebSocket carries frames both ways", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            using (HttpClient mobile = f.BearerClient(login.AccessToken))
                            {
                                await using (WsClient client = new WsClient())
                                {
                                    await client.ConnectAsync(WsUrl(f, "/m/" + enrolled.MachineId + "/v3.0/ws?ticket=" + await TicketAsync(mobile, token).ConfigureAwait(false)), null, null, token).ConfigureAwait(false);
                                    await TestWait.UntilAsync(() => machine.OpenedChannels.Count > 0, token).ConfigureAwait(false);
                                    await Task.Delay(200, token).ConfigureAwait(false);
                                    await client.SendAsync("{\"action\":\"subscribe\",\"all\":true}").ConfigureAwait(false);
                                    TestAssert.True(await client.WaitForAsync("echo:{\"action\":\"subscribe\"", _Wait, token).ConfigureAwait(false) != null, "client to machine and back");
                                    machine.OpenedChannels.TryPeek(out string? channelId);
                                    await machine.PushAsync(channelId!, "{\"eventType\":\"sessions_changed\"}", token).ConfigureAwait(false);
                                    TestAssert.True(await client.WaitForAsync("sessions_changed", _Wait, token).ConfigureAwait(false) != null, "machine push reaches client");
                                }
                            }
                        }
                    }
                }),
                Cases.Async(suite, "RelayWebSocketMachineTicket", "A signed-in browser stays connected when the URL carries the machine's own ticket, and that ticket alone is refused", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        string cookie = Constants.SessionCookieName + "=" + login.AccessToken;
                        string url = WsUrl(f, "/m/" + enrolled.MachineId + "/v3.0/ws?ticket=issued-by-the-machine");
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            await using (WsClient browser = new WsClient())
                            {
                                await browser.ConnectAsync(url, f.BaseUrl, cookie, token).ConfigureAwait(false);
                                TestAssert.True(await TestWait.UntilAsync(() => machine.OpenedChannels.Count > 0, token).ConfigureAwait(false), "the session cookie opens the channel");
                                await Task.Delay(200, token).ConfigureAwait(false);
                                await browser.SendAsync("{\"action\":\"subscribe\",\"all\":true}", token).ConfigureAwait(false);
                                TestAssert.True(await browser.WaitForAsync("echo:{\"action\":\"subscribe\"", _Wait, token).ConfigureAwait(false) != null, "browser to machine and back");
                            }

                            int opened = machine.OpenedChannels.Count;
                            TestAssert.Equal<int?>(4401, await RefusedAsync(url, f.BaseUrl, null, token).ConfigureAwait(false), "no cookie");
                            TestAssert.Equal<int?>(4401, await RefusedAsync(url, "https://evil.example", cookie, token).ConfigureAwait(false), "foreign origin");
                            TestAssert.Equal<int?>(4401, await RefusedAsync(WsUrl(f, "/v3.0/events?ticket=issued-by-the-machine"), f.BaseUrl, cookie, token).ConfigureAwait(false), "the events socket takes only Mux Cloud tickets");
                            TestAssert.Equal(opened, machine.OpenedChannels.Count, "refused sockets never reach the machine");
                        }
                    }
                }),
                Cases.Async(suite, "CancelAndTimeout", "A client that leaves cancels the machine request, and a silent machine yields 504", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token, (MuxCloud.Core.Settings.MuxCloudSettings s) => s.Tunnel.FirstByteTimeoutSeconds = 2).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            machine.Respond = (HttpRequestPayload r) => r.Path.EndsWith("/silent", StringComparison.Ordinal)
                                ? new FakeResponse { NeverRespond = true }
                                : new FakeResponse { ContentType = "text/event-stream", ChunkDelayMs = 300, Chunks = Enumerable.Range(0, 50).Select(i => "data: " + i + "\n\n").ToList() };
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            using (HttpClient mobile = f.BearerClient(login.AccessToken))
                            {
                                HttpResponseMessage silent = await mobile.GetAsync("/m/" + enrolled.MachineId + "/v3.0/api/silent", token).ConfigureAwait(false);
                                TestAssert.Equal(HttpStatusCode.GatewayTimeout, silent.StatusCode, "504 when the machine never starts");
                                await TestWait.UntilAsync(() => machine.Cancelled.Count >= 1, token).ConfigureAwait(false);
                                int before = machine.Cancelled.Count;
                                HttpResponseMessage streaming = await mobile.GetAsync("/m/" + enrolled.MachineId + "/v3.0/api/chat/stream", HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
                                Stream stream = await streaming.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
                                byte[] buffer = new byte[256];
                                await stream.ReadAsync(buffer, token).ConfigureAwait(false);
                                streaming.Dispose();
                            }

                            TestAssert.True(await TestWait.UntilAsync(() => machine.Cancelled.Count >= 2, token).ConfigureAwait(false), "client disconnect sends http.cancel");
                        }
                    }
                }),
                Cases.Async(suite, "IsolationAndOffline", "Another account's machine is 404, an offline machine is 503", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync("eve@example.com", "eve password 123", token).ConfigureAwait(false);
                        LoginResponse eve = await f.MobileLoginAsync("eve@example.com", "eve password 123", token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            using (HttpClient e = f.BearerClient(eve.AccessToken))
                            {
                                TestAssert.Equal(HttpStatusCode.NotFound, (await e.GetAsync("/m/" + enrolled.MachineId + "/v3.0/api/sessions", token).ConfigureAwait(false)).StatusCode, "other account sees 404");
                                TestAssert.Equal(HttpStatusCode.NotFound, (await e.GetAsync("/v3.0/api/machines/" + enrolled.MachineId, token).ConfigureAwait(false)).StatusCode, "other account cannot read the machine");
                            }

                            TestAssert.True(machine.Requests.IsEmpty, "nothing reached the machine");
                        }

                        await TestWait.UntilAsync(() => !f.Server.Registry.IsOnline(enrolled.MachineId), token).ConfigureAwait(false);
                        using (HttpClient a = f.BearerClient(admin.AccessToken))
                        {
                            HttpResponseMessage offline = await a.GetAsync("/m/" + enrolled.MachineId + "/v3.0/api/sessions", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.ServiceUnavailable, offline.StatusCode, "offline is 503");
                            TestAssert.True((await offline.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("MachineOffline", StringComparison.Ordinal), "MachineOffline code");
                        }
                    }
                }),
                Cases.Async(suite, "RevokeClosesTunnel", "Revoking a machine closes its live tunnel with 4403", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            using (HttpClient a = f.BearerClient(admin.AccessToken))
                            {
                                await a.PostAsync("/v3.0/api/machines/" + enrolled.MachineId + "/revoke", null, token).ConfigureAwait(false);
                            }

                            TestAssert.Equal((int?)TunnelCloseCodes.Revoked, await machine.WaitClosedAsync(_Wait, token).ConfigureAwait(false), "closed 4403");
                        }
                    }
                }),
                Cases.Async(suite, "MachineSignOut", "A machine signs itself out with a sign-out proof: bad proofs are 401, a good one revokes and closes the tunnel", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            using (HttpClient anon = f.BearerClient(null))
                            {
                                MachineSignOutRequest wrongSecret = MachineSignOutRequest.Create(enrolled.MachineId, "mcs_not-the-secret", DateTime.UtcNow);
                                TestAssert.Equal(HttpStatusCode.Unauthorized, (await PostSignOutAsync(anon, wrongSecret, token).ConfigureAwait(false)).StatusCode, "wrong secret");
                                MachineSignOutRequest stale = MachineSignOutRequest.Create(enrolled.MachineId, enrolled.MachineSecret, DateTime.UtcNow.AddMinutes(-10));
                                TestAssert.Equal(HttpStatusCode.Unauthorized, (await PostSignOutAsync(anon, stale, token).ConfigureAwait(false)).StatusCode, "stale timestamp");
                                MachineSignOutRequest tunnelProof = MachineSignOutRequest.Create(enrolled.MachineId, enrolled.MachineSecret, DateTime.UtcNow);
                                tunnelProof.Proof = TunnelProof.ComputeProof(enrolled.MachineSecret, enrolled.MachineId, tunnelProof.TimestampUtc, tunnelProof.Nonce);
                                TestAssert.Equal(HttpStatusCode.Unauthorized, (await PostSignOutAsync(anon, tunnelProof, token).ConfigureAwait(false)).StatusCode, "a handshake proof is not a sign-out proof");
                                MachineSignOutRequest unknown = MachineSignOutRequest.Create("mch_unknown", enrolled.MachineSecret, DateTime.UtcNow);
                                TestAssert.Equal(HttpStatusCode.Unauthorized, (await PostSignOutAsync(anon, unknown, token).ConfigureAwait(false)).StatusCode, "unknown machine");
                                TestAssert.True(f.Server.Registry.IsOnline(enrolled.MachineId), "still online after bad requests");

                                MachineSignOutRequest good = MachineSignOutRequest.Create(enrolled.MachineId, enrolled.MachineSecret, DateTime.UtcNow);
                                TestAssert.Equal(HttpStatusCode.NoContent, (await PostSignOutAsync(anon, good, token).ConfigureAwait(false)).StatusCode, "signed out");
                                TestAssert.Equal((int?)TunnelCloseCodes.Revoked, await machine.WaitClosedAsync(_Wait, token).ConfigureAwait(false), "tunnel closed 4403");
                                Machine? stored = await f.Server.Database.Machines.ReadAsync(enrolled.MachineId, token).ConfigureAwait(false);
                                TestAssert.True(stored != null && stored.RevokedUtc != null, "revoked in the database");
                                TestAssert.Equal(HttpStatusCode.Unauthorized, (await PostSignOutAsync(anon, MachineSignOutRequest.Create(enrolled.MachineId, enrolled.MachineSecret, DateTime.UtcNow), token).ConfigureAwait(false)).StatusCode, "second sign-out is refused");
                            }
                        }

                        Machine signedOut = (await f.Server.Database.Machines.ReadAsync(enrolled.MachineId, token).ConfigureAwait(false))!;
                        EnrollRequest reenroll = new EnrollRequest { Email = TestSettings.AdminEmail, Password = TestSettings.AdminPassword, MachineName = "studio", Fingerprint = signedOut.Fingerprint };
                        EnrollResult again = await f.Server.Machines.EnrollAsync(reenroll, "198.51.100.1", token).ConfigureAwait(false);
                        TestAssert.Equal(enrolled.MachineId, again.Machine.Id, "signing in again restores the same machine");
                        Machine? restored = await f.Server.Database.Machines.ReadAsync(again.Machine.Id, token).ConfigureAwait(false);
                        TestAssert.True(restored != null && restored.RevokedUtc == null, "no longer revoked");
                    }
                }),
                Cases.Async(suite, "HeartbeatEviction", "A machine that stops answering pings is evicted with 4408", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token, (MuxCloud.Core.Settings.MuxCloudSettings s) => { s.Tunnel.HeartbeatSeconds = 5; s.Tunnel.MissedHeartbeats = 1; }).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret) { AnswerPings = false })
                        {
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            TestAssert.Equal((int?)TunnelCloseCodes.HeartbeatTimeout, await machine.WaitClosedAsync(TimeSpan.FromSeconds(20), token).ConfigureAwait(false), "evicted");
                            TestAssert.True(await TestWait.UntilAsync(() => !f.Server.Registry.IsOnline(enrolled.MachineId), token).ConfigureAwait(false), "offline after eviction");
                        }
                    }
                }),
                Cases.Async(suite, "RelayHistoryHasNoBodies", "Request history records relay traffic by template without bodies", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            machine.Respond = (HttpRequestPayload r) => new FakeResponse { Chunks = new List<string> { "{\"secret\":\"conversation text\"}" } };
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait, token).ConfigureAwait(false), "welcomed");
                            using (HttpClient a = f.BearerClient(admin.AccessToken))
                            {
                                await a.PostAsync("/m/" + enrolled.MachineId + "/v3.0/api/chat", ServerFixture.Json(new { prompt = "private prompt" }), token).ConfigureAwait(false);
                                await Task.Delay(400, token).ConfigureAwait(false);
                                PagedResult<RequestHistoryEntry> page = await ServerFixture.ReadAsync<PagedResult<RequestHistoryEntry>>(await a.GetAsync("/v3.0/api/request-history?pathContains=/m/", token).ConfigureAwait(false), token).ConfigureAwait(false);
                                RequestHistoryEntry entry = page.Items.First(i => i.IsRelay);
                                RequestHistoryEntry detail = await ServerFixture.ReadAsync<RequestHistoryEntry>(await a.GetAsync("/v3.0/api/request-history/" + entry.Id, token).ConfigureAwait(false), token).ConfigureAwait(false);
                                TestAssert.Equal("/m/{machineId}/*", detail.Path, "path is a template");
                                TestAssert.True(detail.RequestBody.Length == 0 && detail.ResponseBody.Length == 0 && detail.RequestHeaders.Count == 0 && detail.ResponseHeaders.Count == 0, "no bodies or headers");
                                TestAssert.True(detail.ResponseBytes > 0, "sizes recorded");
                            }
                        }
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static Task<HttpResponseMessage> PostSignOutAsync(HttpClient client, MachineSignOutRequest request, CancellationToken token)
        {
            StringContent body = new StringContent(TunnelProtocol.SerializeSignOut(request), Encoding.UTF8, "application/json");
            return client.PostAsync(TunnelProtocol.SignOutPath, body, token);
        }

        private static string WsUrl(ServerFixture f, string path)
        {
            return f.BaseUrl.Replace("http://", "ws://", StringComparison.Ordinal) + path;
        }

        private static async Task<string> TicketAsync(HttpClient mobile, CancellationToken token)
        {
            HttpResponseMessage response = await mobile.PostAsync("/v3.0/api/ws-tickets", null, token).ConfigureAwait(false);
            return Uri.EscapeDataString((await ServerFixture.ReadAsync<WsTicketResponse>(response, token).ConfigureAwait(false)).Ticket);
        }

        private static async Task<int?> RefusedAsync(string url, string origin, string? cookie, CancellationToken token)
        {
            await using (WsClient client = new WsClient())
            {
                await client.ConnectAsync(url, origin, cookie, token).ConfigureAwait(false);
                return await client.WaitClosedAsync(_Wait, token).ConfigureAwait(false);
            }
        }

        private static async Task<int?> RejectAsync(ServerFixture f, EnrollResponse enrolled, CancellationToken token, Action<TunnelHelloPayload>? mutate, string? firstFrame)
        {
            await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
            {
                await machine.ConnectAsync(token, mutate, firstFrame).ConfigureAwait(false);
                return await machine.WaitClosedAsync(_Wait, token).ConfigureAwait(false);
            }
        }

        #endregion
    }
}
