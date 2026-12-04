namespace Test.Shared
{
    using System;
    using System.Net;
    using System.Net.Http;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Server.Http;

    /// <summary>
    /// HTTP steps the tenancy, credential, and MFA suites share.
    /// </summary>
    public static class TenancyFlows
    {
        #region Public-Methods

        /// <summary>
        /// Create a team tenant owned by the caller.
        /// </summary>
        /// <param name="owner">Signed-in client.</param>
        /// <param name="name">Tenant name.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The tenant.</returns>
        public static async Task<TenantDto> CreateTeamAsync(HttpClient owner, string name, CancellationToken token)
        {
            HttpResponseMessage response = await owner.PostAsync("/v3.0/api/tenants", ServerFixture.Json(new RenameRequest { Name = name }), token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.Created, response.StatusCode, "tenant created");
            return await ServerFixture.ReadAsync<TenantDto>(response, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Invite an email into a tenant.
        /// </summary>
        /// <param name="owner">Client signed in to the tenant.</param>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="email">Invitee.</param>
        /// <param name="role">Role.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The invitation.</returns>
        public static async Task<InvitationDto> InviteAsync(HttpClient owner, string tenantId, string email, string role, CancellationToken token)
        {
            HttpResponseMessage response = await owner.PostAsync("/v3.0/api/tenants/" + tenantId + "/invitations", ServerFixture.Json(new InvitationCreateRequest { Email = email, Role = role }), token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.Created, response.StatusCode, "invitation created");
            return await ServerFixture.ReadAsync<InvitationDto>(response, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Invite an existing verified user, accept from their inbox, and sign them in to the tenant.
        /// </summary>
        /// <param name="f">Fixture.</param>
        /// <param name="owner">Client signed in to the tenant with invitations.manage.</param>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="email">Invitee email.</param>
        /// <param name="password">Invitee password.</param>
        /// <param name="role">Role.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The invitee's login in the tenant.</returns>
        public static async Task<LoginResponse> JoinAsync(ServerFixture f, HttpClient owner, string tenantId, string email, string password, string role, CancellationToken token)
        {
            InvitationDto invitation = await InviteAsync(owner, tenantId, email, role, token).ConfigureAwait(false);
            LoginResponse home = await f.MobileLoginAsync(email, password, token, (await HomeTenantAsync(f, email, token).ConfigureAwait(false))).ConfigureAwait(false);
            using (HttpClient invitee = f.BearerClient(home.AccessToken))
            {
                TestAssert.Equal(HttpStatusCode.OK, (await invitee.PostAsync("/v3.0/api/invitations/" + invitation.Id + "/accept", null, token).ConfigureAwait(false)).StatusCode, "invitation accepted");
            }

            return await f.MobileLoginAsync(email, password, token, tenantId).ConfigureAwait(false);
        }

        /// <summary>
        /// Switch a signed-in mobile client to another tenant.
        /// </summary>
        /// <param name="client">Client signed in with a bearer token.</param>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The new login, with tokens for the tenant.</returns>
        public static async Task<LoginResponse> SwitchAsync(HttpClient client, string tenantId, CancellationToken token)
        {
            HttpResponseMessage response = await client.PostAsync("/v3.0/api/auth/tenant", ServerFixture.Json(new TenantSelectRequest { TenantId = tenantId }), token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, "switched tenant");
            return await ServerFixture.ReadAsync<LoginResponse>(response, token).ConfigureAwait(false);
        }

        /// <summary>
        /// A user's personal tenant id.
        /// </summary>
        /// <param name="f">Fixture.</param>
        /// <param name="email">Email.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenant id.</returns>
        public static async Task<string> HomeTenantAsync(ServerFixture f, string email, CancellationToken token)
        {
            User user = await f.Server.Database.Users.ReadByEmailAsync(email, token).ConfigureAwait(false) ?? throw new InvalidOperationException("No user " + email + ".");
            return user.TenantId;
        }

        /// <summary>
        /// Send a request signed with an API key credential.
        /// </summary>
        /// <param name="client">Client without credentials.</param>
        /// <param name="method">Method.</param>
        /// <param name="pathAndQuery">Path with an optional query string.</param>
        /// <param name="body">JSON body, or null.</param>
        /// <param name="accessKey">Access key.</param>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="dateUtc">Signing time.</param>
        /// <param name="nonce">Nonce, 16 to 128 characters.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Response.</returns>
        public static Task<HttpResponseMessage> SignedAsync(HttpClient client, HttpMethod method, string pathAndQuery, string? body, string accessKey, string secretKey, DateTime dateUtc, string nonce, CancellationToken token)
        {
            int q = pathAndQuery.IndexOf('?');
            string path = q < 0 ? pathAndQuery : pathAndQuery.Substring(0, q);
            string query = q < 0 ? String.Empty : pathAndQuery.Substring(q + 1);
            byte[] bytes = Encoding.UTF8.GetBytes(body ?? String.Empty);
            string date = dateUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
            HttpRequestMessage request = new HttpRequestMessage(method, pathAndQuery);
            if (body != null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            request.Headers.Add(CredentialAuthenticator.AccessKeyHeader, accessKey);
            request.Headers.Add(CredentialAuthenticator.DateHeader, date);
            request.Headers.Add(CredentialAuthenticator.NonceHeader, nonce);
            request.Headers.Add(CredentialAuthenticator.SignatureHeader, CredentialAuthenticator.Sign(secretKey, CredentialAuthenticator.Canonical(method.Method, path, query, date, nonce, bytes)));
            return client.SendAsync(request, token);
        }

        /// <summary>
        /// A new random nonce.
        /// </summary>
        /// <returns>32 hexadecimal characters.</returns>
        public static string Nonce()
        {
            return Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        }

        /// <summary>
        /// Whether a JSON list body names an id.
        /// </summary>
        /// <param name="response">Response.</param>
        /// <param name="id">Id.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the id appears.</returns>
        public static async Task<bool> MentionsAsync(HttpResponseMessage response, string id, CancellationToken token)
        {
            string text = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            return text.Contains(id, StringComparison.Ordinal);
        }

        #endregion
    }
}
