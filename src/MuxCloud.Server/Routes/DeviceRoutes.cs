namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using WatsonWebserver;
    using WatsonWebserver.Core;

    /// <summary>
    /// Push device registration for the mobile app.
    /// </summary>
    public class DeviceRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public DeviceRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            DeviceHandler h = new DeviceHandler(Server);
            Add(app, RequestTypeEnum.DeviceRegister, "Devices", "Register a push device", h.RegisterAsync, true);
            Add(app, RequestTypeEnum.DeviceList, "Devices", "List push devices", h.ListAsync);
            Add(app, RequestTypeEnum.DeviceDelete, "Devices", "Remove a push device", h.DeleteAsync);
        }

        #endregion
    }
}
