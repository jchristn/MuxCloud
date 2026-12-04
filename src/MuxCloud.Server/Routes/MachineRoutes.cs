namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using MuxCloud.Server.Http;
    using WatsonWebserver;
    using WatsonWebserver.Core;

    /// <summary>
    /// Machine enrollment and management.
    /// </summary>
    public class MachineRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public MachineRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            MachineHandler h = new MachineHandler(Server);
            Add(app, RequestTypeEnum.MachineEnroll, "Machines", "Enroll a machine", IpRateLimit.Wrap(Server, "enroll", h.EnrollAsync), true);
            Add(app, RequestTypeEnum.MachineSignOut, "Machines", "A machine signs itself out", IpRateLimit.Wrap(Server, "machine-sign-out", h.SignOutAsync), true);
            Add(app, RequestTypeEnum.MachineList, "Machines", "List machines", h.ListAsync);
            Add(app, RequestTypeEnum.MachineSummary, "Machines", "Machine counts", h.SummaryAsync);
            Add(app, RequestTypeEnum.MachineRead, "Machines", "Read a machine", h.GetAsync);
            Add(app, RequestTypeEnum.MachineRename, "Machines", "Rename a machine", h.RenameAsync);
            Add(app, RequestTypeEnum.MachineDelete, "Machines", "Delete a machine", h.DeleteAsync);
            Add(app, RequestTypeEnum.MachineRevoke, "Machines", "Revoke a machine", h.RevokeAsync);
            Add(app, RequestTypeEnum.MachineConnections, "Machines", "Connection history", h.ConnectionsAsync);
        }

        #endregion
    }
}
