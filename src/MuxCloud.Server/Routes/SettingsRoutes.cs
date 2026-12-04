namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using WatsonWebserver;
    using WatsonWebserver.Core;

    /// <summary>
    /// Runtime settings: read, field metadata, update, and restart.
    /// </summary>
    public class SettingsRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public SettingsRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            SettingsHandler h = new SettingsHandler(Server);
            Add(app, RequestTypeEnum.AdminSettingsRead, "Admin", "Effective settings (secrets masked)", h.GetAsync);
            Add(app, RequestTypeEnum.AdminSettingsFields, "Admin", "Settings field metadata", h.FieldsAsync);
            Add(app, RequestTypeEnum.AdminSettingsUpdate, "Admin", "Update settings (per-field errors, secrets kept unless replaced)", h.UpdateAsync, skipBodyCapture: true);
            Add(app, RequestTypeEnum.AdminRestart, "Admin", "Restart the server", h.RestartAsync);
        }

        #endregion
    }
}
