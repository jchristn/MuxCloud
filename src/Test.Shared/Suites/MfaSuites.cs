namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Core.Security;
    using Touchstone.Core;

    /// <summary>
    /// MFA (ENDPOINT_SYNC_PLAN.md P3.9): enrollment with password step-up, the TOTP window and replay guard, recovery
    /// codes, sign-in answering 202 MfaRequired, enrollment of machines asking for a code, turning MFA off, and the
    /// administrator reset.
    /// </summary>
    public static class MfaSuites
    {
        #region Private-Members

        private const string _Bob = "bob@example.com";
        private const string _Password = "tenant password 123";

        #endregion

        #region Public-Methods

        /// <summary>
        /// MFA suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Mfa()
        {
            const string suite = "Mfa";
            return new TestSuiteDescriptor(suite, "Multi-factor authentication", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "TotpWindow", "Codes match RFC 6238 vectors and are accepted one step either side of now, never two", () =>
                {
                    string rfc = Totp.Base32Encode(System.Text.Encoding.ASCII.GetBytes("12345678901234567890"));
                    TestAssert.Equal("287082", Totp.Compute(rfc, 59 / Totp.StepSeconds), "RFC 6238 at 59 s");
                    TestAssert.Equal("081804", Totp.Compute(rfc, 1111111109L / Totp.StepSeconds), "RFC 6238 at 1111111109 s");
                    string secret = Totp.NewSecret();
                    DateTime now = DateTime.UtcNow;
                    long step = Totp.StepAt(now);
                    for (long offset = -Totp.Window; offset <= Totp.Window; offset++) TestAssert.Equal(step + offset, Totp.Match(secret, Totp.Compute(secret, step + offset), now), "offset " + offset);
                    TestAssert.Equal(-1L, Totp.Match(secret, Totp.Compute(secret, step - 2), now), "two steps behind");
                    TestAssert.Equal(-1L, Totp.Match(secret, Totp.Compute(secret, step + 2), now), "two steps ahead");
                    TestAssert.Equal(-1L, Totp.Match(secret, "12345", now), "too short");
                    TestAssert.True(Totp.Uri("Mux Cloud", "bob@example.com", secret).StartsWith("otpauth://totp/", StringComparison.Ordinal), "otpauth URI");
                }),
                Cases.Async(suite, "EnrollStepUp", "Enrollment needs the password, confirmation needs a current code, and confirming returns ten recovery codes once", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient b = await SignedInAsync(f, token).ConfigureAwait(false))
                    {
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await b.PostAsync("/v3.0/api/account/mfa/enroll", ServerFixture.Json(new PasswordConfirmRequest { Password = "wrong" }), token).ConfigureAwait(false)).StatusCode, "password required");
                        MfaEnrollment enrollment = await BeginAsync(b, token).ConfigureAwait(false);
                        TestAssert.True(enrollment.OtpauthUri.Contains(enrollment.Secret, StringComparison.Ordinal), "uri carries the secret");
                        MfaStatus pending = await ServerFixture.ReadAsync<MfaStatus>(await b.GetAsync("/v3.0/api/account/mfa", token).ConfigureAwait(false), token).ConfigureAwait(false);
                        TestAssert.True(pending.Pending && !pending.Enabled, "pending");
                        HttpResponseMessage bad = await b.PostAsync("/v3.0/api/account/mfa/confirm", ServerFixture.Json(new MfaCodeRequest { Code = "000000" }), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.BadRequest, bad.StatusCode, "wrong code");
                        TestAssert.True((await bad.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("InvalidMfaCode", StringComparison.Ordinal), "InvalidMfaCode");
                        long step = await StableStepAsync(token).ConfigureAwait(false);
                        RecoveryCodesResult codes = await ConfirmAsync(b, enrollment.Secret, step - 1, token).ConfigureAwait(false);
                        TestAssert.True(codes.RecoveryCodes.Count == 10 && codes.RecoveryCodes.All(c => c.Length == 11 && c[5] == '-') && codes.RecoveryCodes.Distinct().Count() == 10, "ten recovery codes");
                        MfaStatus on = await ServerFixture.ReadAsync<MfaStatus>(await b.GetAsync("/v3.0/api/account/mfa", token).ConfigureAwait(false), token).ConfigureAwait(false);
                        TestAssert.True(on.Enabled && !on.Pending && on.RecoveryCodesRemaining == 10, "enabled");
                        TestAssert.Equal(HttpStatusCode.Conflict, (await b.PostAsync("/v3.0/api/account/mfa/enroll", ServerFixture.Json(new PasswordConfirmRequest { Password = _Password }), token).ConfigureAwait(false)).StatusCode, "already on");
                        TestAssert.True((await f.Server.Database.Mfa.ReadFactorAsync((await f.Server.Database.Users.ReadByEmailAsync(_Bob, token).ConfigureAwait(false))!.Id, token).ConfigureAwait(false))!.SecretEncrypted.IndexOf(enrollment.Secret, StringComparison.Ordinal) < 0, "secret stored encrypted");
                    }
                }),
                Cases.Async(suite, "LoginMfaRequired", "With MFA on, sign-in answers 202 MfaRequired; a current code or a recovery code finishes it once, and a used code is refused", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient b = await SignedInAsync(f, token).ConfigureAwait(false))
                    using (HttpClient anon = f.BearerClient(null))
                    {
                        MfaEnrollment enrollment = await BeginAsync(b, token).ConfigureAwait(false);
                        long step = await StableStepAsync(token).ConfigureAwait(false);
                        RecoveryCodesResult codes = await ConfirmAsync(b, enrollment.Secret, step - 1, token).ConfigureAwait(false);
                        MfaRequiredResponse challenge = await ChallengeAsync(anon, token).ConfigureAwait(false);
                        TestAssert.True(challenge.Code == "MfaRequired" && challenge.MfaToken.StartsWith("mfc_", StringComparison.Ordinal), "challenge");
                        TestAssert.Equal(HttpStatusCode.BadRequest, (await FinishAsync(anon, challenge.MfaToken, Totp.Compute(enrollment.Secret, step - 1), token).ConfigureAwait(false)).StatusCode, "the code used to confirm is spent");
                        HttpResponseMessage done = await FinishAsync(anon, challenge.MfaToken, Totp.Compute(enrollment.Secret, step), token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.OK, done.StatusCode, "signed in with a code");
                        LoginResponse login = await ServerFixture.ReadAsync<LoginResponse>(done, token).ConfigureAwait(false);
                        TestAssert.True(login.Status == LoginStatus.Authenticated && !String.IsNullOrEmpty(login.AccessToken), "tokens");
                        TestAssert.Equal(HttpStatusCode.BadRequest, (await FinishAsync(anon, challenge.MfaToken, Totp.Compute(enrollment.Secret, step + 1), token).ConfigureAwait(false)).StatusCode, "challenge token is single use");

                        MfaRequiredResponse second = await ChallengeAsync(anon, token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.OK, (await FinishAsync(anon, second.MfaToken, codes.RecoveryCodes[0].ToUpperInvariant(), token).ConfigureAwait(false)).StatusCode, "recovery code");
                        MfaRequiredResponse third = await ChallengeAsync(anon, token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.BadRequest, (await FinishAsync(anon, third.MfaToken, codes.RecoveryCodes[0], token).ConfigureAwait(false)).StatusCode, "a recovery code works once");
                        TestAssert.Equal(9L, (await ServerFixture.ReadAsync<MfaStatus>(await b.GetAsync("/v3.0/api/account/mfa", token).ConfigureAwait(false), token).ConfigureAwait(false)).RecoveryCodesRemaining, "nine left");

                        using (HttpClient enroll = f.BearerClient(null))
                        {
                            EnrollRequest request = new EnrollRequest { Email = _Bob, Password = _Password, MachineName = "box", Fingerprint = "fp-mfa-0000000001" };
                            HttpResponseMessage refused = await enroll.PostAsync("/v3.0/api/machines/enroll", ServerFixture.Json(request), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode, "machine enrollment asks for a code");
                            TestAssert.True((await refused.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("MfaRequired", StringComparison.Ordinal), "MfaRequired");
                        }

                        EnrollResponse enrolled = await f.EnrollAsync(_Bob, _Password, "box", token, null, Totp.Compute(enrollment.Secret, step + 1)).ConfigureAwait(false);
                        TestAssert.True(enrolled.MachineId.Length > 0, "enrolled with a code");
                    }
                }),
                Cases.Async(suite, "DisableAndReset", "Replacing recovery codes and turning MFA off need a code; an administrator can turn a user's MFA off", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    using (HttpClient b = await SignedInAsync(f, token).ConfigureAwait(false))
                    using (HttpClient anon = f.BearerClient(null))
                    using (HttpClient a = f.BearerClient((await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false)).AccessToken))
                    {
                        MfaEnrollment enrollment = await BeginAsync(b, token).ConfigureAwait(false);
                        long step = await StableStepAsync(token).ConfigureAwait(false);
                        RecoveryCodesResult first = await ConfirmAsync(b, enrollment.Secret, step - 1, token).ConfigureAwait(false);
                        TestAssert.Equal(HttpStatusCode.BadRequest, (await b.PostAsync("/v3.0/api/account/mfa/recovery-codes", ServerFixture.Json(new MfaCodeRequest { Code = "000000" }), token).ConfigureAwait(false)).StatusCode, "replacing codes needs a code");
                        RecoveryCodesResult replaced = await ServerFixture.ReadAsync<RecoveryCodesResult>(await b.PostAsync("/v3.0/api/account/mfa/recovery-codes", ServerFixture.Json(new MfaCodeRequest { Code = Totp.Compute(enrollment.Secret, step) }), token).ConfigureAwait(false), token).ConfigureAwait(false);
                        TestAssert.True(replaced.RecoveryCodes.Count == 10 && !replaced.RecoveryCodes.Intersect(first.RecoveryCodes).Any(), "new codes");
                        TestAssert.Equal(HttpStatusCode.BadRequest, (await FinishAsync(anon, (await ChallengeAsync(anon, token).ConfigureAwait(false)).MfaToken, first.RecoveryCodes[1], token).ConfigureAwait(false)).StatusCode, "old codes no longer work");
                        TestAssert.Equal(HttpStatusCode.Unauthorized, (await b.PostAsync("/v3.0/api/account/mfa/disable", ServerFixture.Json(new MfaDisableRequest { Password = "wrong", Code = replaced.RecoveryCodes[0] }), token).ConfigureAwait(false)).StatusCode, "disable needs the password");
                        TestAssert.Equal(HttpStatusCode.BadRequest, (await b.PostAsync("/v3.0/api/account/mfa/disable", ServerFixture.Json(new MfaDisableRequest { Password = _Password, Code = "000000" }), token).ConfigureAwait(false)).StatusCode, "disable needs a code");
                        TestAssert.Equal(HttpStatusCode.NoContent, (await b.PostAsync("/v3.0/api/account/mfa/disable", ServerFixture.Json(new MfaDisableRequest { Password = _Password, Code = replaced.RecoveryCodes[0] }), token).ConfigureAwait(false)).StatusCode, "disabled");
                        TestAssert.Equal(LoginStatus.Authenticated, (await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).Status, "plain sign-in again");

                        MfaEnrollment again = await BeginAsync(b, token).ConfigureAwait(false);
                        await ConfirmAsync(b, again.Secret, Totp.StepAt(DateTime.UtcNow), token).ConfigureAwait(false);
                        User bob = (await f.Server.Database.Users.ReadByEmailAsync(_Bob, token).ConfigureAwait(false))!;
                        TestAssert.Equal(HttpStatusCode.Forbidden, (await b.DeleteAsync("/v3.0/api/admin/users/" + bob.Id + "/mfa", token).ConfigureAwait(false)).StatusCode, "reset needs an administrator");
                        TestAssert.Equal(HttpStatusCode.NoContent, (await a.DeleteAsync("/v3.0/api/admin/users/" + bob.Id + "/mfa", token).ConfigureAwait(false)).StatusCode, "administrator reset");
                        TestAssert.Equal(LoginStatus.Authenticated, (await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).Status, "no MFA after reset");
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

        private static async Task<MfaEnrollment> BeginAsync(HttpClient client, CancellationToken token)
        {
            HttpResponseMessage response = await client.PostAsync("/v3.0/api/account/mfa/enroll", ServerFixture.Json(new PasswordConfirmRequest { Password = _Password }), token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, "enrollment started");
            return await ServerFixture.ReadAsync<MfaEnrollment>(response, token).ConfigureAwait(false);
        }

        private static async Task<RecoveryCodesResult> ConfirmAsync(HttpClient client, string secret, long step, CancellationToken token)
        {
            HttpResponseMessage response = await client.PostAsync("/v3.0/api/account/mfa/confirm", ServerFixture.Json(new MfaCodeRequest { Code = Totp.Compute(secret, step) }), token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, "confirmed");
            return await ServerFixture.ReadAsync<RecoveryCodesResult>(response, token).ConfigureAwait(false);
        }

        private static async Task<MfaRequiredResponse> ChallengeAsync(HttpClient anon, CancellationToken token)
        {
            HttpResponseMessage response = await anon.PostAsync("/v3.0/api/auth/login", ServerFixture.Json(new LoginRequest { Email = _Bob, Password = _Password, Client = "mobile" }), token).ConfigureAwait(false);
            TestAssert.Equal(HttpStatusCode.Accepted, response.StatusCode, "202 MfaRequired");
            return await ServerFixture.ReadAsync<MfaRequiredResponse>(response, token).ConfigureAwait(false);
        }

        private static Task<HttpResponseMessage> FinishAsync(HttpClient anon, string mfaToken, string code, CancellationToken token)
        {
            return anon.PostAsync("/v3.0/api/auth/login/mfa", ServerFixture.Json(new LoginMfaRequest { MfaToken = mfaToken, Code = code, Client = "mobile" }), token);
        }

        private static async Task<long> StableStepAsync(CancellationToken token)
        {
            DateTime now = DateTime.UtcNow;
            double into = (now - DateTime.UnixEpoch).TotalSeconds % Totp.StepSeconds;
            if (into > Totp.StepSeconds - 8) await Task.Delay(TimeSpan.FromSeconds(Totp.StepSeconds - into + 0.5), token).ConfigureAwait(false);
            return Totp.StepAt(DateTime.UtcNow);
        }

        #endregion
    }
}
