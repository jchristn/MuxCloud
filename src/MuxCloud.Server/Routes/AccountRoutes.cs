namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using WatsonWebserver;
    using WatsonWebserver.Core;

    /// <summary>
    /// The current user's profile, password, sessions, and account deletion.
    /// </summary>
    public class AccountRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public AccountRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            AccountHandler h = new AccountHandler(Server);
            Add(app, RequestTypeEnum.AccountRead, "Account", "Read profile", h.GetAsync);
            Add(app, RequestTypeEnum.AccountUpdate, "Account", "Update profile", h.UpdateAsync);
            Add(app, RequestTypeEnum.AccountDelete, "Account", "Delete account", h.DeleteAsync, true);
            Add(app, RequestTypeEnum.AccountPassword, "Account", "Change password", h.PasswordAsync, true);
            Add(app, RequestTypeEnum.AccountSessionList, "Account", "List sessions", h.SessionsAsync);
            Add(app, RequestTypeEnum.AccountSessionRevoke, "Account", "Revoke a session", h.RevokeSessionAsync);
        }

        #endregion
    }
}
