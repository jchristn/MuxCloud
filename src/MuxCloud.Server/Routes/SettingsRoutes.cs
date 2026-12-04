namespace MuxCloud.Server.Routes
{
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
            Add(app, HttpMethod.GET, "/v3.0/api/admin/settings", true, "Admin", "Effective settings (secrets masked)", h.GetAsync);
            Add(app, HttpMethod.GET, "/v3.0/api/admin/settings/fields", true, "Admin", "Settings field metadata", h.FieldsAsync);
            Add(app, HttpMethod.PUT, "/v3.0/api/admin/settings", true, "Admin", "Update settings (per-field errors, secrets kept unless replaced)", h.UpdateAsync, skipBodyCapture: true);
            Add(app, HttpMethod.POST, "/v3.0/api/admin/restart", true, "Admin", "Restart the server", h.RestartAsync);
        }

        #endregion
    }
}
