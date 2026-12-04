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
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.ApiDocs;
    using MuxCloud.Server.Routes;
    using Touchstone.Core;

    /// <summary>
    /// The OpenAPI document (P4.3, BA-26): every REST route declares its parameters, request body, and response schemas,
    /// so the dashboard's API Explorer can build requests from it.
    /// </summary>
    public static class OpenApiSuites
    {
        #region Public-Methods

        /// <summary>
        /// OpenAPI document suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor OpenApi()
        {
            const string suite = "OpenApi";
            return new TestSuiteDescriptor(suite, "OpenAPI parameters and schemas", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "EveryRouteDescribed", "Every registered REST route has an operation id, a catalog entry, and a success response", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        JsonElement doc = await DocumentAsync(f, token).ConfigureAwait(false);
                        JsonElement paths = doc.GetProperty("paths");
                        List<RouteEntry> routes = f.Server.Routes.All.ToList();
                        TestAssert.True(routes.Count >= 90, "route table lists every REST route (" + routes.Count + ")");
                        foreach (RouteEntry route in routes)
                        {
                            string what = route.Method + " " + route.Path;
                            TestAssert.True(ApiOperationCatalog.Get(route.RequestType) != null, what + " is in ApiOperationCatalog");
                            TestAssert.True(paths.TryGetProperty(route.Path, out JsonElement item), what + " is in the document");
                            TestAssert.True(item.TryGetProperty(route.Method.ToString().ToLowerInvariant(), out JsonElement operation), what + " method is in the document");
                            TestAssert.Equal(route.RequestType.ToString(), operation.GetProperty("operationId").GetString(), what + " operationId");
                            JsonElement responses = operation.GetProperty("responses");
                            bool success = responses.EnumerateObject().Any((JsonProperty p) => p.Name.StartsWith("2", StringComparison.Ordinal));
                            TestAssert.True(success, what + " declares a success response");
                        }
                    }
                }),
                Cases.Async(suite, "ListParameters", "List routes declare paging, the sortBy allow-list, sortDir, the time range, and their filters", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        JsonElement doc = await DocumentAsync(f, token).ConfigureAwait(false);
                        JsonElement list = Operation(doc, "/v3.0/api/machines", "get");
                        Dictionary<string, JsonElement> parameters = Parameters(list);
                        foreach (string name in new[] { "pageNumber", "pageSize", "sortBy", "sortDir", "fromUtc", "toUtc", "online", "name", "includeRevoked" })
                        {
                            TestAssert.True(parameters.ContainsKey(name), "machines declares " + name);
                            TestAssert.Equal("query", parameters[name].GetProperty("in").GetString(), name + " is a query parameter");
                        }

                        List<string> sortFields = parameters["sortBy"].GetProperty("schema").GetProperty("enum").EnumerateArray().Select((JsonElement e) => e.GetString() ?? String.Empty).ToList();
                        TestAssert.True(sortFields.Contains("online") && sortFields.Contains("lastSeenUtc"), "sortBy lists the allow-list: " + String.Join(",", sortFields));
                        TestAssert.Equal("boolean", parameters["online"].GetProperty("schema").GetProperty("type").GetString(), "online is boolean");

                        Dictionary<string, JsonElement> history = Parameters(Operation(doc, "/v3.0/api/request-history", "get"));
                        TestAssert.True(history.ContainsKey("statusMin") && history.ContainsKey("failed") && history.ContainsKey("requestId"), "request history filters");
                        Dictionary<string, JsonElement> summary = Parameters(Operation(doc, "/v3.0/api/request-history/summary", "get"));
                        TestAssert.True(summary["bucketMinutes"].GetProperty("required").GetBoolean() && summary["fromUtc"].GetProperty("required").GetBoolean(), "summary requires bucketMinutes and the range");
                        Dictionary<string, JsonElement> audit = Parameters(Operation(doc, "/v3.0/api/audit", "get"));
                        TestAssert.True(audit.ContainsKey("eventType") && audit.ContainsKey("result"), "audit filters");
                    }
                }),
                Cases.Async(suite, "PathParameters", "Every {name} in a path is a required path parameter", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        JsonElement doc = await DocumentAsync(f, token).ConfigureAwait(false);
                        foreach (JsonProperty path in doc.GetProperty("paths").EnumerateObject().Where((JsonProperty p) => p.Name.Contains('{', StringComparison.Ordinal)))
                        {
                            foreach (JsonProperty operation in path.Value.EnumerateObject())
                            {
                                Dictionary<string, JsonElement> parameters = Parameters(operation.Value);
                                foreach (string segment in path.Name.Split('/').Where((string s) => s.StartsWith("{", StringComparison.Ordinal)))
                                {
                                    string name = segment.Trim('{', '}');
                                    TestAssert.True(parameters.ContainsKey(name), operation.Name + " " + path.Name + " declares " + name);
                                    TestAssert.Equal("path", parameters[name].GetProperty("in").GetString(), name + " in path");
                                    TestAssert.True(parameters[name].GetProperty("required").GetBoolean(), name + " required");
                                }
                            }
                        }
                    }
                }),
                Cases.Async(suite, "BodiesAndSchemas", "Bodies and responses reference component schemas, and every reference resolves", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        JsonElement doc = await DocumentAsync(f, token).ConfigureAwait(false);
                        JsonElement schemas = doc.GetProperty("components").GetProperty("schemas");
                        JsonElement login = Operation(doc, "/v3.0/api/auth/login", "post");
                        TestAssert.Equal("#/components/schemas/LoginRequest", BodyRef(login), "login body");
                        JsonElement loginRequest = schemas.GetProperty("LoginRequest").GetProperty("properties");
                        TestAssert.True(loginRequest.TryGetProperty("email", out _) && loginRequest.TryGetProperty("password", out _) && loginRequest.TryGetProperty("tenantId", out _), "LoginRequest properties are camelCase");
                        JsonElement responses = login.GetProperty("responses");
                        TestAssert.Equal("#/components/schemas/LoginResponse", ResponseRef(responses.GetProperty("200")), "login 200");
                        TestAssert.Equal("#/components/schemas/MfaRequiredResponse", ResponseRef(responses.GetProperty("202")), "login 202 MfaRequired");
                        TestAssert.Equal("#/components/schemas/MachineDtoPage", ResponseRef(Operation(doc, "/v3.0/api/machines", "get").GetProperty("responses").GetProperty("200")), "machine list is a page");
                        JsonElement page = schemas.GetProperty("MachineDtoPage").GetProperty("properties");
                        TestAssert.Equal("#/components/schemas/MachineDto", page.GetProperty("items").GetProperty("items").GetProperty("$ref").GetString(), "page items");
                        TestAssert.True(schemas.GetProperty("MachineDto").GetProperty("properties").TryGetProperty("lastSeenUtc", out JsonElement seen) && seen.GetProperty("format").GetString() == "date-time", "timestamps are date-time");
                        TestAssert.True(Operation(doc, "/v3.0/api/machines/{id}", "delete").GetProperty("responses").TryGetProperty("204", out _), "delete answers 204");
                        TestAssert.Equal("#/components/schemas/ErrorResponse", ResponseRef(Operation(doc, "/v3.0/api/machines/{id}", "get").GetProperty("responses").GetProperty("404")), "errors use ErrorResponse");

                        HashSet<string> names = new HashSet<string>(schemas.EnumerateObject().Select((JsonProperty p) => p.Name), StringComparer.Ordinal);
                        List<string> refs = new List<string>();
                        CollectRefs(doc, refs);
                        TestAssert.True(refs.Count > 100, "the document uses references (" + refs.Count + ")");
                        foreach (string reference in refs.Distinct())
                        {
                            TestAssert.True(names.Contains(reference.Replace("#/components/schemas/", String.Empty, StringComparison.Ordinal)), reference + " resolves");
                        }
                    }
                }),
                Cases.Sync(suite, "CatalogCoversRestOperations", "The catalog describes every REST operation in the operation scope map and nothing else", () =>
                {
                    foreach (RequestTypeEnum type in Enum.GetValues<RequestTypeEnum>())
                    {
                        OperationScope scope = OperationScopeMap.Get(type);
                        bool rest = scope.Path.StartsWith("/v3.0/api/", StringComparison.Ordinal) && scope.Method != "WS" && scope.Method != "EVENT" && scope.Method != "TUNNEL";
                        TestAssert.Equal(rest, ApiOperationCatalog.Get(type) != null, type + " catalog entry");
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static async Task<JsonElement> DocumentAsync(ServerFixture f, CancellationToken token)
        {
            using (HttpClient client = f.BearerClient(null))
            {
                HttpResponseMessage response = await client.GetAsync("/openapi.json", token).ConfigureAwait(false);
                TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, "openapi.json status");
                string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                using (JsonDocument doc = JsonDocument.Parse(text))
                {
                    return doc.RootElement.Clone();
                }
            }
        }

        private static JsonElement Operation(JsonElement doc, string path, string method)
        {
            TestAssert.True(doc.GetProperty("paths").TryGetProperty(path, out JsonElement item), path + " present");
            TestAssert.True(item.TryGetProperty(method, out JsonElement operation), method + " " + path + " present");
            return operation;
        }

        private static Dictionary<string, JsonElement> Parameters(JsonElement operation)
        {
            Dictionary<string, JsonElement> result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            if (!operation.TryGetProperty("parameters", out JsonElement parameters)) return result;
            foreach (JsonElement parameter in parameters.EnumerateArray()) result[parameter.GetProperty("name").GetString() ?? String.Empty] = parameter;
            return result;
        }

        private static string? BodyRef(JsonElement operation)
        {
            return operation.GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString();
        }

        private static string? ResponseRef(JsonElement response)
        {
            return response.GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString();
        }

        private static void CollectRefs(JsonElement element, List<string> refs)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (property.Name == "$ref" && property.Value.ValueKind == JsonValueKind.String) refs.Add(property.Value.GetString() ?? String.Empty);
                    else CollectRefs(property.Value, refs);
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in element.EnumerateArray()) CollectRefs(item, refs);
            }
        }

        #endregion
    }
}
