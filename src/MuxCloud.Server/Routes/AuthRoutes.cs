namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using MuxCloud.Server.Http;
    using WatsonWebserver;
    using WatsonWebserver.Core;

    /// <summary>
    /// Sign up, verification, sign in, refresh, sign out, password reset, and the current user.
    /// </summary>
    public class AuthRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public AuthRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            AuthHandler h = new AuthHandler(Server);
            Add(app, RequestTypeEnum.AuthSignupOptions, "Auth", "What the signup form needs", h.SignupOptionsAsync);
            Add(app, RequestTypeEnum.AuthSignup, "Auth", "Sign up", IpRateLimit.Wrap(Server, "signup", h.SignupAsync), true);
            Add(app, RequestTypeEnum.AuthVerify, "Auth", "Verify email", h.VerifyAsync, true);
            Add(app, RequestTypeEnum.AuthVerifyResend, "Auth", "Resend verification email", h.ResendAsync);
            Add(app, RequestTypeEnum.AuthLogin, "Auth", "Sign in", IpRateLimit.Wrap(Server, "login", h.LoginAsync), true);
            Add(app, RequestTypeEnum.AuthLoginMfa, "Auth", "Finish an MFA sign-in", IpRateLimit.Wrap(Server, "login", h.LoginMfaAsync), true);
            Add(app, RequestTypeEnum.AuthTenant, "Auth", "Select a tenant after sign-in, or switch tenant", IpRateLimit.Wrap(Server, "login", h.TenantAsync), true);
            Add(app, RequestTypeEnum.AuthRefresh, "Auth", "Rotate the refresh token", IpRateLimit.Wrap(Server, "refresh", h.RefreshAsync), true);
            Add(app, RequestTypeEnum.AuthLogout, "Auth", "Sign out", IpRateLimit.Wrap(Server, "logout", h.LogoutAsync));
            Add(app, RequestTypeEnum.AuthPasswordForgot, "Auth", "Email a password reset link", h.ForgotAsync);
            Add(app, RequestTypeEnum.AuthPasswordReset, "Auth", "Reset a password", h.ResetAsync, true);
            Add(app, RequestTypeEnum.AuthMe, "Auth", "Current user, tenant, permissions, and entitlements", h.MeAsync);
            Add(app, RequestTypeEnum.AuthPermissions, "Auth", "Your role and effective permissions in the session's tenant", h.PermissionsAsync);
            Add(app, RequestTypeEnum.RoleList, "Roles", "Built-in roles and their permissions", h.RolesAsync);
        }

        #endregion
    }
}
