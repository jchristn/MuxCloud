namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Server.Http;
    using Touchstone.Core;

    /// <summary>
    /// API key credentials (ENDPOINT_SYNC_PLAN.md P3.9): the secret is shown once and listed by its last four
    /// characters; secret-header and signed requests; clock skew; nonce replay; tenant binding; session-only routes;
    /// revocation and expiry.
    /// </summary>
    public static class CredentialSuites
    {
        #region Private-Members

        private const string _Bob = "bob@example.com";
        private const string _Password = "tenant password 123";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Credential suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Credential()
        {
            const string suite = "Credential";
            return new TestSuiteDescriptor(suite, "API key credentials", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "ShowOnce", "The secret key is returned only at creation; lists and reads show the access key and the last four characters", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient b = await SignedInAsync(f, token).ConfigureAwait(false))
                    {
                        HttpResponseMessage response = await b.PostAsync("/v3.0/api/account/credentials", ServerFixture.Json(new CredentialCreateRequest { Name = "ci" }), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.Created, response.StatusCode, "created");
                        CredentialCreatedResponse created = await ServerFixture.ReadAsync<CredentialCreatedResponse>(response, token).ConfigureAwait(false);
                        TestAssert.True(created.SecretKey.Length >= 32 && created.Credential.AccessKey.Length > 0, "keys issued");
                        TestAssert.Equal(created.SecretKey.Substring(created.SecretKey.Length - 4), created.Credential.SecretLast4, "last four");
                        string list = await (await b.GetAsync("/v3.0/api/account/credentials", token).ConfigureAwait(false)).Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        string read = await (await b.GetAsync("/v3.0/api/account/credentials/" + created.Credential.Id, token).ConfigureAwait(false)).Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        TestAssert.True(list.Contains(created.Credential.AccessKey, StringComparison.Ordinal) && !list.Contains(created.SecretKey, StringComparison.Ordinal), "list hides the secret");
                        TestAssert.True(read.Contains(created.Credential.SecretLast4, StringComparison.Ordinal) && !read.Contains(created.SecretKey, StringComparison.Ordinal), "read hides the secret");
                        Credential stored = (await f.Server.Database.Credentials.ReadAsync(created.Credential.Id, token).ConfigureAwait(false))!;
                        TestAssert.True(!stored.SecretEncrypted.Contains(created.SecretKey, StringComparison.Ordinal), "stored encrypted");
                        TestAssert.Equal(HttpStatusCode.BadRequest, (await b.PostAsync("/v3.0/api/account/credentials", ServerFixture.Json(new CredentialCreateRequest { Name = "old", ExpiresUtc = DateTime.UtcNow.AddDays(-1) }), token).ConfigureAwait(false)).StatusCode, "expiry in the past refused");
                    }
                }),
                Cases.Async(suite, "SecretHeader", "The access key with the secret key authenticates in the credential's tenant; a wrong secret or a browser Origin does not", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient b = await SignedInAsync(f, token).ConfigureAwait(false))
                    using (HttpClient anon = f.BearerClient(null))
                    {
                        CredentialCreatedResponse created = await CreateAsync(b, token).ConfigureAwait(false);
                        HttpResponseMessage me = await anon.SendAsync(Keyed(HttpMethod.Get, "/v3.0/api/auth/me", created.Credential.AccessKey, created.SecretKey), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.OK, me.StatusCode, "authenticated");
                        TestAssert.Equal(created.Credential.TenantId, (await ServerFixture.ReadAsync<MeResponse>(me, token).ConfigureAwait(false)).Tenant.TenantId, "credential tenant");
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await anon.SendAsync(Keyed(HttpMethod.Get, "/v3.0/api/auth/me", created.Credential.AccessKey, created.SecretKey + "x"), token).ConfigureAwait(false)).StatusCode, "wrong secret");
                        HttpRequestMessage browser = Keyed(HttpMethod.Get, "/v3.0/api/auth/me", created.Credential.AccessKey, created.SecretKey);
                        browser.Headers.Add("Origin", f.Settings.Server.PublicUrl);
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await anon.SendAsync(browser, token).ConfigureAwait(false)).StatusCode, "never from a browser");
                        TestAssert.Equal(HttpStatusCode.NotFound, (await anon.SendAsync(Keyed(HttpMethod.Get, "/v3.0/api/tenants/ten_other", created.Credential.AccessKey, created.SecretKey), token).ConfigureAwait(false)).StatusCode, "bound to its tenant");
                        HttpRequestMessage switching = Keyed(HttpMethod.Post, "/v3.0/api/auth/tenant", created.Credential.AccessKey, created.SecretKey);
                        switching.Content = ServerFixture.Json(new TenantSelectRequest { TenantId = created.Credential.TenantId });
                        TestAssert.Equal(HttpStatusCode.Forbidden, (await anon.SendAsync(switching, token).ConfigureAwait(false)).StatusCode, "cannot switch tenant");
                        TestAssert.Equal(HttpStatusCode.Forbidden, (await anon.SendAsync(Keyed(HttpMethod.Get, "/v3.0/api/account/sessions", created.Credential.AccessKey, created.SecretKey), token).ConfigureAwait(false)).StatusCode, "session-only route refused");
                        HttpRequestMessage minting = Keyed(HttpMethod.Post, "/v3.0/api/account/credentials", created.Credential.AccessKey, created.SecretKey);
                        minting.Content = ServerFixture.Json(new CredentialCreateRequest { Name = "child" });
                        TestAssert.Equal(HttpStatusCode.Forbidden, (await anon.SendAsync(minting, token).ConfigureAwait(false)).StatusCode, "a credential cannot mint credentials");
                    }
                }),
                Cases.Async(suite, "Signed", "Signed requests verify method, path, query, and body; a changed body, a skewed clock, or a replayed nonce is refused", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient b = await SignedInAsync(f, token).ConfigureAwait(false))
                    using (HttpClient anon = f.BearerClient(null))
                    {
                        CredentialCreatedResponse c = await CreateAsync(b, token).ConfigureAwait(false);
                        string key = c.Credential.AccessKey;
                        string secret = c.SecretKey;
                        DateTime now = DateTime.UtcNow;
                        TestAssert.Equal(HttpStatusCode.OK, (await TenancyFlows.SignedAsync(anon, HttpMethod.Get, "/v3.0/api/machines?pageSize=5&online=false", null, key, secret, now, TenancyFlows.Nonce(), token).ConfigureAwait(false)).StatusCode, "signed GET with a query");
                        string body = "{\"name\":\"renamed by key\"}";
                        string tenantPath = "/v3.0/api/tenants/" + c.Credential.TenantId;
                        TestAssert.Equal(HttpStatusCode.OK, (await TenancyFlows.SignedAsync(anon, HttpMethod.Get, tenantPath, null, key, secret, now, TenancyFlows.Nonce(), token).ConfigureAwait(false)).StatusCode, "signed tenant read");
                        HttpResponseMessage put = await TenancyFlows.SignedAsync(anon, HttpMethod.Put, tenantPath, body, key, secret, now, TenancyFlows.Nonce(), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.OK, put.StatusCode, "signed PUT with a body");
                        TestAssert.Equal("renamed by key", (await ServerFixture.ReadAsync<TenantDto>(put, token).ConfigureAwait(false)).Name, "body applied");
                        HttpRequestMessage tampered = new HttpRequestMessage(HttpMethod.Put, tenantPath) { Content = new StringContent("{\"name\":\"other\"}", System.Text.Encoding.UTF8, "application/json") };
                        string nonce = TenancyFlows.Nonce();
                        string date = now.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture);
                        tampered.Headers.Add(CredentialAuthenticator.AccessKeyHeader, key);
                        tampered.Headers.Add(CredentialAuthenticator.DateHeader, date);
                        tampered.Headers.Add(CredentialAuthenticator.NonceHeader, nonce);
                        tampered.Headers.Add(CredentialAuthenticator.SignatureHeader, CredentialAuthenticator.Sign(secret, CredentialAuthenticator.Canonical("PUT", tenantPath, String.Empty, date, nonce, System.Text.Encoding.UTF8.GetBytes(body))));
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await anon.SendAsync(tampered, token).ConfigureAwait(false)).StatusCode, "changed body");
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await TenancyFlows.SignedAsync(anon, HttpMethod.Get, "/v3.0/api/machines?pageSize=6", null, key, secret + "x", now, TenancyFlows.Nonce(), token).ConfigureAwait(false)).StatusCode, "wrong secret");
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await TenancyFlows.SignedAsync(anon, HttpMethod.Get, "/v3.0/api/machines", null, key, secret, now.AddSeconds(-CredentialAuthenticator.SkewSeconds - 30), TenancyFlows.Nonce(), token).ConfigureAwait(false)).StatusCode, "clock behind");
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await TenancyFlows.SignedAsync(anon, HttpMethod.Get, "/v3.0/api/machines", null, key, secret, now.AddSeconds(CredentialAuthenticator.SkewSeconds + 30), TenancyFlows.Nonce(), token).ConfigureAwait(false)).StatusCode, "clock ahead");
                        TestAssert.Equal(HttpStatusCode.OK, (await TenancyFlows.SignedAsync(anon, HttpMethod.Get, "/v3.0/api/machines", null, key, secret, now.AddSeconds(-CredentialAuthenticator.SkewSeconds + 30), TenancyFlows.Nonce(), token).ConfigureAwait(false)).StatusCode, "within the skew");
                        string once = TenancyFlows.Nonce();
                        TestAssert.Equal(HttpStatusCode.OK, (await TenancyFlows.SignedAsync(anon, HttpMethod.Get, "/v3.0/api/machines", null, key, secret, now, once, token).ConfigureAwait(false)).StatusCode, "first use");
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await TenancyFlows.SignedAsync(anon, HttpMethod.Get, "/v3.0/api/machines", null, key, secret, now, once, token).ConfigureAwait(false)).StatusCode, "replayed nonce");
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await TenancyFlows.SignedAsync(anon, HttpMethod.Get, "/v3.0/api/machines", null, key, secret, now, "short", token).ConfigureAwait(false)).StatusCode, "nonce too short");
                    }
                }),
                Cases.Async(suite, "RevokeAndExpire", "Revoked and expired credentials stop working, and administrators list and revoke any credential", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient b = await SignedInAsync(f, token).ConfigureAwait(false))
                    using (HttpClient anon = f.BearerClient(null))
                    using (HttpClient a = f.BearerClient((await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false)).AccessToken))
                    {
                        CredentialCreatedResponse first = await CreateAsync(b, token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync("/v3.0/api/account/credentials/" + first.Credential.Id, token).ConfigureAwait(false)).StatusCode, "revoked");
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await anon.SendAsync(Keyed(HttpMethod.Get, "/v3.0/api/auth/me", first.Credential.AccessKey, first.SecretKey), token).ConfigureAwait(false)).StatusCode, "revoked refused");
                        CredentialCreatedResponse second = await CreateAsync(b, token).ConfigureAwait(false);
                        Credential stored = (await f.Server.Database.Credentials.ReadAsync(second.Credential.Id, token).ConfigureAwait(false))!;
                        stored.ExpiresUtc = DateTime.UtcNow.AddSeconds(-1);
                        await f.Server.Database.Credentials.UpdateAsync(stored, token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await anon.SendAsync(Keyed(HttpMethod.Get, "/v3.0/api/auth/me", second.Credential.AccessKey, second.SecretKey), token).ConfigureAwait(false)).StatusCode, "expired refused");
                        CredentialCreatedResponse third = await CreateAsync(b, token).ConfigureAwait(false);
                        string listed = await (await a.GetAsync("/v3.0/api/admin/credentials?userId=" + third.Credential.UserId, token).ConfigureAwait(false)).Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        TestAssert.True(listed.Contains(third.Credential.Id, StringComparison.Ordinal) && !listed.Contains(first.Credential.Id, StringComparison.Ordinal), "admin list excludes revoked by default");
                        TestAssert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("/v3.0/api/admin/credentials", token).ConfigureAwait(false)).StatusCode, "admin list needs an administrator");
                        TestAssert.Equal(HttpStatusCode.NoContent, (await a.DeleteAsync("/v3.0/api/admin/credentials/" + third.Credential.Id, token).ConfigureAwait(false)).StatusCode, "admin revokes");
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await anon.SendAsync(Keyed(HttpMethod.Get, "/v3.0/api/auth/me", third.Credential.AccessKey, third.SecretKey), token).ConfigureAwait(false)).StatusCode, "admin-revoked refused");
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static async Task<HttpClient> SignedInAsync(ServerFixture f, CancellationToken token)
        {
            await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
            return f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).AccessToken);
        }

        private static async Task<CredentialCreatedResponse> CreateAsync(HttpClient client, CancellationToken token)
        {
            HttpResponseMessage response = await client.PostAsync("/v3.0/api/account/credentials", ServerFixture.Json(new CredentialCreateRequest { Name = "ci" }), token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.Created, response.StatusCode, "credential created");
            return await ServerFixture.ReadAsync<CredentialCreatedResponse>(response, token).ConfigureAwait(false);
        }

        private static HttpRequestMessage Keyed(HttpMethod method, string path, string accessKey, string secretKey)
        {
            HttpRequestMessage request = new HttpRequestMessage(method, path);
            request.Headers.Add(CredentialAuthenticator.AccessKeyHeader, accessKey);
            request.Headers.Add(CredentialAuthenticator.SecretKeyHeader, secretKey);
            return request;
        }

        #endregion
    }
}
