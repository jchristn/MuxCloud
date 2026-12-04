namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Text.RegularExpressions;
    using System.Threading;
    using Test.Shared.RouteCoverage;
    using Touchstone.Core;

    /// <summary>
    /// Documentation parity (ENDPOINT_SYNC_PLAN.md P5.4): the server's OpenAPI document, REST_API.md, and the Postman
    /// collection list the same operations, and the collection is safe to share.
    /// </summary>
    public static class DocsParitySuites
    {
        #region Private-Members

        private const string _Suite = "DocsParity";
        private const string _RestApi = "REST_API.md";
        private const string _Postman = "assets/postman/MuxCloud.postman_collection.json";

        // The relay is one catch-all route (any method, any path under /m/{machineId}), so it is not an OpenAPI
        // operation. REST_API.md documents it under this heading and Postman shows sample relayed calls.
        private const string _RelayHeading = "ANY /m/{}/{}";
        private const string _RelayPrefix = "/m/{}/";

        private static readonly Regex _Heading = new Regex(@"^#{3,4} `(?<method>[A-Z]+) (?<path>/[^`\s]*)`\s*$", RegexOptions.Compiled | RegexOptions.Multiline | RegexOptions.CultureInvariant);
        private static readonly Regex _OpenApiParameter = new Regex(@"\{[A-Za-z0-9_]+\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex _PostmanVariable = new Regex(@"\{\{[A-Za-z0-9_]+\}\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Documentation parity suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor DocsParity()
        {
            return new TestSuiteDescriptor(_Suite, "OpenAPI, REST_API.md, and Postman list the same operations", new List<TestCaseDescriptor>
            {
                Cases.Async(_Suite, "SameOperations", "Every OpenAPI operation has a REST_API.md heading and a Postman request, and neither lists anything else", async (CancellationToken token) =>
                {
                    HashSet<string> openApi = new HashSet<string>(StringComparer.Ordinal);
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        using (HttpClient client = f.BearerClient(null))
                        {
                            foreach (OpenApiOperation operation in await OpenApiOperations.ReadAsync(client, token).ConfigureAwait(false))
                            {
                                openApi.Add(operation.Method.ToUpperInvariant() + " " + Normalize(operation.Path));
                            }
                        }
                    }

                    TestAssert.True(openApi.Count >= 90, "the OpenAPI document lists every operation (" + openApi.Count + ")");
                    HashSet<string> rest = RestApiOperations(RepositoryRoot.ReadText(_RestApi));
                    HashSet<string> postman = PostmanOperations(RepositoryRoot.ReadText(_Postman));

                    TestAssert.True(rest.Remove(_RelayHeading), _RestApi + " documents the relay as " + _RelayHeading);
                    TestAssert.True(postman.RemoveWhere((string op) => op.Split(' ')[1].StartsWith(_RelayPrefix, StringComparison.Ordinal)) > 0, "Postman has sample relayed requests");

                    Compare(openApi, rest, _RestApi);
                    Compare(openApi, postman, "the Postman collection");
                }),
                Cases.Sync(_Suite, "HeadingsUnique", "Each REST_API.md operation heading appears once", () =>
                {
                    List<string> headings = _Heading.Matches(RepositoryRoot.ReadText(_RestApi)).Select((Match m) => m.Groups["method"].Value + " " + m.Groups["path"].Value).ToList();
                    List<string> repeated = headings.GroupBy((string h) => h, StringComparer.Ordinal).Where((IGrouping<string, string> g) => g.Count() > 1).Select((IGrouping<string, string> g) => g.Key).ToList();
                    TestAssert.True(repeated.Count == 0, "headings listed more than once: " + String.Join(", ", repeated));
                }),
                Cases.Sync(_Suite, "PostmanShareable", "The Postman collection targets 127.0.0.1 through {{baseUrl}} and carries no secrets", () =>
                {
                    string text = RepositoryRoot.ReadText(_Postman);
                    TestAssert.True(!text.Contains("localhost", StringComparison.OrdinalIgnoreCase), "no localhost in the collection"); // check-source: allow-localhost
                    using (JsonDocument doc = JsonDocument.Parse(text))
                    {
                        Dictionary<string, string> variables = new Dictionary<string, string>(StringComparer.Ordinal);
                        foreach (JsonElement variable in doc.RootElement.GetProperty("variable").EnumerateArray())
                        {
                            variables[variable.GetProperty("key").GetString() ?? String.Empty] = variable.TryGetProperty("value", out JsonElement value) ? value.GetString() ?? String.Empty : String.Empty;
                        }

                        TestAssert.True(variables.TryGetValue("baseUrl", out string? baseUrl) && baseUrl.StartsWith("http://127.0.0.1:", StringComparison.Ordinal), "baseUrl is a 127.0.0.1 origin: " + baseUrl);
                        foreach (string key in new[] { "accessToken", "refreshToken", "adminPassword", "machineSecret", "secretKey", "accessKey", "verifyToken", "resetToken", "mfaToken", "tenantSelectionToken", "ticket" })
                        {
                            if (variables.TryGetValue(key, out string? secret)) TestAssert.Equal(String.Empty, secret, key + " is empty in the shared collection");
                        }

                        List<string> urls = new List<string>();
                        CollectUrls(doc.RootElement.GetProperty("item"), urls);
                        foreach (string url in urls)
                        {
                            TestAssert.True(url.StartsWith("{{baseUrl}}/", StringComparison.Ordinal), url + " starts with {{baseUrl}}");
                        }
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static string Normalize(string path)
        {
            string withoutQuery = path.Split('?')[0];
            return _OpenApiParameter.Replace(_PostmanVariable.Replace(withoutQuery, "{}"), "{}");
        }

        private static HashSet<string> RestApiOperations(string markdown)
        {
            HashSet<string> result = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match match in _Heading.Matches(markdown))
            {
                result.Add(match.Groups["method"].Value + " " + Normalize(match.Groups["path"].Value));
            }

            return result;
        }

        private static HashSet<string> PostmanOperations(string json)
        {
            HashSet<string> result = new HashSet<string>(StringComparer.Ordinal);
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                CollectRequests(doc.RootElement.GetProperty("item"), result);
            }

            return result;
        }

        private static void CollectRequests(JsonElement items, HashSet<string> result)
        {
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (item.TryGetProperty("item", out JsonElement children))
                {
                    CollectRequests(children, result);
                    continue;
                }

                JsonElement request = item.GetProperty("request");
                string method = request.GetProperty("method").GetString() ?? String.Empty;
                string url = Url(request);
                result.Add(method.ToUpperInvariant() + " " + Normalize(url.Replace("{{baseUrl}}", String.Empty, StringComparison.Ordinal)));
            }
        }

        private static void CollectUrls(JsonElement items, List<string> urls)
        {
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (item.TryGetProperty("item", out JsonElement children)) CollectUrls(children, urls);
                else urls.Add(Url(item.GetProperty("request")));
            }
        }

        private static string Url(JsonElement request)
        {
            JsonElement url = request.GetProperty("url");
            return url.ValueKind == JsonValueKind.String ? url.GetString() ?? String.Empty : url.GetProperty("raw").GetString() ?? String.Empty;
        }

        private static void Compare(HashSet<string> expected, HashSet<string> actual, string where)
        {
            List<string> missing = expected.Where((string op) => !actual.Contains(op)).OrderBy((string op) => op, StringComparer.Ordinal).ToList();
            List<string> extra = actual.Where((string op) => !expected.Contains(op)).OrderBy((string op) => op, StringComparer.Ordinal).ToList();
            TestAssert.True(missing.Count == 0, where + " is missing " + missing.Count + " operation(s): " + String.Join(", ", missing));
            TestAssert.True(extra.Count == 0, where + " lists " + extra.Count + " operation(s) the server does not have: " + String.Join(", ", extra));
        }

        #endregion
    }
}
