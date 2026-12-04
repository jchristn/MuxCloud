namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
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
            Add(app, RequestTypeEnum.AuditList, "Audit", "Audit records of the session's tenant (system administrators: every tenant, or tenantId)", h.ListAsync);
            Add(app, RequestTypeEnum.AuditRead, "Audit", "Read an audit record", h.GetAsync);
            Add(app, RequestTypeEnum.AuditDelete, "Audit", "Delete an audit record", h.DeleteAsync);
            Add(app, RequestTypeEnum.AuditDeleteByFilter, "Audit", "Delete audit records by filter", h.DeleteByFilterAsync);
        }

        #endregion
    }
}
