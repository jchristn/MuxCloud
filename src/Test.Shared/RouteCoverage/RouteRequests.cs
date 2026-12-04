namespace Test.Shared.RouteCoverage
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text;
    using System.Text.RegularExpressions;
    using MuxCloud.Server.Http;

    /// <summary>
    /// Builds the route coverage gate's requests from a route template.
    /// Thread safety: stateless.
    /// </summary>
    public static class RouteRequests
    {
        #region Public-Members

        /// <summary>
        /// Value for a path parameter that matches no record.
        /// </summary>
        public const string NoRecord = "none_route_coverage";

        #endregion

        #region Private-Members

        private static readonly Regex _Parameter = new Regex("\\{([A-Za-z]+)\\}");

        #endregion

        #region Public-Methods

        /// <summary>
        /// The parameter names in a route template, in order.
        /// </summary>
        /// <param name="template">Template.</param>
        /// <returns>Names, without braces.</returns>
        public static List<string> Parameters(string template)
        {
            return _Parameter.Matches(template ?? String.Empty).Select(m => m.Groups[1].Value).ToList();
        }

        /// <summary>
        /// Fill a route template. The {id} of a /tenants/{id} route is <paramref name="ownTenantId"/> unless
        /// <paramref name="values"/> names it; every other unnamed parameter is <see cref="NoRecord"/>.
        /// </summary>
        /// <param name="template">Template.</param>
        /// <param name="ownTenantId">The caller's tenant.</param>
        /// <param name="values">Parameter values by name; null means none.</param>
        /// <returns>Concrete path.</returns>
        /// <exception cref="ArgumentNullException">template is null.</exception>
        public static string Concrete(string template, string ownTenantId, IReadOnlyDictionary<string, string>? values = null)
        {
            ArgumentNullException.ThrowIfNull(template);
            bool tenantRoute = template.StartsWith(RouteAuthorizer.TenantRoutePrefix, StringComparison.Ordinal);
            return _Parameter.Replace(template, (Match m) =>
            {
                string name = m.Groups[1].Value;
                if (values != null && values.TryGetValue(name, out string? value)) return Uri.EscapeDataString(value);
                if (tenantRoute && name == "id") return Uri.EscapeDataString(ownTenantId);
                return NoRecord;
            });
        }

        /// <summary>
        /// A request with the gate's generic JSON body for every method but GET and DELETE.
        /// </summary>
        /// <param name="method">HTTP method.</param>
        /// <param name="pathAndQuery">Path and query.</param>
        /// <param name="password">Password the generic body confirms with.</param>
        /// <param name="body">Body to send instead of the generic one, or null.</param>
        /// <returns>Request.</returns>
        /// <exception cref="ArgumentNullException">method or pathAndQuery is null.</exception>
        public static HttpRequestMessage Create(string method, string pathAndQuery, string password, object? body = null)
        {
            ArgumentNullException.ThrowIfNull(method);
            ArgumentNullException.ThrowIfNull(pathAndQuery);
            HttpRequestMessage request = new HttpRequestMessage(new HttpMethod(method), pathAndQuery);
            if (body != null) request.Content = ServerFixture.Json(body);
            else if (method != "GET" && method != "DELETE") request.Content = ServerFixture.Json(new { name = "route coverage", password = password, role = "viewer", email = "nobody@example.com", userId = NoRecord });
            return request;
        }

        /// <summary>
        /// Join query parameters.
        /// </summary>
        /// <param name="parameters">Name and value pairs; null means none.</param>
        /// <param name="extra">Literal query to append, or null.</param>
        /// <returns>The query with a leading '?', or empty.</returns>
        public static string Query(IReadOnlyDictionary<string, string>? parameters, string? extra)
        {
            StringBuilder query = new StringBuilder();
            foreach (KeyValuePair<string, string> p in parameters ?? new Dictionary<string, string>())
            {
                query.Append(query.Length == 0 ? '?' : '&').Append(Uri.EscapeDataString(p.Key)).Append('=').Append(Uri.EscapeDataString(p.Value));
            }

            if (!String.IsNullOrEmpty(extra)) query.Append(query.Length == 0 ? '?' : '&').Append(extra);
            return query.ToString();
        }

        #endregion
    }
}
