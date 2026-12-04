namespace MuxCloud.Server.Routes
{
    using MuxCloud.Server.Handlers;
    using WatsonWebserver;
    using WatsonWebserver.Core;

    /// <summary>
    /// The tenant-scoped audit store.
    /// </summary>
    public class AuditRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public AuditRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            AuditHandler h = new AuditHandler(Server);
            Add(app, HttpMethod.GET, "/v3.0/api/audit", true, "Audit", "Audit records (own tenant; administrators: every tenant or tenantId)", h.ListAsync);
            Add(app, HttpMethod.GET, "/v3.0/api/audit/{id}", true, "Audit", "Read an audit record", h.GetAsync);
            Add(app, HttpMethod.DELETE, "/v3.0/api/audit/{id}", true, "Audit", "Delete an audit record (administrators)", h.DeleteAsync);
            Add(app, HttpMethod.DELETE, "/v3.0/api/audit", true, "Audit", "Delete audit records by filter (administrators)", h.DeleteByFilterAsync);
        }

        #endregion
    }
}
