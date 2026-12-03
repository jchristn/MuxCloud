namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using Touchstone.Core;

    /// <summary>
    /// End-to-end HTTP API suite against a real server: browser and mobile auth flows, password reset, administrative
    /// passwords, admin routes, and request history.
    /// </summary>
    public static class HttpSuites
    {
        #region Public-Methods

        /// <summary>
        /// HTTP API suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Http()
        {
            const string suite = "HttpApi";
            return new TestSuiteDescriptor(suite, "HTTP API", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "BrowserAuthFlow", "Signup, emailed verification, cookie login, Origin enforcement, and logout", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync("ada@example.com", "correct horse battery", token).ConfigureAwait(false);
                        using (HttpClient browser = f.BrowserClient())
                        {
                            HttpResponseMessage login = await browser.PostAsync("/v3.0/api/auth/login", ServerFixture.Json(new LoginRequest { Email = "ada@example.com", Password = "correct horse battery" }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, login.StatusCode, "login");
                            LoginResponse body = await ServerFixture.ReadAsync<LoginResponse>(login, token).ConfigureAwait(false);
                            TestAssert.True(body.AccessToken == null && body.RefreshToken == null, "web login keeps tokens out of the body");
                            List<string> cookies = login.Headers.GetValues("Set-Cookie").ToList();
                            TestAssert.True(cookies.Any(c => c.StartsWith("muxcloud_session=", StringComparison.Ordinal) && c.Contains("HttpOnly", StringComparison.Ordinal) && c.Contains("SameSite=Strict", StringComparison.Ordinal)), "session cookie");
                            TestAssert.True(cookies.Any(c => c.StartsWith("muxcloud_refresh=", StringComparison.Ordinal) && c.Contains("Path=/v3.0/api/auth", StringComparison.Ordinal)), "refresh cookie");
                            HttpResponseMessage me = await browser.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, me.StatusCode, "me");
                            MeResponse who = await ServerFixture.ReadAsync<MeResponse>(me, token).ConfigureAwait(false);
                            TestAssert.Equal("ada@example.com", who.User.Email, "me email");
                            TestAssert.True(who.Entitlements.Features.Count >= 4, "entitlements");

                            HttpRequestMessage noOrigin = new HttpRequestMessage(HttpMethod.Put, "/v3.0/api/account") { Content = ServerFixture.Json(new UpdateProfileRequest { FirstName = "Ada" }) };
                            noOrigin.Headers.Remove("Origin");
                            noOrigin.Headers.Add("Origin", "https://evil.example");
                            HttpResponseMessage blocked = await browser.SendAsync(noOrigin, token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode, "foreign origin blocked");
                            HttpResponseMessage updated = await browser.PutAsync("/v3.0/api/account", ServerFixture.Json(new UpdateProfileRequest { FirstName = "Ada" }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, updated.StatusCode, "same origin allowed");

                            HttpResponseMessage refresh = await browser.PostAsync("/v3.0/api/auth/refresh", ServerFixture.Json(new RefreshRequest()), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, refresh.StatusCode, "cookie refresh");
                            HttpResponseMessage logout = await browser.PostAsync("/v3.0/api/auth/logout", null, token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.NoContent, logout.StatusCode, "logout");
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false)).StatusCode, "signed out");
                        }
                    }
                }),
                Cases.Async(suite, "MobileTokens", "Mobile login returns tokens, bearer works, refresh rotates, and tickets need bearer", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        LoginResponse login = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        TestAssert.True(login.AccessToken != null && login.RefreshToken != null, "tokens in body");
                        using (HttpClient mobile = f.BearerClient(login.AccessToken))
                        {
                            TestAssert.Equal(HttpStatusCode.OK, (await mobile.GetAsync("/v3.0/api/account", token).ConfigureAwait(false)).StatusCode, "bearer works");
                            HttpResponseMessage ticket = await mobile.PostAsync("/v3.0/api/ws-tickets", null, token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Created, ticket.StatusCode, "ticket");
                            TestAssert.True((await ServerFixture.ReadAsync<WsTicketResponse>(ticket, token).ConfigureAwait(false)).Ticket.StartsWith("wst_", StringComparison.Ordinal), "ticket prefix");
                            HttpResponseMessage rotated = await mobile.PostAsync("/v3.0/api/auth/refresh", ServerFixture.Json(new RefreshRequest { RefreshToken = login.RefreshToken }), token).ConfigureAwait(false);
                            LoginResponse next = await ServerFixture.ReadAsync<LoginResponse>(rotated, token).ConfigureAwait(false);
                            TestAssert.True(next.RefreshToken != null && next.RefreshToken != login.RefreshToken, "rotated");
                            HttpResponseMessage sessions = await mobile.GetAsync("/v3.0/api/account/sessions", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, sessions.StatusCode, "sessions");
                        }

                        using (HttpClient anonymous = f.BearerClient("mca_bogus"))
                        {
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/v3.0/api/account", token).ConfigureAwait(false)).StatusCode, "bad bearer");
                        }
                    }
                }),
                Cases.Async(suite, "PasswordResetHttp", "Forgot and reset over HTTP through the File email provider", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        using (HttpClient client = f.BearerClient(null))
                        {
                            HttpResponseMessage forgot = await client.PostAsync("/v3.0/api/auth/password/forgot", ServerFixture.Json(new EmailRequest { Email = TestSettings.AdminEmail }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Accepted, forgot.StatusCode, "forgot");
                            string reset = f.LatestTokenFor(TestSettings.AdminEmail, "pwr_");
                            HttpResponseMessage done = await client.PostAsync("/v3.0/api/auth/password/reset", ServerFixture.Json(new ResetPasswordRequest { Token = reset, Password = "a brand new password" }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, done.StatusCode, "reset");
                        }

                        await f.MobileLoginAsync(TestSettings.AdminEmail, "a brand new password", token).ConfigureAwait(false);
                    }
                }),
                Cases.Async(suite, "AdminPasswords", "An admin sets a password with no email and signs the user out, or sends exactly one reset email", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync("carol@example.com", "carol password 123", token).ConfigureAwait(false);
                        LoginResponse carol = await f.MobileLoginAsync("carol@example.com", "carol password 123", token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        string carolId = carol.User!.Id;
                        string passwordPath = "/v3.0/api/admin/users/" + carolId + "/password";
                        string resetPath = "/v3.0/api/admin/users/" + carolId + "/password-reset";
                        int before = EmailsTo(f, "carol@example.com");
                        using (HttpClient c = f.BearerClient(carol.AccessToken))
                        using (HttpClient a = f.BearerClient(admin.AccessToken))
                        {
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await c.PutAsync(passwordPath, ServerFixture.Json(new { password = "a password from carol" }), token).ConfigureAwait(false)).StatusCode, "non-admin cannot set a password");
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await c.PostAsync(resetPath, ServerFixture.Json(new { }), token).ConfigureAwait(false)).StatusCode, "non-admin cannot send a reset");
                            TestAssert.Equal(HttpStatusCode.BadRequest, (await a.PutAsync(passwordPath, ServerFixture.Json(new { password = "short" }), token).ConfigureAwait(false)).StatusCode, "length policy applies");
                            TestAssert.Equal(HttpStatusCode.NoContent, (await a.PutAsync(passwordPath, ServerFixture.Json(new { password = "set by the admin 1" }), token).ConfigureAwait(false)).StatusCode, "set password");
                            await Task.Delay(300, token).ConfigureAwait(false);
                            TestAssert.Equal(before, EmailsTo(f, "carol@example.com"), "setting a password sends no email");
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false)).StatusCode, "the user's sessions are revoked");
                            await f.MobileLoginAsync("carol@example.com", "set by the admin 1", token).ConfigureAwait(false);

                            TestAssert.Equal(HttpStatusCode.Accepted, (await a.PostAsync(resetPath, ServerFixture.Json(new { }), token).ConfigureAwait(false)).StatusCode, "send reset");
                            await Task.Delay(300, token).ConfigureAwait(false);
                            TestAssert.Equal(before + 1, EmailsTo(f, "carol@example.com"), "reset sends exactly one email");
                            string reset = f.LatestTokenFor("carol@example.com", "pwr_");
                            TestAssert.Equal(HttpStatusCode.OK, (await a.PostAsync("/v3.0/api/auth/password/reset", ServerFixture.Json(new ResetPasswordRequest { Token = reset, Password = "chosen by carol 1" }), token).ConfigureAwait(false)).StatusCode, "the emailed link resets the password");
                            await f.MobileLoginAsync("carol@example.com", "chosen by carol 1", token).ConfigureAwait(false);

                            string ownPath = "/v3.0/api/admin/users/" + admin.User!.Id + "/password";
                            TestAssert.Equal(HttpStatusCode.NoContent, (await a.PutAsync(ownPath, ServerFixture.Json(new { password = "admin new password 1" }), token).ConfigureAwait(false)).StatusCode, "admin sets own password");
                            TestAssert.Equal(HttpStatusCode.OK, (await a.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false)).StatusCode, "the admin's own session stays signed in");
                        }
                    }
                }),
                Cases.Async(suite, "AdminAndHistory", "Admin routes need an admin, and request history never stores credential bodies", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync("bob@example.com", "bob password 123", token).ConfigureAwait(false);
                        LoginResponse bob = await f.MobileLoginAsync("bob@example.com", "bob password 123", token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient(bob.AccessToken))
                        using (HttpClient a = f.BearerClient(admin.AccessToken))
                        {
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("/v3.0/api/admin/stats", token).ConfigureAwait(false)).StatusCode, "non-admin refused");
                            TestAssert.Equal(HttpStatusCode.OK, (await a.GetAsync("/v3.0/api/admin/stats", token).ConfigureAwait(false)).StatusCode, "admin allowed");
                            HttpResponseMessage settings = await a.GetAsync("/v3.0/api/admin/settings", token).ConfigureAwait(false);
                            string settingsBody = await settings.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                            TestAssert.True(!settingsBody.Contains(f.Settings.Auth.SigningKey, StringComparison.Ordinal) && settingsBody.Contains("(set)", StringComparison.Ordinal), "secrets masked");
                            await Task.Delay(300, token).ConfigureAwait(false);
                            HttpResponseMessage list = await a.GetAsync("/v3.0/api/request-history?pathContains=auth/login&pageSize=50", token).ConfigureAwait(false);
                            PagedResult<RequestHistoryEntry> page = await ServerFixture.ReadAsync<PagedResult<RequestHistoryEntry>>(list, token).ConfigureAwait(false);
                            TestAssert.True(page.TotalCount >= 2, "logins captured");
                            RequestHistoryEntry detail = await ServerFixture.ReadAsync<RequestHistoryEntry>(await a.GetAsync("/v3.0/api/request-history/" + page.Items[0].Id, token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.True(detail.RequestBody.Length == 0 && !detail.RequestHeaders.Values.Any(v => v.Contains(admin.AccessToken!, StringComparison.Ordinal)), "credential body not captured");
                            TestAssert.True(detail.RequestHeaders.ContainsKey("Content-Type") && detail.ResponseHeaders.Count > 0, "headers come back as a name to value map");
                            HttpResponseMessage summary = await a.GetAsync("/v3.0/api/request-history/summary?fromUtc=" + Uri.EscapeDataString(DateTime.UtcNow.AddHours(-1).ToString("O")) + "&toUtc=" + Uri.EscapeDataString(DateTime.UtcNow.AddMinutes(1).ToString("O")) + "&bucketMinutes=15", token).ConfigureAwait(false);
                            RequestHistorySummary s = await ServerFixture.ReadAsync<RequestHistorySummary>(summary, token).ConfigureAwait(false);
                            TestAssert.True(s.TotalCount > 0 && s.Buckets.Count >= 4, "summary buckets");
                        }
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static int EmailsTo(ServerFixture f, string email)
        {
            string dir = f.Settings.Email.File.Directory;
            if (!Directory.Exists(dir)) return 0;
            return Directory.GetFiles(dir, "*.txt").Count(file => File.ReadAllText(file).Contains("To: " + email, StringComparison.OrdinalIgnoreCase));
        }

        #endregion
    }
}
