namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using WatsonWebserver;

    /// <summary>
    /// The invitations inbox, API key credentials, and MFA.
    /// </summary>
    public class SecurityRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public SecurityRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            InvitationHandler inbox = new InvitationHandler(Server);
            Add(app, RequestTypeEnum.InboxList, "Invitations", "Pending invitations sent to you", inbox.ListAsync);
            Add(app, RequestTypeEnum.InboxAccept, "Invitations", "Accept an invitation", inbox.AcceptAsync);
            Add(app, RequestTypeEnum.InboxDecline, "Invitations", "Decline an invitation", inbox.DeclineAsync);

            CredentialHandler credentials = new CredentialHandler(Server);
            Add(app, RequestTypeEnum.CredentialCreate, "Credentials", "Create an API key credential (secret shown once)", credentials.CreateAsync, true);
            Add(app, RequestTypeEnum.CredentialList, "Credentials", "List your API key credentials", credentials.ListAsync);
            Add(app, RequestTypeEnum.CredentialRead, "Credentials", "Read an API key credential", credentials.GetAsync);
            Add(app, RequestTypeEnum.CredentialRevoke, "Credentials", "Revoke an API key credential", credentials.RevokeAsync);
            Add(app, RequestTypeEnum.AdminCredentialList, "Admin", "List API key credentials of every tenant", credentials.AdminListAsync);
            Add(app, RequestTypeEnum.AdminCredentialRevoke, "Admin", "Revoke any API key credential", credentials.AdminRevokeAsync);

            MfaHandler mfa = new MfaHandler(Server);
            Add(app, RequestTypeEnum.MfaStatus, "Mfa", "MFA state", mfa.StatusAsync);
            Add(app, RequestTypeEnum.MfaEnroll, "Mfa", "Start MFA enrollment (password)", mfa.EnrollAsync, true);
            Add(app, RequestTypeEnum.MfaConfirm, "Mfa", "Confirm MFA enrollment (recovery codes shown once)", mfa.ConfirmAsync, true);
            Add(app, RequestTypeEnum.MfaRecoveryCodes, "Mfa", "Replace the recovery codes", mfa.RecoveryCodesAsync, true);
            Add(app, RequestTypeEnum.MfaDisable, "Mfa", "Turn MFA off (password and code)", mfa.DisableAsync, true);
            Add(app, RequestTypeEnum.AdminUserMfaReset, "Admin", "Turn a user's MFA off", mfa.AdminResetAsync);
        }

        #endregion
    }
}
