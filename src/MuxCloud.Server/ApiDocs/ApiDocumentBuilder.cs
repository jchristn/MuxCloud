namespace MuxCloud.Server.ApiDocs
{
    using System;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Responses;
    using WatsonWebserver;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// The OpenAPI document at <c>/openapi.json</c>: settings, security schemes, component schemas, and per-route
    /// parameters, request bodies, and responses from <see cref="ApiOperationCatalog"/>, so the dashboard's API
    /// Explorer and generated clients can build requests.
    /// Thread safety: the schema registry is built once in the static initializer and only read afterwards.
    /// </summary>
    public static class ApiDocumentBuilder
    {
        #region Private-Members

        private static readonly Regex _PathParameter = new Regex("\\{([A-Za-z0-9_]+)\\}", RegexOptions.Compiled);
        private static readonly ApiSchemaRegistry _Registry = BuildRegistry();

        #endregion

        #region Public-Methods

        /// <summary>
        /// Serve the document at <c>/openapi.json</c> and the browser UI at <c>/swagger</c>.
        /// </summary>
        /// <param name="app">Webserver.</param>
        /// <param name="version">Product version for the document's info block.</param>
        /// <param name="sessionCookieName">Name of the session cookie, for the cookie security scheme.</param>
        /// <exception cref="ArgumentNullException">app, version, or sessionCookieName is null.</exception>
        public static void Configure(Webserver app, string version, string sessionCookieName)
        {
            ArgumentNullException.ThrowIfNull(app);
            ArgumentNullException.ThrowIfNull(version);
            ArgumentNullException.ThrowIfNull(sessionCookieName);
            OpenApiSettings openApi = new OpenApiSettings
            {
                DocumentPath = "/openapi.json",
                SwaggerUiPath = "/swagger",
                EnableSwaggerUi = true,
                Info = new OpenApiInfo
                {
                    Title = "Mux Cloud API",
                    Version = version,
                    Description = "Accounts, machines, billing, and the relay to your mux machines. See REST_API.md and WEBSOCKETS_API.md."
                },
                IncludePreAuthRoutes = true,
                IncludePostAuthRoutes = true,
                IncludeContentRoutes = false
            };
            openApi.SecuritySchemes["bearerAuth"] = new OpenApiSecurityScheme { Type = "http", Scheme = "bearer", BearerFormat = "opaque", Description = "Access token from POST /v3.0/api/auth/login with client mobile." };
            openApi.SecuritySchemes["accessKey"] = new OpenApiSecurityScheme { Type = "apiKey", In = "header", Name = "x-access-key", Description = "API key credential: x-access-key with x-secret-key, or with x-date, x-nonce, and x-signature (see REST_API.md)." };
            openApi.SecuritySchemes["cookieAuth"] = new OpenApiSecurityScheme { Type = "apiKey", In = "cookie", Name = sessionCookieName, Description = "Session cookie set by POST /v3.0/api/auth/login with client web." };
            foreach (KeyValuePair<string, OpenApiSchemaMetadata> schema in _Registry.Schemas) openApi.Schemas[schema.Key] = schema.Value;
            app.UseOpenApi(openApi);
        }

        /// <summary>
        /// Describe a route: operation id, path parameters, list and filter query parameters, request body, the success
        /// response, and the error responses that apply, all referencing component schemas.
        /// </summary>
        /// <param name="meta">Route metadata to fill.</param>
        /// <param name="scope">The operation's scope (method, path, access, permission).</param>
        /// <exception cref="ArgumentNullException">meta or scope is null.</exception>
        public static void Describe(OpenApiRouteMetadata meta, OperationScope scope)
        {
            ArgumentNullException.ThrowIfNull(meta);
            ArgumentNullException.ThrowIfNull(scope);
            meta.OperationId = scope.RequestType.ToString();
            bool hasPathParameter = false;
            foreach (Match match in _PathParameter.Matches(scope.Path))
            {
                hasPathParameter = true;
                meta.WithParameter(OpenApiParameterMetadata.Path(match.Groups[1].Value, PathDescription(match.Groups[1].Value), OpenApiSchemaMetadata.String()));
            }

            ApiOperation? op = ApiOperationCatalog.Get(scope.RequestType);
            if (op == null) return;
            if (op.Page) AddListParameters(meta, op);
            else if (op.TimeRange) AddTimeRange(meta, op.Filters.Exists((ApiFilter f) => f.Required));
            foreach (ApiFilter filter in op.Filters)
            {
                OpenApiSchemaMetadata schema = OpenApiSchemaMetadata.Create(filter.Type, filter.Format!);
                meta.WithParameter(OpenApiParameterMetadata.Query(filter.Name, filter.Description, filter.Required, schema));
            }

            if (op.Body != null) meta.WithRequestBody(OpenApiRequestBodyMetadata.Json(_Registry.For(op.Body), "JSON body.", true));
            else if (op.FreeFormBody) meta.WithRequestBody(OpenApiRequestBodyMetadata.Json(ApiSchemaRegistry.FreeForm(), "JSON object.", true));

            meta.WithResponse(op.Status, SuccessResponse(op));
            if (op.AlternateStatus != 0 && op.AlternateResponse != null)
                meta.WithResponse(op.AlternateStatus, OpenApiResponseMetadata.Json(Reason(op.AlternateStatus), _Registry.For(op.AlternateResponse)));

            OpenApiSchemaMetadata error = _Registry.For(typeof(ErrorResponse));
            if (op.Body != null || op.FreeFormBody || op.Page || op.Filters.Count > 0 || op.TimeRange) meta.WithResponse(400, OpenApiResponseMetadata.Json("Invalid input (ErrorResponse with field and detailCode).", error));
            if (scope.Access != OperationAccessEnum.Anonymous) meta.WithResponse(401, OpenApiResponseMetadata.Json("Not signed in.", error));
            if (scope.Permission != null || scope.Access == OperationAccessEnum.System || scope.SessionOnly) meta.WithResponse(403, OpenApiResponseMetadata.Json("Missing permission (requiredPermission), or an API key credential on a sessions-only route.", error));
            if (hasPathParameter) meta.WithResponse(404, OpenApiResponseMetadata.Json("Not found, or in another tenant.", error));
            meta.WithDefaultResponse(OpenApiResponseMetadata.Json("Error (REST_API.md \"Errors\").", error));
        }

        #endregion

        #region Private-Methods

        private static ApiSchemaRegistry BuildRegistry()
        {
            ApiSchemaRegistry registry = new ApiSchemaRegistry();
            registry.For(typeof(ErrorResponse));
            foreach (ApiOperation op in ApiOperationCatalog.All().Values)
            {
                if (op.Body != null) registry.For(op.Body);
                if (op.AlternateResponse != null) registry.For(op.AlternateResponse);
                if (op.Response == null) continue;
                if (op.Page) registry.PageOf(op.Response);
                else registry.For(op.Response);
            }

            return registry;
        }

        private static OpenApiResponseMetadata SuccessResponse(ApiOperation op)
        {
            if (op.Status == 204 || op.Response == null) return OpenApiResponseMetadata.NoContent();
            OpenApiSchemaMetadata schema = op.Page ? _Registry.PageOf(op.Response) : _Registry.For(op.Response);
            if (op.Array) schema = OpenApiSchemaMetadata.CreateArray(schema);
            return OpenApiResponseMetadata.Json(Reason(op.Status), schema);
        }

        private static void AddListParameters(OpenApiRouteMetadata meta, ApiOperation op)
        {
            meta.WithParameter(OpenApiParameterMetadata.Query("pageNumber", "1-based page. Default 1.", false, OpenApiSchemaMetadata.Integer("int32")));
            meta.WithParameter(OpenApiParameterMetadata.Query("pageSize", "Items per page, 1 to 1000. Default 25.", false, OpenApiSchemaMetadata.Integer("int32")));
            if (op.Sort != null)
            {
                OpenApiSchemaMetadata sortBy = OpenApiSchemaMetadata.String();
                sortBy.Enum = new List<object>(op.Sort.Fields);
                meta.WithParameter(OpenApiParameterMetadata.Query("sortBy", "Sort field. Default " + op.Sort.DefaultField + ".", false, sortBy));
            }

            OpenApiSchemaMetadata sortDir = OpenApiSchemaMetadata.String();
            sortDir.Enum = new List<object> { "asc", "desc" };
            meta.WithParameter(OpenApiParameterMetadata.Query("sortDir", "Sort direction. Default per route.", false, sortDir));
            AddTimeRange(meta, false);
        }

        private static void AddTimeRange(OpenApiRouteMetadata meta, bool required)
        {
            meta.WithParameter(OpenApiParameterMetadata.Query("fromUtc", "Range start, ISO 8601 UTC, inclusive.", required, OpenApiSchemaMetadata.String("date-time")));
            meta.WithParameter(OpenApiParameterMetadata.Query("toUtc", "Range end, ISO 8601 UTC, exclusive.", required, OpenApiSchemaMetadata.String("date-time")));
        }

        private static string PathDescription(string name)
        {
            return name switch
            {
                "machineId" => "Machine id (mch_...).",
                "accountId" => "Account id (acct_...).",
                "userId" => "User id (usr_...).",
                "invitationId" => "Invitation id (inv_...).",
                "provider" => "Billing provider name.",
                _ => "Resource id."
            };
        }

        private static string Reason(int status)
        {
            return status switch
            {
                201 => "Created.",
                202 => "Accepted.",
                _ => "OK."
            };
        }

        #endregion
    }
}
