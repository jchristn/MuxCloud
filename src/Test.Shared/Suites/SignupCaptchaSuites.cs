namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Services;
    using MuxCloud.Core.Services.Implementations;
    using MuxCloud.Core.Settings;
    using Touchstone.Core;

    /// <summary>
    /// CAPTCHA at signup.
    /// </summary>
    public static class SignupCaptchaSuites
    {
        #region Private-Members

        private const string _Password = "correct horse battery";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Build the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor SignupCaptcha()
        {
            string suite = "SignupCaptcha";
            return new TestSuiteDescriptor(suite, "Signup CAPTCHA", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "OffUntilBothKeys", "Without both keys no token is needed and the provider is not called", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token, s => s.Signup.CaptchaSiteKey = "site").ConfigureAwait(false))
                    {
                        TestAssert.True(await SignupAsync(f, "off@example.com", null, token).ConfigureAwait(false) == null, "accepted");
                        TestAssert.Equal(0, f.Captcha.Calls, "provider calls");
                    }
                }),
                Cases.Async(suite, "RefusedCreatesNothing", "A missing, rejected, or oversized token creates no account, sends nothing, is counted, and does not reveal a known address", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token, Keys).ConfigureAwait(false))
                    {
                        long before = await f.Db.Users.CountAsync(token).ConfigureAwait(false);
                        f.Captcha.Status = CaptchaStatusEnum.Rejected;
                        MuxCloudException? missing = await SignupAsync(f, "bot@example.com", " ", token).ConfigureAwait(false);
                        TestAssert.Equal("CaptchaRequired", missing?.DetailCode, "missing");
                        TestAssert.True(missing!.Message.Contains(f.Settings.Server.PublicUrl.TrimEnd('/') + "/signup", StringComparison.Ordinal), "says where to sign up: " + missing.Message);
                        TestAssert.Equal(0, f.Captcha.Calls, "a missing token is not sent to the provider");
                        TestAssert.Equal("CaptchaFailed", (await SignupAsync(f, "bot@example.com", "bad", token).ConfigureAwait(false))?.DetailCode, "rejected");
                        TestAssert.Equal("CaptchaFailed", (await SignupAsync(f, TestSettings.AdminEmail, "bad", token).ConfigureAwait(false))?.DetailCode, "known address gets the same answer");
                        TestAssert.Equal("CaptchaFailed", (await SignupAsync(f, "bot@example.com", new string('x', 2049), token).ConfigureAwait(false))?.DetailCode, "oversized");
                        TestAssert.Equal(2, f.Captcha.Calls, "an oversized token is not sent to the provider");
                        TestAssert.Equal(before, await f.Db.Users.CountAsync(token).ConfigureAwait(false), "no account");
                        TestAssert.Equal(0, f.Notifier.Sent.Count, "no email");
                        TestAssert.Equal(4L, (await f.Admins.BuildDigestAsync(DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddMinutes(1), token).ConfigureAwait(false)).Refused, "counted");
                        f.Captcha.Status = CaptchaStatusEnum.Accepted;
                        TestAssert.True(await SignupAsync(f, "bot@example.com", "good", token).ConfigureAwait(false) == null, "refusals used up no signup");
                    }
                }),
                Cases.Async(suite, "OutageAndBadSecret", "A provider outage lets signups through; a refused secret does not; both are logged", async (CancellationToken token) =>
                {
                    MuxCloudSettings settings = new MuxCloudSettings();
                    Keys(settings);
                    List<string> lines = new List<string>();
                    FakeCaptchaVerifier verifier = new FakeCaptchaVerifier { Status = CaptchaStatusEnum.Unavailable };
                    SignupCaptcha captcha = new SignupCaptcha(settings, verifier) { Log = lines.Add };
                    await captcha.RequireAsync("t", token).ConfigureAwait(false);
                    TestAssert.Equal(1, lines.Count, "outage logged");
                    verifier.Status = CaptchaStatusEnum.InvalidSecret;
                    TestAssert.Equal("CaptchaFailed", (await Catch(() => captcha.RequireAsync("t", token)).ConfigureAwait(false))?.DetailCode, "bad secret");
                    TestAssert.True(lines.Count == 2 && !lines.Any(l => l.Contains("secret-value", StringComparison.Ordinal)), "logged without the secret");
                }),
                Cases.Async(suite, "TurnstileAnswers", "Turnstile's answers are read, including the host and form the token was issued for", async (CancellationToken token) =>
                {
                    using (StubHttpHandler handler = new StubHttpHandler())
                    using (TurnstileCaptchaVerifier verifier = new TurnstileCaptchaVerifier(handler))
                    {
                        Dictionary<string, CaptchaStatusEnum> answers = new Dictionary<string, CaptchaStatusEnum>
                        {
                            { "{\"success\":true,\"hostname\":\"app.example.com\",\"action\":\"signup\"}", CaptchaStatusEnum.Accepted },
                            { "{\"success\":true,\"hostname\":\"evil.example.org\",\"action\":\"signup\"}", CaptchaStatusEnum.Rejected },
                            { "{\"success\":true,\"hostname\":\"app.example.com\",\"action\":\"login\"}", CaptchaStatusEnum.Rejected },
                            { "{\"success\":true}", CaptchaStatusEnum.Rejected },
                            { "{\"success\":true,\"hostname\":\"example.com\",\"metadata\":{\"result_with_testing_key\":true}}", CaptchaStatusEnum.Accepted },
                            { "{\"success\":false,\"error-codes\":[\"timeout-or-duplicate\"]}", CaptchaStatusEnum.Rejected },
                            { "{\"success\":false,\"error-codes\":[\"invalid-input-secret\"]}", CaptchaStatusEnum.InvalidSecret },
                            { "{\"success\":false,\"error-codes\":[\"internal-error\"]}", CaptchaStatusEnum.Unavailable },
                            { "<html>bad gateway</html>", CaptchaStatusEnum.Unavailable },
                            { "[]", CaptchaStatusEnum.Unavailable }
                        };
                        foreach (KeyValuePair<string, CaptchaStatusEnum> answer in answers)
                        {
                            handler.Body = answer.Key;
                            TestAssert.Equal(answer.Value, await verifier.VerifyAsync("s&1", "tok", "signup", new[] { "app.example.com" }, token).ConfigureAwait(false), answer.Key);
                        }

                        TestAssert.Equal("secret=s%261&response=tok", handler.LastRequest, "request, without the visitor's address");
                        handler.Body = null;
                        TestAssert.Equal(CaptchaStatusEnum.Unavailable, await verifier.VerifyAsync("s", "tok", "signup", new[] { "app.example.com" }, token).ConfigureAwait(false), "unreachable");
                    }
                }),
                Cases.Async(suite, "HttpOptionsAndPolicy", "The API gives the site key and never the secret, the page policy allows Turnstile only while it is on, and a signup without a token is refused", async (CancellationToken token) =>
                {
                    string dir = Path.Combine(Path.GetTempPath(), "muxcloud-captcha-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(dir);
                    await File.WriteAllTextAsync(Path.Combine(dir, "index.html"), "<!doctype html>", token).ConfigureAwait(false);
                    await using (ServerFixture f = await ServerFixture.StartAsync(token, s => s.Server.DashboardDirectory = dir).ConfigureAwait(false))
                    using (HttpClient client = f.BearerClient(null))
                    {
                        TestAssert.True((await client.GetStringAsync("/v3.0/api/auth/signup", token).ConfigureAwait(false)).Replace(" ", String.Empty, StringComparison.Ordinal).Contains("\"captchaSiteKey\":null", StringComparison.Ordinal), "off");
                        TestAssert.True(!(await PolicyAsync(client, token).ConfigureAwait(false)).Contains("cloudflare", StringComparison.Ordinal), "strict policy");
                        Keys(f.Server.Settings);
                        string options = await client.GetStringAsync("/v3.0/api/auth/signup", token).ConfigureAwait(false);
                        TestAssert.True(options.Contains("site-value", StringComparison.Ordinal) && !options.Contains("secret-value", StringComparison.Ordinal), "site key only: " + options);
                        string policy = await PolicyAsync(client, token).ConfigureAwait(false);
                        TestAssert.True(policy.Contains("script-src 'self' https://challenges.cloudflare.com;", StringComparison.Ordinal) && policy.Contains("frame-src 'self' https://challenges.cloudflare.com;", StringComparison.Ordinal), policy);
                        using (HttpResponseMessage response = await client.PostAsync("/v3.0/api/auth/signup", ServerFixture.Json(new SignupRequest { Email = "bot@example.com", Password = _Password, AcceptTerms = true }), token).ConfigureAwait(false))
                        {
                            TestAssert.Equal(400, (int)response.StatusCode, "status");
                            TestAssert.True((await response.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("CaptchaRequired", StringComparison.Ordinal), "detail code");
                        }
                    }

                    Directory.Delete(dir, true);
                })
            });
        }

        #endregion

        #region Private-Methods

        private static void Keys(MuxCloudSettings settings)
        {
            settings.Signup.CaptchaSiteKey = "site-value";
            settings.Signup.CaptchaSecretKey = "secret-value";
        }

        private static Task<MuxCloudException?> SignupAsync(CoreFixture f, string email, string? captcha, CancellationToken token)
        {
            return Catch(() => f.Signups.SignupAsync(new SignupRequest { Email = email, Password = _Password, AcceptTerms = true, CaptchaToken = captcha }, "203.0.113.1", token));
        }

        private static async Task<string> PolicyAsync(HttpClient client, CancellationToken token)
        {
            using (HttpResponseMessage page = await client.GetAsync("/signup", token).ConfigureAwait(false))
            {
                return String.Join(";", page.Headers.GetValues("Content-Security-Policy"));
            }
        }

        private static async Task<MuxCloudException?> Catch(Func<Task> work)
        {
            try
            {
                await work().ConfigureAwait(false);
                return null;
            }
            catch (MuxCloudException e)
            {
                return e;
            }
        }

        #endregion
    }
}
