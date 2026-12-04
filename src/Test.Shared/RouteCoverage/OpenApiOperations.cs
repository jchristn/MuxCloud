namespace Test.Shared.RouteCoverage
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Reads the operations of the server's OpenAPI document (/openapi.json), which the route coverage gate walks.
    /// Thread safety: stateless.
    /// </summary>
    public static class OpenApiOperations
    {
        #region Private-Members

        private static readonly HashSet<string> _Methods = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "get", "put", "post", "delete", "patch", "head", "options" };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Fetch and parse the document.
        /// </summary>
        /// <param name="client">Client with the server's base address.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Every operation, in document order.</returns>
        /// <exception cref="ArgumentNullException">client is null.</exception>
        /// <exception cref="TestAssertionException">The document is missing or has no paths.</exception>
        public static async Task<List<OpenApiOperation>> ReadAsync(HttpClient client, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(client);
            HttpResponseMessage response = await client.GetAsync("/openapi.json", token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, "GET /openapi.json");
            List<OpenApiOperation> operations = new List<OpenApiOperation>();
            using (JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false)))
            {
                TestAssert.True(doc.RootElement.TryGetProperty("paths", out JsonElement paths), "the document has paths");
                foreach (JsonProperty path in paths.EnumerateObject())
                {
                    foreach (JsonProperty method in path.Value.EnumerateObject())
                    {
                        if (_Methods.Contains(method.Name)) operations.Add(new OpenApiOperation(method.Name, path.Name));
                    }
                }
            }

            return operations;
        }

        #endregion
    }
}
