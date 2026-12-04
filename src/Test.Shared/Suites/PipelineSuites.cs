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
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Server.Http;
    using MuxCloud.Server.Routes;
    using Touchstone.Core;

    /// <summary>
    /// The request pipeline (P3.5), client versions (P3.12), and the 426 answer to 2.x clients (D27).
    /// </summary>
    public static class PipelineSuites
    {
        #region Public-Methods

        /// <summary>
        /// Request pipeline suite: anonymous rejection on every post-authentication route, request identifiers, and the
        /// error contract.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor RoutePipeline()
        {
            const string suite = "RoutePipeline";
            return new TestSuiteDescriptor(suite, "Request pipeline and error contract", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "AnonymousRejected", "Every post-authentication route answers an anonymous caller with 401 and the error contract", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        List<RouteEntry> routes = f.Server.Routes.All.Where(r => r.Authenticated).ToList();
                        TestAssert.True(routes.Count >= 30, "the route table lists the authenticated routes (" + routes.Count + ")");
                        using (HttpClient client = f.BearerClient(null))
                        {
                            foreach (RouteEntry route in routes)
                            {
                                string path = Concrete(route.Path);
                                HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(route.Method.ToString()), path);
                                if (route.Method.ToString() != "GET" && route.Method.ToString() != "DELETE") request.Content = ServerFixture.Json(new { });
                                HttpResponseMessage response = await client.SendAsync(request, token).ConfigureAwait(false);
                                string what = route.Method + " " + route.Path;
                                TestAssert.Equal(HttpStatusCode.Unauthorized, response.StatusCode, what);
                                JsonElement body = await BodyAsync(response, token).ConfigureAwait(false);
                                TestAssert.Equal("Unauthorized", Text(body, "code"), what + " code");
                                TestAssert.Equal(Header(response, "X-Request-Id"), Text(body, "requestId"), what + " requestId matches the header");
                            }
                        }

                        using (HttpClient bogus = f.BearerClient("mca_bogus"))
                        {
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await bogus.GetAsync("/v3.0/api/machines", token).ConfigureAwait(false)).StatusCode, "an invalid bearer is anonymous");
                        }
                    }
                }),
                Cases.Async(suite, "AnonymousDenialAudited", "The hook's anonymous rejection is audited once, with the route template and request id", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        using (HttpClient client = f.BearerClient(null))
                        {
                            HttpResponseMessage response = await client.GetAsync("/v3.0/api/machines/mch_nothing", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Unauthorized, response.StatusCode, "anonymous refused");
                            string requestId = Header(response, "X-Request-Id");
                            PagedResult<AuditRecord> rows = await f.Server.Database.Audit.EnumerateAsync(new AuditFilter { EventType = "authorization.denied" }, new ListQuery(), token).ConfigureAwait(false);
                            TestAssert.Equal(1L, rows.TotalCount, "one denial record");
                            AuditRecord record = rows.Items[0];
                            TestAssert.Equal(requestId, record.RequestId, "request id recorded");
                            TestAssert.Equal("/v3.0/api/machines/{id}", record.RequestType, "route template recorded");
                            TestAssert.Equal("authenticated", record.RequiredPermission, "required permission");
                            TestAssert.Equal(401, record.StatusCode, "status");
                        }
                    }
                }),
                Cases.Async(suite, "RequestIds", "Every response carries X-Request-Id; X-Correlation-Id is echoed when valid", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        using (HttpClient client = f.BearerClient(null))
                        {
                            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                            foreach (string path in new[] { "/v3.0/api/health", "/v3.0/api/nothing", "/v3.0/api/machines", "/", "/openapi.json" })
                            {
                                HttpResponseMessage response = await client.GetAsync(path, token).ConfigureAwait(false);
                                string id = Header(response, "X-Request-Id");
                                TestAssert.True(id.StartsWith("req_", StringComparison.Ordinal), path + " X-Request-Id: " + id);
                                TestAssert.True(seen.Add(id), path + " request ids are unique");
                                TestAssert.Equal(id, Header(response, "X-Correlation-Id"), path + " correlation defaults to the request id");
                            }

                            HttpRequestMessage correlated = new HttpRequestMessage(HttpMethod.Get, "/v3.0/api/health");
                            correlated.Headers.Add("X-Correlation-Id", "trace.abc-123");
                            TestAssert.Equal("trace.abc-123", Header(await client.SendAsync(correlated, token).ConfigureAwait(false), "X-Correlation-Id"), "valid correlation echoed");
                            HttpRequestMessage hostile = new HttpRequestMessage(HttpMethod.Get, "/v3.0/api/health");
                            hostile.Headers.TryAddWithoutValidation("X-Correlation-Id", "bad value <script>");
                            HttpResponseMessage replaced = await client.SendAsync(hostile, token).ConfigureAwait(false);
                            TestAssert.Equal(Header(replaced, "X-Request-Id"), Header(replaced, "X-Correlation-Id"), "invalid correlation replaced by the request id");
                        }
                    }
                }),
                Cases.Sync(suite, "CorrelationAndTrace", "Correlation id validation and W3C trace id extraction", () =>
                {
                    TestAssert.Equal("abc-1.2_3:x", RequestContextFactory.CorrelationId(" abc-1.2_3:x "), "valid id trimmed");
                    TestAssert.Equal<string?>(null, RequestContextFactory.CorrelationId(new string('a', 129)), "too long");
                    TestAssert.Equal<string?>(null, RequestContextFactory.CorrelationId("a b"), "space refused");
                    TestAssert.Equal("4bf92f3577b34da6a3ce929d0e0e4736", RequestContextFactory.TraceId("00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"), "traceparent adopted");
                    string random = RequestContextFactory.TraceId("garbage");
                    TestAssert.True(random.Length == 32 && random != RequestContextFactory.TraceId(null), "random trace ids otherwise");
                }),
                Cases.Async(suite, "ErrorContract", "Validation, denial, and rate-limit errors carry code, requestId, field detail, denial fields, and retry guidance", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        using (HttpClient client = f.BearerClient(null))
                        {
                            HttpResponseMessage invalid = await client.PostAsync("/v3.0/api/auth/signup", ServerFixture.Json(new SignupRequest { Email = "a@b.co", Password = "short", AcceptTerms = true }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode, "short password");
                            JsonElement body = await BodyAsync(invalid, token).ConfigureAwait(false);
                            TestAssert.Equal("BadRequest", Text(body, "code"), "code");
                            TestAssert.Equal("password", Text(body, "field"), "field");
                            TestAssert.Equal("TooShort", Text(body, "detailCode"), "detailCode");
                            TestAssert.True(body.GetProperty("args").GetProperty("min").GetString() == f.Settings.Auth.MinimumPasswordLength.ToString(System.Globalization.CultureInfo.InvariantCulture), "args.min");
                            TestAssert.Equal("password", body.GetProperty("errors")[0].GetProperty("field").GetString(), "errors[0].field");
                            TestAssert.True(!body.TryGetProperty("error", out JsonElement _), "the 2.x error key is gone");
                            TestAssert.Equal(Header(invalid, "X-Request-Id"), Text(body, "requestId"), "requestId");

                            HttpResponseMessage badJson = await client.PostAsync("/v3.0/api/auth/login", new StringContent("{not json", System.Text.Encoding.UTF8, "application/json"), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.BadRequest, badJson.StatusCode, "bad JSON");
                            TestAssert.Equal("InvalidJson", Text(await BodyAsync(badJson, token).ConfigureAwait(false), "detailCode"), "bad JSON detail");
                        }

                        await f.CreateVerifiedUserAsync("eve@example.com", "eve password 123", token).ConfigureAwait(false);
                        LoginResponse eve = await f.MobileLoginAsync("eve@example.com", "eve password 123", token).ConfigureAwait(false);
                        using (HttpClient e = f.BearerClient(eve.AccessToken))
                        {
                            HttpResponseMessage denied = await e.GetAsync("/v3.0/api/admin/stats", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Forbidden, denied.StatusCode, "non-admin");
                            JsonElement body = await BodyAsync(denied, token).ConfigureAwait(false);
                            TestAssert.Equal("Forbidden", Text(body, "code"), "denial code");
                            TestAssert.Equal("system.admin", Text(body, "requiredPermission"), "requiredPermission");
                            TestAssert.True(!String.IsNullOrEmpty(Text(body, "reason")), "reason");
                            TestAssert.Equal(eve.User!.TenantId, Text(body, "tenantId"), "tenantId echoed");

                            HttpResponseMessage missing = await e.GetAsync("/v3.0/api/machines/mch_missing", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.NotFound, missing.StatusCode, "missing machine");
                            TestAssert.Equal("MachineNotFound", Text(await BodyAsync(missing, token).ConfigureAwait(false), "detailCode"), "not-found detail");
                        }

                        using (HttpClient client = f.BearerClient(null))
                        {
                            HttpResponseMessage last = new HttpResponseMessage(HttpStatusCode.OK);
                            for (int i = 0; i < 20 && last.StatusCode != HttpStatusCode.TooManyRequests; i++)
                            {
                                last = await client.PostAsync("/v3.0/api/auth/login", ServerFixture.Json(new LoginRequest { Email = "eve@example.com", Password = "wrong password" }), token).ConfigureAwait(false);
                            }

                            TestAssert.Equal(HttpStatusCode.TooManyRequests, last.StatusCode, "locked out");
                            JsonElement body = await BodyAsync(last, token).ConfigureAwait(false);
                            TestAssert.True(body.GetProperty("retryAfterSeconds").GetInt32() >= 1 && last.Headers.RetryAfter != null, "retry guidance in body and header");
                        }
                    }
                }),
                Cases.Sync(suite, "StatusMapping", "Domain exceptions map to their HTTP status codes in the server", () =>
                {
                    TestAssert.Equal(400, ErrorMapper.StatusCode(new InvalidInputException("x")), "invalid input");
                    TestAssert.Equal(400, ErrorMapper.StatusCode(new InvalidTokenException("x")), "one-time token");
                    TestAssert.Equal(401, ErrorMapper.StatusCode(AuthenticationRequiredException.InvalidToken("x")), "refresh token");
                    TestAssert.Equal(402, ErrorMapper.StatusCode(new EntitlementExceededException("machines.max", "x")), "entitlement");
                    TestAssert.Equal(403, ErrorMapper.StatusCode(new AccessDeniedException()), "denied");
                    TestAssert.Equal(404, ErrorMapper.StatusCode(new ResourceNotFoundException("Machine")), "not found");
                    TestAssert.Equal(409, ErrorMapper.StatusCode(new ConflictException("x")), "conflict");
                    TestAssert.Equal(413, ErrorMapper.StatusCode(new PayloadTooLargeException(10, "x")), "too large");
                    TestAssert.Equal(426, ErrorMapper.StatusCode(new ClientUpgradeRequiredException("mobile", "3.1.0", "x")), "upgrade");
                    TestAssert.Equal(429, ErrorMapper.StatusCode(new RateLimitedException(5)), "rate limited");
                    TestAssert.Equal(501, ErrorMapper.StatusCode(new FeatureNotConfiguredException("x")), "not configured");
                    TestAssert.Equal(503, ErrorMapper.StatusCode(new ServiceUnavailableException(ErrorCodes.MachineOffline, "x")), "unavailable");
                    ErrorResponse denial = ErrorMapper.ToResponse(new AccessDeniedException("no") { RequiredPermission = "machines.manage", ResourceId = "mch_1" }, "req_1");
                    TestAssert.True(denial.Reason == "no" && denial.RequiredPermission == "machines.manage" && denial.ResourceId == "mch_1" && denial.RequestId == "req_1", "denial fields copied");
                })
            });
        }

        /// <summary>
        /// Client version suite: X-Mux-Client parsing, a missing header counting as 2.0, and the 426 path.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor ClientVersion()
        {
            const string suite = "ClientVersion";
            return new TestSuiteDescriptor(suite, "Client version and upgrade path", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "HeaderParsing", "web and mobile are recognized; anything else is an unidentified 2.0.0 client", () =>
                {
                    RequestContext rc = new RequestContext();
                    ClientVersionPolicy.Identify("web/3.0.0", rc);
                    TestAssert.True(rc.ClientKind == "web" && rc.ClientVersion == "3.0.0", "web");
                    ClientVersionPolicy.Identify("Mobile/3.1.0-beta.2 (ios)", rc);
                    TestAssert.True(rc.ClientKind == "mobile" && rc.ClientVersion == "3.1.0-beta.2", "mobile with a suffix");
                    ClientVersionPolicy.Identify(null, rc);
                    TestAssert.True(rc.ClientKind == "unidentified" && rc.ClientVersion == "2.0.0", "missing header means 2.0");
                    ClientVersionPolicy.Identify("web/latest", rc);
                    TestAssert.True(rc.ClientKind == "unidentified" && rc.ClientVersion == "2.0.0", "malformed version");
                    TestAssert.Equal(new Version(3, 1, 0), ClientVersionPolicy.ParseVersion("3.1"), "two-part version");
                    TestAssert.True(ClientVersionPolicy.AppliesTo("/v3.0/api/machines") && !ClientVersionPolicy.AppliesTo("/v3.0/events"), "the REST API is checked, sockets are not");
                    TestAssert.True(!ClientVersionPolicy.AppliesTo("/v3.0/api/health") && !ClientVersionPolicy.AppliesTo("/v3.0/api/machines/enroll") && !ClientVersionPolicy.AppliesTo("/m/mch_1/v3.0/api/sessions") && !ClientVersionPolicy.AppliesTo("/"), "health, machines, relay, and the dashboard are not");
                }),
                Cases.Async(suite, "NothingRetiredByDefault", "With no minimums configured every client is accepted", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        foreach (string? header in new[] { null, "web/0.1.0", "mobile/2.0.0", "web/3.0.0" })
                        {
                            using (HttpClient client = f.BearerClient(admin.AccessToken))
                            {
                                if (header != null) client.DefaultRequestHeaders.Add("X-Mux-Client", header);
                                TestAssert.Equal(HttpStatusCode.OK, (await client.GetAsync("/v3.0/api/account", token).ConfigureAwait(false)).StatusCode, (header ?? "no header") + " accepted");
                            }
                        }
                    }
                }),
                Cases.Async(suite, "UpgradeRequired", "A client below its configured minimum gets 426 ClientUpgradeRequired", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token, (MuxCloud.Core.Settings.MuxCloudSettings s) =>
                    {
                        s.Clients.MinimumMobileVersion = "3.1.0";
                        s.Clients.MinimumUnidentifiedVersion = "3.0.0";
                    }).ConfigureAwait(false))
                    {
                        using (HttpClient old = f.BearerClient(null))
                        {
                            old.DefaultRequestHeaders.Add("X-Mux-Client", "mobile/3.0.9");
                            HttpResponseMessage response = await old.GetAsync("/v3.0/api/account", token).ConfigureAwait(false);
                            TestAssert.Equal((HttpStatusCode)426, response.StatusCode, "old mobile retired");
                            JsonElement body = await BodyAsync(response, token).ConfigureAwait(false);
                            TestAssert.Equal("ClientUpgradeRequired", Text(body, "code"), "code");
                            TestAssert.Equal("3.1.0", body.GetProperty("args").GetProperty("minimumVersion").GetString(), "minimum version");
                            TestAssert.Equal(Header(response, "X-Request-Id"), Text(body, "requestId"), "request id");
                            TestAssert.Equal(HttpStatusCode.OK, (await old.GetAsync("/v3.0/api/health", token).ConfigureAwait(false)).StatusCode, "health is never checked");
                        }

                        using (HttpClient current = f.BearerClient(null))
                        {
                            current.DefaultRequestHeaders.Add("X-Mux-Client", "mobile/3.1.0");
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await current.GetAsync("/v3.0/api/account", token).ConfigureAwait(false)).StatusCode, "current mobile reaches authentication");
                        }

                        using (HttpClient web = f.BearerClient(null))
                        {
                            web.DefaultRequestHeaders.Add("X-Mux-Client", "web/2.0.0");
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await web.GetAsync("/v3.0/api/account", token).ConfigureAwait(false)).StatusCode, "web has no minimum");
                        }

                        using (HttpClient none = f.BearerClient(null))
                        {
                            TestAssert.Equal((HttpStatusCode)426, (await none.GetAsync("/v3.0/api/account", token).ConfigureAwait(false)).StatusCode, "a missing header counts as 2.0");
                            await f.EnrollAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, "studio", token).ConfigureAwait(false);
                        }
                    }
                })
            });
        }

        /// <summary>
        /// Legacy client suite: every /v1.0 path answers 426 in the 2.x error shape.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor LegacyClients()
        {
            const string suite = "LegacyClient";
            return new TestSuiteDescriptor(suite, "2.x clients get 426", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "V1PathsUpgradeRequired", "Every /v1.0 REST, events, and enroll path answers 426 with { error, message }", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        List<string> paths = f.Server.Routes.All.Select(r => r.Method + " " + Concrete(r.Path).Replace("/v3.0/", "/v1.0/", StringComparison.Ordinal)).Distinct().ToList();
                        paths.Add("GET /v1.0/events");
                        paths.Add("GET /v1.0/api/anything/else");
                        using (HttpClient client = f.BearerClient(admin.AccessToken))
                        {
                            foreach (string entry in paths)
                            {
                                string[] parts = entry.Split(' ');
                                HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(parts[0]), parts[1]);
                                if (parts[0] == "POST" || parts[0] == "PUT") request.Content = ServerFixture.Json(new { });
                                HttpResponseMessage response = await client.SendAsync(request, token).ConfigureAwait(false);
                                TestAssert.Equal((HttpStatusCode)426, response.StatusCode, entry);
                                JsonElement body = await BodyAsync(response, token).ConfigureAwait(false);
                                TestAssert.Equal("ClientUpgradeRequired", Text(body, "error"), entry + " error key");
                                TestAssert.True(!String.IsNullOrEmpty(Text(body, "message")) && !body.TryGetProperty("code", out JsonElement _), entry + " 2.x shape");
                                TestAssert.True((Text(body, "message") ?? String.Empty).Contains("docs/MIGRATING_TO_3.0.md", StringComparison.Ordinal), entry + " points scripts at the migration guide");
                                TestAssert.True(Header(response, "X-Request-Id").Length > 0, entry + " request id header");
                            }
                        }
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static string Concrete(string template)
        {
            string path = template;
            while (path.Contains('{', StringComparison.Ordinal))
            {
                int start = path.IndexOf('{', StringComparison.Ordinal);
                int end = path.IndexOf('}', start);
                path = path.Substring(0, start) + "x_missing" + path.Substring(end + 1);
            }

            return path;
        }

        private static string Header(HttpResponseMessage response, string name)
        {
            return response.Headers.TryGetValues(name, out IEnumerable<string>? values) ? String.Join(",", values) : String.Empty;
        }

        private static string? Text(JsonElement body, string name)
        {
            return body.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }

        private static async Task<JsonElement> BodyAsync(HttpResponseMessage response, CancellationToken token)
        {
            string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            using (JsonDocument doc = JsonDocument.Parse(text))
            {
                return doc.RootElement.Clone();
            }
        }

        #endregion
    }
}
