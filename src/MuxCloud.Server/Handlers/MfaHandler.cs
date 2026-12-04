namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Threading.Tasks;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// The caller's MFA: status, enrollment with password step-up, confirmation, recovery codes, and turning it off; and
    /// the administrator reset.
    /// </summary>
    public class MfaHandler
    {
        #region Private-Members

        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <exception cref="ArgumentNullException">server is null.</exception>
        public MfaHandler(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// GET /v3.0/api/account/mfa.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task StatusAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            await Api.SendJsonAsync(ctx, rc, 200, await _Server.Sessions.Mfa.StatusAsync(principal.User, ctx.Token).ConfigureAwait(false)).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/account/mfa/enroll: with the password, returns the secret and otpauth URI once.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task EnrollAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            PasswordConfirmRequest request = Api.ReadJson<PasswordConfirmRequest>(ctx, rc);
            MfaEnrollment enrollment = await _Server.Sessions.Mfa.BeginEnrollAsync(principal.User, request.Password, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, enrollment).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/account/mfa/confirm: turns MFA on and returns recovery codes once.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ConfirmAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            MfaCodeRequest request = Api.ReadJson<MfaCodeRequest>(ctx, rc);
            RecoveryCodesResult codes = await _Server.Sessions.Mfa.ConfirmAsync(principal.User, request.Code, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, codes).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/account/mfa/recovery-codes: replace the recovery codes.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task RecoveryCodesAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            MfaCodeRequest request = Api.ReadJson<MfaCodeRequest>(ctx, rc);
            RecoveryCodesResult codes = await _Server.Sessions.Mfa.RegenerateRecoveryCodesAsync(principal.User, request.Code, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, codes).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/account/mfa/disable.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task DisableAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            MfaDisableRequest request = Api.ReadJson<MfaDisableRequest>(ctx, rc);
            await _Server.Sessions.Mfa.DisableAsync(principal.User, request.Password, request.Code, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// DELETE /v3.0/api/admin/users/{id}/mfa: turn a user's MFA off (lost authenticator).
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task AdminResetAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal admin = Api.RequireAdmin(rc);
            User user = await _Server.Database.Users.ReadAsync(Api.PathValue(ctx, "/v3.0/api/admin/users/{id}/mfa", "id"), ctx.Token).ConfigureAwait(false) ?? throw new ResourceNotFoundException("User");
            await _Server.Sessions.Mfa.ResetAsync(user, ctx.Token).ConfigureAwait(false);
            await _Server.Audit.WriteAsync("admin.user.mfa.reset", "success", user.TenantId, admin.User.Id, "user", user.Id, rc.SourceIp, null, ctx.Token).ConfigureAwait(false);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        #endregion
    }
}
