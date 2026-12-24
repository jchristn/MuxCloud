namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using MuxCloud.Core;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Core.Settings;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// Sign up, verification, sign in, refresh, sign out, password reset, and the current user.
    /// </summary>
    public class AuthHandler
    {
        #region Private-Members

        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public AuthHandler(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// POST /v3.0/api/auth/signup.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task SignupAsync(HttpContextBase ctx, RequestContext rc)
        {
            SignupRequest request = Api.ReadJson<SignupRequest>(ctx, rc);
            request.Locale = SupportedLocales.TryNormalize(request.Locale) ?? SupportedLocales.FromAcceptLanguage(ctx.Request.RetrieveHeaderValue("Accept-Language")) ?? SupportedLocales.Default;
            User user = await _Server.Signups.SignupAsync(request, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 201, new SignupResponse { UserId = user.Id, Email = user.Email, Status = user.EmailVerifiedUtc == null ? "pending_verification" : "active" }).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/auth/signup.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public Task SignupOptionsAsync(HttpContextBase ctx, RequestContext rc)
        {
            SignupSettings signup = _Server.Settings.Signup;
            return Api.SendJsonAsync(ctx, rc, 200, new SignupOptionsResponse { CaptchaSiteKey = signup.CaptchaEnabled ? signup.CaptchaSiteKey : null });
        }

        /// <summary>
        /// POST /v3.0/api/auth/verify.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task VerifyAsync(HttpContextBase ctx, RequestContext rc)
        {
            TokenRequest request = Api.ReadJson<TokenRequest>(ctx, rc);
            User user = await _Server.Signups.VerifyEmailAsync(request.Token, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, new VerifiedResponse { Email = user.Email }).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/auth/verify/resend.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ResendAsync(HttpContextBase ctx, RequestContext rc)
        {
            EmailRequest request = Api.ReadJson<EmailRequest>(ctx, rc);
            await _Server.Signups.ResendVerificationAsync(request.Email, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 202, new AcceptedResponse()).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/auth/login.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task LoginAsync(HttpContextBase ctx, RequestContext rc)
        {
            LoginRequest request = Api.ReadJson<LoginRequest>(ctx, rc);
            LoginResult result = await _Server.Sessions.LoginAsync(request, rc.SourceIp, rc.UserAgent, ctx.Token).ConfigureAwait(false);
            await SendOutcomeAsync(ctx, rc, result, request.Client).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/auth/login/mfa: finish an MFA sign-in with an authenticator or recovery code.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">400 InvalidToken or InvalidMfaCode, 403, 429.</exception>
        public async Task LoginMfaAsync(HttpContextBase ctx, RequestContext rc)
        {
            LoginMfaRequest request = Api.ReadJson<LoginMfaRequest>(ctx, rc);
            LoginResult result = await _Server.Sessions.LoginMfaAsync(request, rc.SourceIp, rc.UserAgent, ctx.Token).ConfigureAwait(false);
            await SendOutcomeAsync(ctx, rc, result, request.Client).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/auth/tenant: with tenantSelectionToken, pick the tenant after sign-in; signed in, switch to
        /// another tenant (a new session there; the current one is revoked).
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">400 Required or InvalidToken, 401 without a token or session, 403 when not a member or for an API key credential.</exception>
        public async Task TenantAsync(HttpContextBase ctx, RequestContext rc)
        {
            TenantSelectRequest request = Api.ReadJson<TenantSelectRequest>(ctx, rc);
            LoginResult result;
            if (!String.IsNullOrWhiteSpace(request.TenantSelectionToken))
            {
                result = await _Server.Sessions.SelectTenantAsync(request.TenantSelectionToken, request.TenantId, request.Client, request.DeviceName, rc.SourceIp, rc.UserAgent, ctx.Token).ConfigureAwait(false);
            }
            else
            {
                AuthenticatedPrincipal principal = Api.RequireUser(rc);
                if (principal.Credential != null) throw new AccessDeniedException("API key credentials are bound to one tenant.") { RequiredPermission = "session", TenantId = principal.TenantId };
                result = await _Server.Sessions.SwitchTenantAsync(principal, request.TenantId, rc.SourceIp, rc.UserAgent, ctx.Token).ConfigureAwait(false);
            }

            await SendOutcomeAsync(ctx, rc, result, result.Session.Client).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/auth/permissions: the caller's role and effective permissions in the session's tenant.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">401.</exception>
        public async Task PermissionsAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            await Api.SendJsonAsync(ctx, rc, 200, TenancyDtoMapper.ToDto(principal.Access)).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/roles: the built-in roles and what each allows.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task RolesAsync(HttpContextBase ctx, RequestContext rc)
        {
            Api.RequireUser(rc);
            PagedResult<Role> roles = await _Server.Database.Roles.EnumerateRolesAsync(ListQueryParser.Parse(ctx, ListSorts.Roles), ctx.Token).ConfigureAwait(false);
            IReadOnlyList<PermissionGrant> grants = await _Server.Sessions.Authorization.GrantsAsync(ctx.Token).ConfigureAwait(false);
            List<RoleDto> items = TenancyDtoMapper.ToDtos(roles.Items, grants);
            await Api.SendJsonAsync(ctx, rc, 200, new PagedResult<RoleDto> { Items = items, PageNumber = roles.PageNumber, PageSize = roles.PageSize, TotalCount = roles.TotalCount }).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/auth/refresh.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">403 when a cookie refresh comes from a disallowed origin.</exception>
        public async Task RefreshAsync(HttpContextBase ctx, RequestContext rc)
        {
            RefreshRequest request = Api.ReadJson<RefreshRequest>(ctx, rc);
            bool fromBody = !String.IsNullOrWhiteSpace(request.RefreshToken);
            string? token = fromBody ? request.RefreshToken : Cookies.Read(ctx.Request.RetrieveHeaderValue("Cookie"), Constants.RefreshCookieName);
            if (!fromBody && !_Server.Origins.IsAllowed(rc.Origin)) throw new AccessDeniedException(ErrorCodes.OriginNotAllowed, "Cookie refreshes must come from " + _Server.Settings.Server.PublicUrl + ".");
            LoginResult result = await _Server.Sessions.RefreshAsync(token, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await SendLoginAsync(ctx, rc, result, fromBody).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/auth/logout.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task LogoutAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            await _Server.Sessions.RevokeSessionAsync(principal.Session, "signed out", rc.SourceIp, ctx.Token).ConfigureAwait(false);
            foreach (string cookie in Cookies.Clear(_Server.Origins.SecureCookies)) ctx.Response.Headers.Add("Set-Cookie", cookie);
            await Api.SendNoContentAsync(ctx).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/auth/password/forgot.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ForgotAsync(HttpContextBase ctx, RequestContext rc)
        {
            EmailRequest request = Api.ReadJson<EmailRequest>(ctx, rc);
            await _Server.Passwords.ForgotPasswordAsync(request.Email, rc.SourceIp, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 202, new AcceptedResponse()).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/auth/password/reset.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task ResetAsync(HttpContextBase ctx, RequestContext rc)
        {
            ResetPasswordRequest request = Api.ReadJson<ResetPasswordRequest>(ctx, rc);
            await _Server.Passwords.ResetPasswordAsync(request.Token, request.Password, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, new ResetResponse()).ConfigureAwait(false);
        }

        /// <summary>
        /// GET /v3.0/api/auth/me.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public async Task MeAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal principal = Api.RequireUser(rc);
            EffectiveEntitlements entitlements = await _Server.Entitlements.GetAsync(principal.AccountId, ctx.Token).ConfigureAwait(false);
            TenantMembership? membership = await _Server.Database.Memberships.ReadAsync(principal.TenantId, principal.User.Id, ctx.Token).ConfigureAwait(false);
            await Api.SendJsonAsync(ctx, rc, 200, new MeResponse
            {
                User = DtoMapper.ToDto(principal.User),
                SessionId = principal.Session.Id,
                Entitlements = entitlements,
                Tenant = TenancyDtoMapper.ToDto(principal.Access, membership?.CreatedUtc ?? principal.User.CreatedUtc),
                Permissions = TenancyDtoMapper.ToDto(principal.Access).Permissions
            }).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private async Task SendOutcomeAsync(HttpContextBase ctx, RequestContext rc, LoginResult result, string? client)
        {
            if (result.Status == LoginStatus.MfaRequired)
            {
                await Api.SendJsonAsync(ctx, rc, 202, new MfaRequiredResponse { MfaToken = result.StepToken ?? String.Empty, ExpiresUtc = result.StepTokenExpiresUtc ?? DateTime.UtcNow }).ConfigureAwait(false);
                return;
            }

            if (result.Status == LoginStatus.TenantSelectionRequired)
            {
                await Api.SendJsonAsync(ctx, rc, 200, new LoginResponse
                {
                    Status = result.Status,
                    SessionId = String.Empty,
                    User = DtoMapper.ToDto(result.User),
                    Tenants = result.Tenants.Select(TenancyDtoMapper.ToDto).ToList(),
                    TenantSelectionToken = result.StepToken,
                    TenantSelectionExpiresUtc = result.StepTokenExpiresUtc
                }).ConfigureAwait(false);
                return;
            }

            await SendLoginAsync(ctx, rc, result, String.Equals(client, "mobile", StringComparison.OrdinalIgnoreCase)).ConfigureAwait(false);
        }

        private async Task SendLoginAsync(HttpContextBase ctx, RequestContext rc, LoginResult result, bool tokensInBody)
        {
            LoginResponse response = new LoginResponse
            {
                Status = LoginStatus.Authenticated,
                Tenant = result.Tenant == null ? null : TenancyDtoMapper.ToDto(result.Tenant),
                Tenants = result.Tenants.Select(TenancyDtoMapper.ToDto).ToList(),
                SessionId = result.Session.Id,
                User = DtoMapper.ToDto(result.User),
                AccessTokenExpiresUtc = result.AccessTokenExpiresUtc,
                RefreshTokenExpiresUtc = result.RefreshTokenExpiresUtc
            };
            if (tokensInBody)
            {
                response.AccessToken = result.AccessToken;
                response.RefreshToken = result.RefreshToken;
            }
            else
            {
                bool secure = _Server.Origins.SecureCookies;
                ctx.Response.Headers.Add("Set-Cookie", Cookies.Session(result.AccessToken, (int)Math.Max(0, (result.AccessTokenExpiresUtc - DateTime.UtcNow).TotalSeconds), secure));
                ctx.Response.Headers.Add("Set-Cookie", Cookies.Refresh(result.RefreshToken, (int)Math.Max(0, (result.RefreshTokenExpiresUtc - DateTime.UtcNow).TotalSeconds), secure));
            }

            await Api.SendJsonAsync(ctx, rc, 200, response).ConfigureAwait(false);
        }

        #endregion
    }
}
