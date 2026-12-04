namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using WatsonWebserver;
    using WatsonWebserver.Core;

    /// <summary>
    /// System administration.
    /// </summary>
    public class AdminRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public AdminRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            AdminHandler h = new AdminHandler(Server);
            Add(app, RequestTypeEnum.AdminStats, "Admin", "Service statistics", h.StatsAsync);
            Add(app, RequestTypeEnum.AdminUserList, "Admin", "List users", h.UsersAsync);
            // The password routes are registered before the {id} routes so the longer paths match first.
            Add(app, RequestTypeEnum.AdminUserPasswordSet, "Admin", "Set a user's password (no email)", h.SetUserPasswordAsync);
            Add(app, RequestTypeEnum.AdminUserPasswordReset, "Admin", "Email a user a password reset link", h.SendUserPasswordResetAsync);
            Add(app, RequestTypeEnum.AdminUserRead, "Admin", "Read a user", h.UserAsync);
            Add(app, RequestTypeEnum.AdminUserUpdate, "Admin", "Update a user", h.UpdateUserAsync);
            Add(app, RequestTypeEnum.AdminUserDelete, "Admin", "Delete a user", h.DeleteUserAsync);
            Add(app, RequestTypeEnum.AdminMachineList, "Admin", "List all machines", h.MachinesAsync);
            Add(app, RequestTypeEnum.AdminPlanList, "Admin", "List all plans", h.PlansAsync);
            Add(app, RequestTypeEnum.AdminPlanCreate, "Admin", "Create a plan", h.CreatePlanAsync);
            Add(app, RequestTypeEnum.AdminPlanUpdate, "Admin", "Update a plan", h.UpdatePlanAsync);
            Add(app, RequestTypeEnum.AdminOverrideList, "Admin", "List entitlement overrides", h.OverridesAsync);
            Add(app, RequestTypeEnum.AdminOverrideCreate, "Admin", "Create an entitlement override", h.CreateOverrideAsync);
            Add(app, RequestTypeEnum.AdminOverrideDelete, "Admin", "Delete an entitlement override", h.DeleteOverrideAsync);
            Add(app, RequestTypeEnum.AdminEmailTest, "Admin", "Send a test email", h.EmailTestAsync);
        }

        #endregion
    }
}
