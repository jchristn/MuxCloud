namespace Test.Shared.RouteCoverage
{
    using System;
    using System.Collections.Generic;
    using System.Net;

    /// <summary>
    /// One wrong-tenant request in the route coverage gate: the caller, signed in to their own tenant, names a record
    /// of the other tenant in the path, query, or body, and the route must refuse it with <see cref="Expected"/>
    /// without touching the record. Built fluently: <c>WrongTenantProbe.Expect(404, "...").Path("id", ...)</c>.
    /// Thread safety: build once, then read only.
    /// </summary>
    public sealed class WrongTenantProbe
    {
        #region Public-Members

        /// <summary>
        /// What the probe tries, for failure messages. Never null.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Status the route must answer.
        /// </summary>
        public HttpStatusCode Expected { get; }

        /// <summary>
        /// Path parameters the probe fills from the world. A parameter not listed here is the caller's own tenant for the
        /// {id} of a /tenants/{id} route, and an id that matches nothing otherwise.
        /// </summary>
        public IReadOnlyDictionary<string, WorldResourceEnum> PathParameters
        {
            get { return _PathParameters; }
        }

        /// <summary>
        /// Query parameters the probe fills from the world.
        /// </summary>
        public IReadOnlyDictionary<string, WorldResourceEnum> QueryParameters
        {
            get { return _QueryParameters; }
        }

        /// <summary>
        /// Literal query string appended after the world parameters, without a leading '?' or '&amp;'; empty for none.
        /// </summary>
        public string ExtraQuery { get; private set; } = String.Empty;

        /// <summary>
        /// Builds the JSON body from the world, or null to send the gate's generic body (every field a route might read,
        /// with values that name nothing of the other tenant).
        /// </summary>
        public Func<RouteCoverageWorld, object>? Body { get; private set; } = null;

        /// <summary>
        /// Whether the probe is sent without a session (an anonymous route that authenticates by password).
        /// </summary>
        public bool Anonymous { get; private set; } = false;

        /// <summary>
        /// Text the response body must contain, or null to check the status only.
        /// </summary>
        public string? BodyContains { get; private set; } = null;

        #endregion

        #region Private-Members

        private readonly Dictionary<string, WorldResourceEnum> _PathParameters = new Dictionary<string, WorldResourceEnum>(StringComparer.Ordinal);
        private readonly Dictionary<string, WorldResourceEnum> _QueryParameters = new Dictionary<string, WorldResourceEnum>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        private WrongTenantProbe(HttpStatusCode expected, string description)
        {
            Expected = expected;
            Description = description;
        }

        /// <summary>
        /// Start a probe.
        /// </summary>
        /// <param name="expected">Status the route must answer.</param>
        /// <param name="description">What the probe tries.</param>
        /// <returns>The probe, for chaining.</returns>
        /// <exception cref="ArgumentNullException">description is null.</exception>
        public static WrongTenantProbe Expect(HttpStatusCode expected, string description)
        {
            ArgumentNullException.ThrowIfNull(description);
            return new WrongTenantProbe(expected, description);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Fill a path parameter from the world.
        /// </summary>
        /// <param name="name">Parameter name in the route template, without braces.</param>
        /// <param name="resource">Record.</param>
        /// <returns>The probe, for chaining.</returns>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        public WrongTenantProbe Path(string name, WorldResourceEnum resource)
        {
            ArgumentNullException.ThrowIfNull(name);
            _PathParameters[name] = resource;
            return this;
        }

        /// <summary>
        /// Fill a query parameter from the world.
        /// </summary>
        /// <param name="name">Query parameter name.</param>
        /// <param name="resource">Record.</param>
        /// <returns>The probe, for chaining.</returns>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        public WrongTenantProbe Query(string name, WorldResourceEnum resource)
        {
            ArgumentNullException.ThrowIfNull(name);
            _QueryParameters[name] = resource;
            return this;
        }

        /// <summary>
        /// Append a literal query string.
        /// </summary>
        /// <param name="query">Query, such as "bucketMinutes=1"; null means none.</param>
        /// <returns>The probe, for chaining.</returns>
        public WrongTenantProbe Literal(string? query)
        {
            ExtraQuery = query ?? String.Empty;
            return this;
        }

        /// <summary>
        /// Send this body instead of the generic one.
        /// </summary>
        /// <param name="body">Body factory.</param>
        /// <returns>The probe, for chaining.</returns>
        /// <exception cref="ArgumentNullException">body is null.</exception>
        public WrongTenantProbe WithBody(Func<RouteCoverageWorld, object> body)
        {
            Body = body ?? throw new ArgumentNullException(nameof(body));
            return this;
        }

        /// <summary>
        /// Send the probe without a session.
        /// </summary>
        /// <returns>The probe, for chaining.</returns>
        public WrongTenantProbe WithoutSession()
        {
            Anonymous = true;
            return this;
        }

        /// <summary>
        /// Require text in the response body.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>The probe, for chaining.</returns>
        /// <exception cref="ArgumentNullException">text is null.</exception>
        public WrongTenantProbe Containing(string text)
        {
            BodyContains = text ?? throw new ArgumentNullException(nameof(text));
            return this;
        }

        #endregion
    }
}
