namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.Metrics;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Responses;
    using MuxCloud.Core.Settings;
    using MuxCloud.Core.Telemetry;
    using MuxCloud.Server.Services;
    using Touchstone.Core;

    /// <summary>
    /// Telemetry (P5.1): the instrument catalog, naming rules, low-cardinality labels with no identifiers or secrets, spans,
    /// and the collector's defaults. Measured in process with MeterListener and ActivityListener; nothing is exported.
    /// </summary>
    public static class TelemetrySuites
    {
        #region Private-Members

        private static readonly TimeSpan _Wait = TestWait.Timeout;
        private static readonly Regex _Clean = new Regex("^[A-Za-z0-9_.]{1,80}$", RegexOptions.CultureInvariant);

        private static readonly List<string> _Expected = new List<string>
        {
            "muxcloud_auth_requests_total", "muxcloud_authz_denials_total", "muxcloud_auth_events_total", "muxcloud_session_events_total",
            "muxcloud_machine_events_total", "muxcloud_rbac_mutations_total", "muxcloud_account_events_total", "muxcloud_audit_events_total",
            "muxcloud_tunnel_handshakes_total", "muxcloud_tunnel_handshake_duration_seconds", "muxcloud_tunnel_disconnects_total",
            "muxcloud_tunnel_connection_duration_seconds", "muxcloud_tunnel_heartbeat_evictions_total", "muxcloud_tunnel_frames_total",
            "muxcloud_tunnel_bytes_total", "muxcloud_tunnels_online", "muxcloud_relay_requests_total", "muxcloud_relay_duration_seconds",
            "muxcloud_relay_first_byte_seconds", "muxcloud_events_published_total", "muxcloud_events_delivered_total",
            "muxcloud_events_dropped_total", "muxcloud_event_subscribers", "muxcloud_push_sends_total", "muxcloud_push_messages_total",
            "muxcloud_push_send_duration_seconds", "muxcloud_email_sends_total", "muxcloud_email_send_duration_seconds",
            "muxcloud_db_operation_duration_seconds", "muxcloud_db_errors_total", "muxcloud_maintenance_runs_total",
            "muxcloud_maintenance_duration_seconds", "muxcloud_maintenance_pruned_total", "muxcloud_request_history_writes_total"
        };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Telemetry suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Telemetry()
        {
            const string suite = "Telemetry";
            return new TestSuiteDescriptor(suite, "Telemetry", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "InstrumentsExist", "Every domain has its instruments, named with the muxcloud_ prefix, counters in _total and histograms in seconds", () =>
                {
                    IReadOnlyDictionary<string, IReadOnlyList<string>> catalog = TelemetryCatalog.Instruments();
                    foreach (string name in _Expected) TestAssert.True(catalog.ContainsKey(name), name + " is in the catalog");
                    List<Instrument> published = new List<Instrument>();
                    using (MeterListener listener = new MeterListener())
                    {
                        listener.InstrumentPublished = (Instrument instrument, MeterListener l) =>
                        {
                            if (instrument.Meter.Name == MuxCloudTelemetry.Name) published.Add(instrument);
                        };
                        listener.Start();
                    }

                    foreach (string name in catalog.Keys) TestAssert.True(published.Any(i => i.Name == name), name + " is published on the MuxCloud meter");
                    foreach (Instrument instrument in published)
                    {
                        TestAssert.True(catalog.ContainsKey(instrument.Name), instrument.Name + " was created through the catalog");
                        TestAssert.True(instrument.Name.StartsWith("muxcloud_", StringComparison.Ordinal), instrument.Name + " prefix");
                        if (instrument is Histogram<double>) TestAssert.True(instrument.Name.EndsWith("_seconds", StringComparison.Ordinal) && instrument.Unit == "s", instrument.Name + " is a histogram in seconds");
                        if (instrument is Counter<long>) TestAssert.True(instrument.Name.EndsWith("_total", StringComparison.Ordinal), instrument.Name + " is a counter ending in _total");
                        TestAssert.True(!instrument.Name.EndsWith("_ms", StringComparison.Ordinal), instrument.Name + " is not in milliseconds");
                        foreach (string key in catalog[instrument.Name]) TestAssert.True(_Clean.IsMatch(key) && key != "id" && !key.EndsWith("_id", StringComparison.Ordinal) && !key.EndsWith("Id", StringComparison.Ordinal), instrument.Name + " label key " + key + " is not an identifier");
                    }
                }),
                Cases.Sync(suite, "LabelSanitizer", "Label values outside the vocabulary, identifiers, emails, URLs, and tokens become other", () =>
                {
                    TestAssert.Equal("machine.enroll", TelemetryLabels.Token("Machine.Enroll"), "vocabulary word");
                    TestAssert.Equal("mfa_required", TelemetryLabels.Token("mfa_required"), "a word that starts like a prefix");
                    TestAssert.Equal("other", TelemetryLabels.Token("usr_01JD0000000000000000000000"), "user id");
                    TestAssert.Equal("other", TelemetryLabels.Token("mca_0123456789abcdefghijklmnop"), "access token");
                    TestAssert.Equal("other", TelemetryLabels.Token("ada@example.com"), "email");
                    TestAssert.Equal("other", TelemetryLabels.Token("https://app.usemux.ai/m/x"), "URL");
                    TestAssert.Equal("other", TelemetryLabels.Token("studio mac"), "free text");
                    TestAssert.Equal("other", TelemetryLabels.Token(new string('a', 49)), "too long");
                    TestAssert.Equal("UserMethods.Read", TelemetryLabels.Name("UserMethods.Read"), "code name");
                    TestAssert.Equal("other", TelemetryLabels.Name("mch_01JD0000000000000000000000"), "machine id as a name");
                    TestAssert.Equal("4xx", TelemetryLabels.StatusClass(404), "status class");
                    TestAssert.Equal("UserMethods.Read", DatabaseMetrics.OperationName("/src/Database/Implementations/UserMethods.cs", "ReadAsync"), "db operation from caller");
                    TestAssert.Equal("heartbeat_timeout", TunnelMetrics.CloseReason(4408), "close reason");
                    TestAssert.Equal("other", TunnelMetrics.CloseReason(4999), "unknown close code");
                }),
                Cases.Async(suite, "FlowsEmitCleanLabels", "Signup, sign in, enrollment, tunnel, relay, events, and denials emit metrics and spans whose labels carry no identifiers, names, URLs, or secrets", async (CancellationToken token) =>
                {
                    ConcurrentQueue<string> measurements = new ConcurrentQueue<string>();
                    ConcurrentQueue<string> spans = new ConcurrentQueue<string>();
                    List<string> secrets = new List<string>();
                    using (MeterListener meters = Listen(measurements))
                    {
                        using (ActivityListener tracer = Trace(spans))
                        {
                            await RunFlowAsync(secrets, token).ConfigureAwait(false);
                            meters.RecordObservableInstruments();
                        }
                    }

                    IReadOnlyDictionary<string, IReadOnlyList<string>> catalog = TelemetryCatalog.Instruments();
                    HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string line in measurements)
                    {
                        string[] parts = line.Split('\t');
                        string name = parts[0];
                        seen.Add(name);
                        TestAssert.True(catalog.ContainsKey(name), name + " is a catalog instrument");
                        for (int i = 1; i < parts.Length; i++)
                        {
                            int eq = parts[i].IndexOf('=', StringComparison.Ordinal);
                            string key = parts[i].Substring(0, eq);
                            string value = parts[i].Substring(eq + 1);
                            TestAssert.True(catalog[name].Contains(key), name + " label " + key + " is allowed");
                            AssertClean(name + " " + key, value, secrets);
                        }
                    }

                    foreach (string name in new[] { "muxcloud_auth_requests_total", "muxcloud_auth_events_total", "muxcloud_machine_events_total", "muxcloud_authz_denials_total", "muxcloud_tunnel_handshakes_total", "muxcloud_tunnel_frames_total", "muxcloud_tunnel_disconnects_total", "muxcloud_relay_requests_total", "muxcloud_relay_first_byte_seconds", "muxcloud_events_published_total", "muxcloud_email_sends_total", "muxcloud_db_operation_duration_seconds", "muxcloud_tunnels_online", "muxcloud_event_subscribers" })
                    {
                        TestAssert.True(seen.Contains(name), name + " was recorded by the flow");
                    }

                    TestAssert.True(measurements.Any(m => m.StartsWith("muxcloud_relay_requests_total\t", StringComparison.Ordinal) && m.Contains("kind=sse", StringComparison.Ordinal)), "relay by kind: sse");
                    TestAssert.True(measurements.Any(m => m.StartsWith("muxcloud_relay_requests_total\t", StringComparison.Ordinal) && m.Contains("kind=rest", StringComparison.Ordinal) && m.Contains("status_class=2xx", StringComparison.Ordinal)), "relay by kind: rest");
                    TestAssert.True(measurements.Any(m => m.StartsWith("muxcloud_authz_denials_total\t", StringComparison.Ordinal) && m.Contains("reason=unauthenticated", StringComparison.Ordinal)), "denial reason");

                    List<string> names = spans.Select(s => s.Split('\t')[0]).Distinct().ToList();
                    foreach (string expected in new[] { "auth signup", "auth login", "machine enroll", "tunnel handshake", "relay rest", "relay sse", "email send" })
                    {
                        TestAssert.True(names.Contains(expected), "span " + expected);
                    }

                    TestAssert.True(names.Any(n => n.StartsWith("db ", StringComparison.Ordinal)), "database spans");
                    foreach (string line in spans)
                    {
                        string[] parts = line.Split('\t');
                        TestAssert.True(Regex.IsMatch(parts[0], "^[a-z]+ [A-Za-z0-9_.]+$"), "span name " + parts[0] + " is vocabulary");
                        AssertClean("span name", parts[0].Substring(parts[0].IndexOf(' ', StringComparison.Ordinal) + 1), secrets);
                        for (int i = 1; i < parts.Length; i++)
                        {
                            int eq = parts[i].IndexOf('=', StringComparison.Ordinal);
                            AssertClean(parts[0] + " tag " + parts[i].Substring(0, eq), parts[i].Substring(eq + 1), secrets);
                        }
                    }
                }),
                Cases.Sync(suite, "DashboardsMatchCatalog", "Every Grafana dashboard parses, uses the provisioned datasource UIDs, and queries only instruments that exist", () =>
                {
                    IReadOnlyDictionary<string, IReadOnlyList<string>> catalog = TelemetryCatalog.Instruments();
                    string[] files = Directory.GetFiles(RepositoryRoot.Combine("assets", "grafana"), "*.json");
                    TestAssert.True(files.Length >= 7, "a dashboard per domain");
                    Regex metric = new Regex(@"muxcloud_[a-z0-9_]+", RegexOptions.CultureInvariant);
                    HashSet<string> uids = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string file in files)
                    {
                        string text = File.ReadAllText(file);
                        using (JsonDocument doc = JsonDocument.Parse(text))
                        {
                            string uid = doc.RootElement.GetProperty("uid").GetString() ?? String.Empty;
                            TestAssert.True(uid.StartsWith("muxcloud-", StringComparison.Ordinal) && uids.Add(uid), Path.GetFileName(file) + " has a unique uid");
                        }

                        foreach (Match match in metric.Matches(text))
                        {
                            string name = Regex.Replace(match.Value, "_(bucket|count|sum)$", String.Empty);
                            TestAssert.True(catalog.ContainsKey(name), Path.GetFileName(file) + " queries " + name + ", which exists");
                        }

                        foreach (Match match in Regex.Matches(text, "\"uid\": \"([a-z]+)\"")) TestAssert.True(match.Groups[1].Value == "prometheus" || match.Groups[1].Value == "loki" || match.Groups[1].Value == "tempo", Path.GetFileName(file) + " datasource " + match.Groups[1].Value);
                    }

                    string datasources = RepositoryRoot.ReadText("docker/observability/grafana/provisioning/datasources/datasources.yaml");
                    foreach (string uid in new[] { "prometheus", "tempo", "loki" }) TestAssert.True(datasources.Contains("uid: " + uid, StringComparison.Ordinal), "datasource " + uid + " provisioned");
                    TestAssert.True(RepositoryRoot.ReadText("docker/observability/prometheus.yaml").Contains("muxcloud-server:9464", StringComparison.Ordinal), "Prometheus scrapes the internal endpoint");
                }),
                Cases.Sync(suite, "CollectorDefaults", "The collector exports nothing by default, rejects a malformed endpoint, reads its environment variables, and serves Prometheus only when asked", () =>
                {
                    using (TelemetryCollector off = TelemetryCollector.Start(new TelemetrySettings(), "node-1", null))
                    {
                        TestAssert.Equal(0, off.Exports.Count, "nothing exported by default");
                    }

                    List<string> errors = new List<string>();
                    using (TelemetryCollector bad = TelemetryCollector.Start(new TelemetrySettings { OtlpEndpoint = "not a url" }, "node-1", errors.Add))
                    {
                        TestAssert.Equal(0, bad.Exports.Count, "a malformed endpoint exports nothing");
                        TestAssert.True(errors.Count == 1 && errors[0].Contains("telemetry.otlpEndpoint", StringComparison.Ordinal), "and says why");
                    }

                    using (TelemetryCollector disabled = TelemetryCollector.Start(new TelemetrySettings { Enable = false, PrometheusEnable = true, PrometheusPort = ServerFixture.FreePort() }, "node-1", null))
                    {
                        TestAssert.Equal(0, disabled.Exports.Count, "the master switch wins");
                    }

                    TelemetrySettings defaults = new TelemetrySettings();
                    TestAssert.True(defaults.PrometheusHostname == "127.0.0.1" && defaults.PrometheusPort == 9464 && !defaults.PrometheusEnable, "scrape endpoint defaults to loopback and off");
                    TestAssert.Equal(65535, new TelemetrySettings { PrometheusPort = 70000 }.PrometheusPort, "port clamped");
                    TelemetrySettings fromEnv = new MuxCloudSettings().Telemetry;
                    MuxCloudSettings applied = new MuxCloudSettings();
                    SettingsLoader.ApplyEnvironment(applied, new System.Collections.Hashtable
                    {
                        { "MUXCLOUD_OTLP_ENDPOINT", "http://tempo:4317" },
                        { "MUXCLOUD_OTLP_TRACES_ONLY", "true" },
                        { "MUXCLOUD_PROMETHEUS_ENABLE", "true" },
                        { "MUXCLOUD_PROMETHEUS_HOSTNAME", "muxcloud-server" },
                        { "MUXCLOUD_PROMETHEUS_PORT", "9465" },
                        { "MUXCLOUD_LOKI_ENDPOINT", "http://loki:3100/otlp" }
                    });
                    TestAssert.True(applied.Telemetry.OtlpEndpoint == "http://tempo:4317" && applied.Telemetry.OtlpTracesOnly && applied.Telemetry.PrometheusEnable, "environment sets the exports");
                    TestAssert.True(applied.Telemetry.PrometheusHostname == "muxcloud-server" && applied.Telemetry.PrometheusPort == 9465 && applied.Telemetry.LokiEndpoint == "http://loki:3100/otlp", "environment sets the listener and Loki");
                    TestAssert.True(applied.EnvironmentOverrides.Contains("Telemetry.OtlpEndpoint") && applied.EnvironmentOverrides.Contains("Telemetry.LokiEndpoint"), "overrides recorded");
                    TestAssert.True(String.IsNullOrEmpty(fromEnv.OtlpEndpoint), "no endpoint by default");
                    using (TelemetryCollector scrape = TelemetryCollector.Start(new TelemetrySettings { PrometheusEnable = true, PrometheusPort = ServerFixture.FreePort() }, "node-1", null))
                    {
                        TestAssert.Equal("prometheus", String.Join(",", scrape.Exports), "only the scrape endpoint");
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static async Task RunFlowAsync(List<string> secrets, CancellationToken token)
        {
            await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
            {
                secrets.Add(TestSettings.AdminEmail);
                secrets.Add("grace@example.com");
                secrets.Add("telemetry-studio");
                await f.CreateVerifiedUserAsync("grace@example.com", "correct horse battery", token).ConfigureAwait(false);
                EnrollResponse enrolled = await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "telemetry-studio", token).ConfigureAwait(false);
                LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                secrets.Add(enrolled.MachineId);
                secrets.Add(enrolled.TenantId);
                secrets.Add(login.User.Id);
                secrets.Add(login.SessionId);
                secrets.Add(login.AccessToken ?? "missing-token");
                using (HttpClient anonymous = f.BearerClient(null))
                {
                    TestAssert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/v3.0/api/account", token).ConfigureAwait(false)).StatusCode, "denied");
                }

                using (HttpClient mobile = f.BearerClient(login.AccessToken))
                {
                    await using (WsClient events = new WsClient())
                    {
                        HttpResponseMessage ticket = await mobile.PostAsync("/v3.0/api/ws-tickets", null, token).ConfigureAwait(false);
                        string value = Uri.EscapeDataString((await ServerFixture.ReadAsync<WsTicketResponse>(ticket, token).ConfigureAwait(false)).Ticket);
                        await events.ConnectAsync(f.BaseUrl.Replace("http://", "ws://", StringComparison.Ordinal) + "/v3.0/events?ticket=" + value, null, null, token).ConfigureAwait(false);
                        TestAssert.True(await events.WaitForAsync("server.connected", _Wait).ConfigureAwait(false) != null, "events connected");
                        await using (FakeMachine machine = new FakeMachine(f.BaseUrl, enrolled.MachineId, enrolled.MachineSecret))
                        {
                            machine.Respond = (MuxCloud.Protocol.HttpRequestPayload r) => r.Path.EndsWith("/stream", StringComparison.Ordinal)
                                ? new FakeResponse { ContentType = "text/event-stream", Chunks = new List<string> { "data: \"a\"\n\n", "data: \"b\"\n\n" } }
                                : new FakeResponse { Chunks = new List<string> { "{\"secret\":\"conversation content\"}" } };
                            await machine.ConnectAsync(token).ConfigureAwait(false);
                            TestAssert.True(await machine.WaitWelcomeAsync(_Wait).ConfigureAwait(false), "welcomed");
                            TestAssert.True(await events.WaitForAsync("machine.online", _Wait).ConfigureAwait(false) != null, "online event");
                            HttpResponseMessage rest = await mobile.GetAsync("/m/" + enrolled.MachineId + "/v3.0/api/sessions", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, rest.StatusCode, "relayed");
                            HttpResponseMessage sse = await mobile.GetAsync("/m/" + enrolled.MachineId + "/v3.0/api/chat/stream", token).ConfigureAwait(false);
                            TestAssert.True((await sse.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("\"b\"", StringComparison.Ordinal), "streamed");
                        }

                        TestAssert.True(await events.WaitForAsync("machine.offline", _Wait).ConfigureAwait(false) != null, "offline event");
                    }
                }
            }
        }

        private static MeterListener Listen(ConcurrentQueue<string> into)
        {
            MeterListener listener = new MeterListener();
            listener.InstrumentPublished = (Instrument instrument, MeterListener l) =>
            {
                if (instrument.Meter.Name == MuxCloudTelemetry.Name) l.EnableMeasurementEvents(instrument);
            };
            listener.SetMeasurementEventCallback<long>((Instrument instrument, long value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state) => into.Enqueue(Format(instrument.Name, tags)));
            listener.SetMeasurementEventCallback<double>((Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags, object? state) => into.Enqueue(Format(instrument.Name, tags)));
            listener.Start();
            return listener;
        }

        private static ActivityListener Trace(ConcurrentQueue<string> into)
        {
            ActivityListener listener = new ActivityListener
            {
                ShouldListenTo = (ActivitySource source) => source.Name == MuxCloudTelemetry.Name,
                Sample = (ref ActivityCreationOptions<ActivityContext> options) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = (Activity activity) =>
                {
                    List<string> parts = new List<string> { activity.DisplayName };
                    foreach (KeyValuePair<string, object?> tag in activity.TagObjects) parts.Add(tag.Key + "=" + Convert.ToString(tag.Value, System.Globalization.CultureInfo.InvariantCulture));
                    into.Enqueue(String.Join("\t", parts));
                }
            };
            ActivitySource.AddActivityListener(listener);
            return listener;
        }

        private static string Format(string name, ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            List<string> parts = new List<string> { name };
            foreach (KeyValuePair<string, object?> tag in tags) parts.Add(tag.Key + "=" + Convert.ToString(tag.Value, System.Globalization.CultureInfo.InvariantCulture));
            return String.Join("\t", parts);
        }

        private static void AssertClean(string where, string value, List<string> secrets)
        {
            TestAssert.True(_Clean.IsMatch(value), where + " value " + value + " is a short vocabulary word");
            TestAssert.True(!TelemetryLabels.LooksLikeId(value.ToLowerInvariant()), where + " value " + value + " is not an identifier");
            foreach (string secret in secrets)
            {
                TestAssert.True(value.IndexOf(secret, StringComparison.OrdinalIgnoreCase) < 0, where + " value does not carry " + secret);
            }
        }

        #endregion
    }
}
