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
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Email;
    using MuxCloud.Email.Localization;
    using MuxCloud.Email.Templates;
    using Touchstone.Core;

    /// <summary>
    /// The user's stored locale and localized email (P4.2, MuxCloud part).
    /// </summary>
    public static class LocalizationSuites
    {
        #region Private-Members

        private const char EmDash = (char)0x2014;
        private const char EnDash = (char)0x2013;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Localization suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Localization()
        {
            const string suite = "Localization";
            return new TestSuiteDescriptor(suite, "Locale and localized email", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "LocaleNegotiation", "Tags and Accept-Language map to one of the 12 locales, honoring q weights", () =>
                {
                    TestAssert.Equal("en,es,pt,fr,it,de,zh,ar,ru,ms,hi,ja", String.Join(",", SupportedLocales.All), "the dashboard's 12 locales");
                    TestAssert.Equal("pt", SupportedLocales.TryNormalize("pt-BR"), "regional tag");
                    TestAssert.Equal("zh", SupportedLocales.TryNormalize("zh_Hans"), "alias with underscore");
                    TestAssert.Equal(null, SupportedLocales.TryNormalize("xx"), "unsupported");
                    TestAssert.Equal("en", SupportedLocales.Normalize("klingon"), "fallback");
                    TestAssert.Equal("de", SupportedLocales.FromAcceptLanguage("xx-YY, de-CH;q=0.8, fr;q=0.5"), "first supported by weight");
                    TestAssert.Equal("fr", SupportedLocales.FromAcceptLanguage("de;q=0.2, fr;q=0.9"), "highest q wins");
                    TestAssert.Equal(null, SupportedLocales.FromAcceptLanguage("*, ja;q=0"), "wildcard and q=0 ignored");
                    TestAssert.True(SupportedLocales.IsRightToLeft("ar-EG") && !SupportedLocales.IsRightToLeft("ja"), "direction");
                }),
                Cases.Sync(suite, "EmailCatalogsComplete", "Every locale has every email key with the same placeholders, no blanks, and no em-dashes", () =>
                {
                    IReadOnlyDictionary<string, string> en = EmailStrings.Catalog("en");
                    TestAssert.Equal(String.Join(",", SupportedLocales.All.OrderBy(x => x, StringComparer.Ordinal)), String.Join(",", EmailStrings.Locales().OrderBy(x => x, StringComparer.Ordinal)), "a catalog per locale");
                    foreach (string locale in SupportedLocales.All)
                    {
                        IReadOnlyDictionary<string, string> catalog = EmailStrings.Catalog(locale);
                        TestAssert.Equal(String.Join(",", en.Keys.OrderBy(x => x, StringComparer.Ordinal)), String.Join(",", catalog.Keys.OrderBy(x => x, StringComparer.Ordinal)), locale + " has exactly the English keys");
                        foreach (KeyValuePair<string, string> pair in en)
                        {
                            string text = catalog[pair.Key];
                            TestAssert.True(text.Trim().Length > 0, locale + " " + pair.Key + " is not blank");
                            TestAssert.True(!text.Contains(EmDash) && !text.Contains(EnDash), locale + " " + pair.Key + " has no dashes");
                            string expected = String.Join(",", EmailStrings.Placeholders(pair.Value).OrderBy(x => x, StringComparer.Ordinal));
                            string actual = String.Join(",", EmailStrings.Placeholders(text).OrderBy(x => x, StringComparer.Ordinal));
                            TestAssert.Equal(expected, actual, locale + " " + pair.Key + " placeholders");
                            TestAssert.Equal(text.Count(c => c == '{'), text.Count(c => c == '}'), locale + " " + pair.Key + " braces balance");
                        }
                    }
                }),
                Cases.Sync(suite, "TemplatesEveryLocale", "Every template renders in every locale with no unfilled placeholder and the right page language", () =>
                {
                    EmailService service = new EmailService(TestSettings.Create(new DatabaseSettings()));
                    foreach (string locale in SupportedLocales.All)
                    {
                        foreach (EmailTemplate template in Templates(locale))
                        {
                            EmailRendered rendered = service.Render(template);
                            string all = rendered.Subject + rendered.Preheader + rendered.Html + rendered.Text;
                            TestAssert.True(EmailStrings.Placeholders(all).Count == 0, locale + " " + template.Key + " fills every placeholder");
                            TestAssert.True(rendered.Subject.Length > 0 && rendered.Text.Length > 0, locale + " " + template.Key + " has subject and text");
                            TestAssert.True(rendered.Html.Contains("lang=\"" + locale + "\"", StringComparison.Ordinal), locale + " " + template.Key + " page language");
                            TestAssert.True(!all.Contains(EmDash), locale + " " + template.Key + " has no em-dashes");
                            TestAssert.Equal(locale == "ar", rendered.Html.Contains("direction:rtl", StringComparison.Ordinal), locale + " " + template.Key + " direction");
                        }
                    }

                    EmailRendered german = service.Render(new VerifyEmailEmail { Locale = "de-AT", FirstName = "Ada", Link = "https://app.usemux.ai/verify?token=evf_x" });
                    TestAssert.Equal(EmailStrings.Format("de", "verify_email.subject"), german.Subject, "regional tag renders its language");
                    TestAssert.True(WebUtility.HtmlDecode(german.Html).Contains(EmailStrings.Format("de", "layout.privacy"), StringComparison.Ordinal), "footer is localized");
                }),
                Cases.Async(suite, "UserLocaleHttp", "Signup stores the Accept-Language locale, the account route changes it, and email follows it", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        using (HttpClient client = f.BearerClient(null))
                        {
                            HttpRequestMessage signup = new HttpRequestMessage(HttpMethod.Post, "/v3.0/api/auth/signup") { Content = ServerFixture.Json(new SignupRequest { Email = "lin@example.com", Password = "correct horse battery", AcceptTerms = true }) };
                            signup.Headers.Add("Accept-Language", "xx, de-CH;q=0.9, en;q=0.5");
                            TestAssert.Equal(HttpStatusCode.Created, (await client.SendAsync(signup, token).ConfigureAwait(false)).StatusCode, "signup");
                            TestAssert.True(OutboxText(f, "lin@example.com").Contains("Subject: " + EmailStrings.Format("de", "verify_email.subject"), StringComparison.Ordinal), "verification email in German");
                            HttpResponseMessage verify = await client.PostAsync("/v3.0/api/auth/verify", ServerFixture.Json(new TokenRequest { Token = f.LatestTokenFor("lin@example.com", "evf_") }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, verify.StatusCode, "verify");

                            HttpRequestMessage explicitLocale = new HttpRequestMessage(HttpMethod.Post, "/v3.0/api/auth/signup") { Content = ServerFixture.Json(new SignupRequest { Email = "omar@example.com", Password = "correct horse battery", AcceptTerms = true, Locale = "ar-EG" }) };
                            explicitLocale.Headers.Add("Accept-Language", "fr");
                            TestAssert.Equal(HttpStatusCode.Created, (await client.SendAsync(explicitLocale, token).ConfigureAwait(false)).StatusCode, "signup with a body locale");
                            TestAssert.True(OutboxText(f, "omar@example.com").Contains("Subject: " + EmailStrings.Format("ar", "verify_email.subject"), StringComparison.Ordinal), "the body locale beats the header");
                        }

                        LoginResponse login = await f.MobileLoginAsync("lin@example.com", "correct horse battery", token).ConfigureAwait(false);
                        using (HttpClient bearer = f.BearerClient(login.AccessToken))
                        {
                            UserDto me = await ServerFixture.ReadAsync<UserDto>(await bearer.GetAsync("/v3.0/api/account", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.Equal("de", me.Locale, "stored from Accept-Language");
                            HttpResponseMessage changed = await bearer.PutAsync("/v3.0/api/account", ServerFixture.Json(new UpdateProfileRequest { Locale = "ja-JP" }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, changed.StatusCode, "locale update");
                            TestAssert.Equal("ja", (await ServerFixture.ReadAsync<UserDto>(changed, token).ConfigureAwait(false)).Locale, "regional tag stored as its language");
                            HttpResponseMessage bad = await bearer.PutAsync("/v3.0/api/account", ServerFixture.Json(new UpdateProfileRequest { Locale = "xx" }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.BadRequest, bad.StatusCode, "unsupported locale refused");
                            UserDto after = await ServerFixture.ReadAsync<UserDto>(await bearer.GetAsync("/v3.0/api/account", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.Equal("ja", after.Locale, "a refused update changes nothing");
                        }

                        using (HttpClient anonymous = f.BearerClient(null))
                        {
                            HttpResponseMessage forgot = await anonymous.PostAsync("/v3.0/api/auth/password/forgot", ServerFixture.Json(new EmailRequest { Email = "lin@example.com" }), token).ConfigureAwait(false);
                            TestAssert.True(forgot.IsSuccessStatusCode, "forgot");
                        }

                        TestAssert.True(OutboxText(f, "lin@example.com").Contains("Subject: " + EmailStrings.Format("ja", "password_reset.subject"), StringComparison.Ordinal), "reset email in the stored locale");
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static List<EmailTemplate> Templates(string locale)
        {
            return new List<EmailTemplate>
            {
                new VerifyEmailEmail { Locale = locale, FirstName = "Ada", Link = "https://app.usemux.ai/verify?token=evf_x" },
                new VerifyEmailEmail { Locale = locale, Link = "https://app.usemux.ai/verify?token=evf_x" },
                new WelcomeEmail { Locale = locale, FirstName = "Ada", DashboardUrl = "https://app.usemux.ai/machines" },
                new PasswordResetEmail { Locale = locale, Link = "https://app.usemux.ai/reset?token=pwr_x" },
                new PasswordChangedEmail { Locale = locale, SupportAddress = "hello@latticetech.ai" },
                new MachineEnrolledEmail { Locale = locale, MachineName = "studio", Os = "macOS", SourceIp = "198.51.100.1", ReviewLink = "https://app.usemux.ai/machines/mch_x" },
                new MachineRevokedEmail { Locale = locale, MachineName = "studio" },
                new TenantInvitationEmail { Locale = locale, TenantName = "Acme", InvitedBy = "Ada", Role = "member", Link = "https://app.usemux.ai/invitations" },
                new AccountDeletedEmail { Locale = locale, SupportAddress = "hello@latticetech.ai" },
                new AdminTestEmail { Locale = locale, NodeId = "node-1", Provider = "file" }
            };
        }

        private static string OutboxText(ServerFixture f, string email)
        {
            string dir = f.Settings.Email.File.Directory;
            if (!Directory.Exists(dir)) return String.Empty;
            return String.Join("\n", Directory.GetFiles(dir, "*.txt").Select(File.ReadAllText).Where(t => t.Contains("To: " + email, StringComparison.OrdinalIgnoreCase)));
        }

        #endregion
    }
}
