namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Services;
    using MuxCloud.Core.Settings;
    using MuxCloud.Email;
    using MuxCloud.Email.Templates;
    using Touchstone.Core;

    /// <summary>
    /// Signup limits, expiry of unverified accounts, anonymous email limits, and operator notifications.
    /// </summary>
    public static class SignupAbuseSuites
    {
        #region Private-Members

        private const string _Password = "correct horse battery";
        private const string _Operator = "ops@example.com";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Signup abuse suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor SignupAbuse()
        {
            const string suite = "SignupAbuse";
            return new TestSuiteDescriptor(suite, "Signup abuse", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "OnePerIpPerHour", "A second account from one IP or one IPv6 /64 answers 429; another IP works; invalid input costs nothing", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token, s => s.Signup.MaxPerAddressPerHour = 1).ConfigureAwait(false))
                    {
                        TestAssert.Equal(400, Status(await Catch(() => f.Signups.SignupAsync(new SignupRequest { Email = "a@example.com", Password = "short", AcceptTerms = true }, "203.0.113.1", token)).ConfigureAwait(false)), "invalid");
                        await SignupAsync(f, "a@example.com", "203.0.113.1", token).ConfigureAwait(false);
                        MuxCloudException? second = await Catch(() => SignupAsync(f, "b@example.com", "203.0.113.1", token)).ConfigureAwait(false);
                        TestAssert.Equal(429, Status(second), "second from the IP");
                        TestAssert.True(second!.RetryAfterSeconds > 3500, "retry in about an hour");
                        await SignupAsync(f, "b@example.com", "2001:db8:1:2::1", token).ConfigureAwait(false);
                        TestAssert.Equal(429, Status(await Catch(() => SignupAsync(f, "c@example.com", "2001:db8:1:2:ffff::9", token)).ConfigureAwait(false)), "same /64");
                        await SignupAsync(f, "c@example.com", "2001:db8:1:3::1", token).ConfigureAwait(false);
                    }
                }),
                Cases.Async(suite, "ParallelSignups", "Parallel signups from one IP create one account", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token, s => s.Signup.MaxPerAddressPerHour = 1).ConfigureAwait(false))
                    {
                        long before = await f.Db.Users.CountAsync(token).ConfigureAwait(false);
                        MuxCloudException?[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() => Catch(() => SignupAsync(f, "p" + i + "@example.com", "203.0.113.1", token)), token))).ConfigureAwait(false);
                        TestAssert.Equal(1, results.Count(r => r == null), "one succeeds");
                        TestAssert.Equal(before + 1, await f.Db.Users.CountAsync(token).ConfigureAwait(false), "one account");
                    }
                }),
                Cases.Sync(suite, "RefundKeepsEarlierAttempts", "Refunding an attempt gives back one, not the whole budget", () =>
                {
                    AttemptLimiter limiter = new AttemptLimiter(3, TimeSpan.FromHours(1), TimeSpan.FromHours(1));
                    for (int i = 0; i < 3; i++) TestAssert.True(limiter.TryConsume("k", out _), "attempt " + i);
                    TestAssert.True(!limiter.TryConsume("k", out _), "locked");
                    limiter.Refund("k");
                    TestAssert.True(limiter.TryConsume("k", out _), "the refunded attempt");
                    TestAssert.True(!limiter.TryConsume("k", out _), "locked again");
                }),
                Cases.Async(suite, "DomainListRefresh", "The downloaded list replaces the built-in one, survives a restart, never blocks a major provider, and a bad download changes nothing", async (CancellationToken token) =>
                {
                    string file = Path.Combine(Path.GetTempPath(), "domains-" + Guid.NewGuid().ToString("N"), "list.txt");
                    DateTime now = DateTime.UtcNow;
                    using (FakeDomainListHandler handler = new FakeDomainListHandler { Extra = "Fresh-Temp.test\r\ngmail.com\nl.google.com\nco.uk\ncom\nasana.biz\nschool.edu\n# comment\n<html>" })
                    {
                        DisposableDomainList list = new DisposableDomainList(file, handler);
                        TestAssert.True(list.Contains("maildrop.cc") && !list.Contains("a.fresh-temp.test"), "starts with the built-in list");
                        TestAssert.True(!await list.RefreshIfDueAsync(0, now, token).ConfigureAwait(false) && handler.Calls == 0, "0 never downloads");
                        TestAssert.True(await list.RefreshIfDueAsync(24, now, token).ConfigureAwait(false), "first refresh");
                        TestAssert.True(list.Contains("a.fresh-temp.test") && list.Contains("tempmail.lol") && !list.Contains("maildrop.cc"), "downloaded list plus our additions");
                        foreach (string name in new[] { "gmail.com", "aspmx.l.google.com", "yahoo.co.uk", "example.com", "asana.biz", "school.edu" }) TestAssert.True(!list.Contains(name), name + " must not be blocked");
                        TestAssert.True(!await list.RefreshIfDueAsync(24, now.AddHours(23), token).ConfigureAwait(false) && handler.Calls == 2, "not due yet");

                        DisposableDomainList restarted = new DisposableDomainList(file, handler);
                        TestAssert.True(restarted.Contains("fresh-temp.test") && !await restarted.RefreshIfDueAsync(24, now.AddHours(1), token).ConfigureAwait(false) && handler.Calls == 2, "a restart uses the saved copy");

                        foreach (bool down in new[] { true, false })
                        {
                            handler.Down = down;
                            handler.Short = !down;
                            DateTime later = now.AddHours(down ? 25 : 27);
                            int calls = handler.Calls;
                            bool failed = false;
                            try
                            {
                                await list.RefreshIfDueAsync(24, later, token).ConfigureAwait(false);
                            }
                            catch (Exception e) when (e is HttpRequestException || e is InvalidDataException)
                            {
                                failed = true;
                            }

                            TestAssert.True(failed && handler.Calls > calls && list.Contains("fresh-temp.test"), "a failed download keeps the list");
                            calls = handler.Calls;
                            TestAssert.True(!await list.RefreshIfDueAsync(24, later.AddMinutes(30), token).ConfigureAwait(false) && handler.Calls == calls, "no retry within the hour");
                        }
                    }

                    Directory.Delete(Path.GetDirectoryName(file)!, true);
                }),
                Cases.Async(suite, "DomainScreen", "Disposable, blocked, and undeliverable domains are refused; allowed domains and DNS failures pass", async (CancellationToken token) =>
                {
                    MuxCloudSettings settings = new MuxCloudSettings();
                    settings.Signup.BlockedEmailDomains.Add("blocked.test");
                    settings.Signup.AllowedEmailDomains.Add("yopmail.com");
                    FakeMailDomainResolver resolver = new FakeMailDomainResolver();
                    EmailDomainScreen screen = new EmailDomainScreen(settings, resolver);
                    foreach (string email in new[] { "x@maildrop.cc", "x@GuerrillaMailBlock.com", "x@olipii.com", "x@ooynib.com", "x@sub.maildrop.cc", "x@blocked.test", "x@a.blocked.test", "x@tempmail.com", "x@inboxes.com", "x@guerrilla-mail.com", "x@tempmail.lol", "x@temp-mail.io", "x@testmail.app", "x@burnermail.io" })
                    {
                        TestAssert.Equal("DisposableEmail", (await Catch(() => screen.RequireAcceptableAsync(email, token)).ConfigureAwait(false))?.DetailCode, email);
                    }

                    foreach (string email in new[] { "x@gmail.com", "x@qq.com", "x@tuta.io", "x@me.com", "x@yandex.ru", "x@yopmail.com", "x@notmaildrop.cc.example.org", "x@outlook.com", "x@proton.me", "x@icloud.com", "x@fastmail.com", "x@simplelogin.com", "x@duck.com", "x@asana.biz", "x@railway.com", "x@stanford.edu" })
                    {
                        TestAssert.True(await Catch(() => screen.RequireAcceptableAsync(email, token)).ConfigureAwait(false) == null, email + " accepted");
                    }

                    foreach (string server in new[] { "mail.wallywatts.com", "mx.maildrop.cc" })
                    {
                        resolver.Exchange = server;
                        TestAssert.Equal("DisposableEmail", (await Catch(() => screen.RequireAcceptableAsync("x@new-domain.test", token)).ConfigureAwait(false))?.DetailCode, "mail server " + server);
                    }

                    TestAssert.True(await Catch(() => screen.RequireAcceptableAsync("x@yopmail.com", token)).ConfigureAwait(false) == null, "an allowed domain passes whatever its mail server");
                    resolver.Exchange = "aspmx.l.google.com";
                    TestAssert.True(await Catch(() => screen.RequireAcceptableAsync("x@new-domain.test", token)).ConfigureAwait(false) == null, "ordinary mail server");
                    resolver.Exchange = null;
                    resolver.Status = MailDomainStatusEnum.Undeliverable;
                    TestAssert.Equal("UndeliverableEmail", (await Catch(() => screen.RequireAcceptableAsync("x@example.com", token)).ConfigureAwait(false))?.DetailCode, "undeliverable");
                    resolver.Status = MailDomainStatusEnum.Unknown;
                    TestAssert.True(await Catch(() => screen.RequireAcceptableAsync("x@example.com", token)).ConfigureAwait(false) == null, "DNS failure passes");
                    settings.Signup.ScreenEmailDomains = false;
                    TestAssert.True(await Catch(() => screen.RequireAcceptableAsync("x@maildrop.cc", token)).ConfigureAwait(false) == null, "screen off");
                    TestAssert.True(await Catch(() => screen.RequireAcceptableAsync("x@blocked.test", token)).ConfigureAwait(false) != null, "own block list still applies");
                }),
                Cases.Async(suite, "RefusedSignupCreatesNothing", "A refused domain creates no account, sends nothing, and is counted", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token, s => s.Signup.ScreenEmailDomains = true).ConfigureAwait(false))
                    {
                        long before = await f.Db.Users.CountAsync(token).ConfigureAwait(false);
                        TestAssert.Equal(400, Status(await Catch(() => SignupAsync(f, "x@maildrop.cc", "203.0.113.1", token)).ConfigureAwait(false)), "refused");
                        TestAssert.Equal(before, await f.Db.Users.CountAsync(token).ConfigureAwait(false), "no account");
                        TestAssert.Equal(0, f.Notifier.Sent.Count, "no email");
                        TestAssert.Equal(1L, (await f.Admins.BuildDigestAsync(DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddMinutes(1), token).ConfigureAwait(false)).Refused, "counted");
                    }
                }),
                Cases.Async(suite, "UnverifiedExpire", "An expired account cannot verify, then is deleted with its tenant and without an email; the address can sign up again", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        User user = await SignupAsync(f, "late@example.com", "203.0.113.1", token).ConfigureAwait(false);
                        TestAssert.Equal(0L, await f.Signups.DeleteExpiredAsync(DateTime.UtcNow.AddMinutes(59), token).ConfigureAwait(false), "kept before the deadline");
                        await BackdateAsync(f, user, 61, token).ConfigureAwait(false);
                        string link = RecordingNotifier.TokenFrom(f.Notifier.LastVerificationLink);
                        TestAssert.Equal(400, Status(await Catch(() => f.Signups.VerifyEmailAsync(link, token)).ConfigureAwait(false)), "verify after the deadline");
                        await f.Passwords.ForgotPasswordAsync("late@example.com", "203.0.113.1", token).ConfigureAwait(false);
                        TestAssert.Equal(400, Status(await Catch(() => f.Passwords.ResetPasswordAsync(RecordingNotifier.TokenFrom(f.Notifier.LastResetLink), "another password", token)).ConfigureAwait(false)), "reset cannot verify it either");
                        TestAssert.Equal(1L, await f.Signups.DeleteExpiredAsync(DateTime.UtcNow, token).ConfigureAwait(false), "deleted");
                        TestAssert.True(await f.Db.Users.ReadAsync(user.Id, token).ConfigureAwait(false) == null, "user gone");
                        TestAssert.True(await f.Db.Tenants.ReadAsync(user.TenantId, token).ConfigureAwait(false) == null, "tenant gone");
                        TestAssert.True(await f.Db.Accounts.ReadAsync(user.AccountId, token).ConfigureAwait(false) == null, "account gone");
                        TestAssert.True(!f.Notifier.Sent.Any(x => x.StartsWith("account-deleted|", StringComparison.Ordinal)), "no email about it");
                        await SignupAsync(f, "late@example.com", "203.0.113.1", token).ConfigureAwait(false);
                    }
                }),
                Cases.Async(suite, "SweepSparesRealAccounts", "Verified, used, administrator, and protected accounts are never deleted, nor any while verification is off", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        User verified = await SignupAsync(f, "verified@example.com", "203.0.113.1", token).ConfigureAwait(false);
                        await f.Signups.VerifyEmailAsync(RecordingNotifier.TokenFrom(f.Notifier.LastVerificationLink), token).ConfigureAwait(false);
                        User used = await SignupAsync(f, "used@example.com", "203.0.113.2", token).ConfigureAwait(false);
                        used.LastLoginUtc = DateTime.UtcNow;
                        await f.Db.Users.UpdateAsync(used, token).ConfigureAwait(false);
                        User admin = await SignupAsync(f, "admin2@example.com", "203.0.113.3", token).ConfigureAwait(false);
                        admin.IsAdmin = true;
                        await f.Db.Users.UpdateAsync(admin, token).ConfigureAwait(false);
                        User seed = (await f.Db.Users.ReadByEmailAsync(TestSettings.AdminEmail, token).ConfigureAwait(false))!;
                        seed.EmailVerifiedUtc = null;
                        await f.Db.Users.UpdateAsync(seed, token).ConfigureAwait(false);
                        TestAssert.Equal(0L, await f.Signups.DeleteExpiredAsync(DateTime.UtcNow.AddDays(30), token).ConfigureAwait(false), "none deleted");
                        await SignupAsync(f, "open@example.com", "203.0.113.4", token).ConfigureAwait(false);
                        f.Settings.Auth.RequireEmailVerification = false;
                        TestAssert.Equal(0L, await f.Signups.DeleteExpiredAsync(DateTime.UtcNow.AddDays(30), token).ConfigureAwait(false), "verification off");
                        f.Settings.Auth.RequireEmailVerification = true;
                        TestAssert.Equal(1L, await f.Signups.DeleteExpiredAsync(DateTime.UtcNow.AddDays(30), token).ConfigureAwait(false), "only the unverified one");
                        TestAssert.True(await f.Db.Users.ReadAsync(verified.Id, token).ConfigureAwait(false) != null, "verified kept");
                    }
                }),
                Cases.Async(suite, "RecipientLimit", "Resend and reset share a budget per address, and answer alike for unknown addresses", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token, s => s.Email.AnonymousPerRecipientPerHour = 3).ConfigureAwait(false))
                    {
                        await SignupAsync(f, "known@example.com", "203.0.113.1", token).ConfigureAwait(false);
                        await f.Signups.ResendVerificationAsync("known@example.com", "203.0.113.2", token).ConfigureAwait(false);
                        await f.Passwords.ForgotPasswordAsync("KNOWN@example.com", "203.0.113.3", token).ConfigureAwait(false);
                        TestAssert.Equal(429, Status(await Catch(() => f.Passwords.ForgotPasswordAsync("known@example.com", "203.0.113.4", token)).ConfigureAwait(false)), "known address");
                        TestAssert.Equal(3, f.Notifier.Sent.Count(x => x.Contains("known@example.com", StringComparison.Ordinal)), "three emails");
                        for (int i = 0; i < 3; i++) await f.Signups.ResendVerificationAsync("unknown@example.com", "203.0.113.5", token).ConfigureAwait(false);
                        TestAssert.Equal(429, Status(await Catch(() => f.Signups.ResendVerificationAsync("unknown@example.com", "203.0.113.5", token)).ConfigureAwait(false)), "unknown address");
                    }
                }),
                Cases.Async(suite, "ServiceLimit", "At the service limit signup answers 429 and creates nothing, while password resets still go out", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token, s => s.Email.AnonymousPerHour = 2).ConfigureAwait(false))
                    {
                        await SignupAsync(f, "a@example.com", "203.0.113.1", token).ConfigureAwait(false);
                        await SignupAsync(f, "b@example.com", "203.0.113.2", token).ConfigureAwait(false);
                        TestAssert.Equal(429, Status(await Catch(() => SignupAsync(f, "c@example.com", "203.0.113.3", token)).ConfigureAwait(false)), "third signup");
                        TestAssert.True(await f.Db.Users.ReadByEmailAsync("c@example.com", token).ConfigureAwait(false) == null, "no account");
                        await f.Passwords.ForgotPasswordAsync(TestSettings.AdminEmail, "203.0.113.4", token).ConfigureAwait(false);
                        TestAssert.True(f.Notifier.Sent.Any(x => x.StartsWith("reset|" + TestSettings.AdminEmail, StringComparison.Ordinal)), "reset sent");
                    }
                }),
                Cases.Async(suite, "AlertsAndSummary", "Each signup alerts the recipients up to the limit, then one summary follows", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token, s => { s.Notifications.Recipients.Add(_Operator); s.Notifications.SignupAlertsPerHour = 2; s.Notifications.DailyDigest = false; }).ConfigureAwait(false))
                    {
                        for (int i = 0; i < 5; i++) await SignupAsync(f, "u" + i + "@example.com", "203.0.113." + i, token).ConfigureAwait(false);
                        TestAssert.Equal(2, f.Notifier.Sent.Count(x => x.StartsWith("signup-alert|" + _Operator, StringComparison.Ordinal)), "alerts");
                        TestAssert.Equal(0, await f.Admins.RunDueAsync(DateTime.UtcNow, token).ConfigureAwait(false), "nothing due inside the hour");
                        TestAssert.Equal(1, await f.Admins.RunDueAsync(DateTime.UtcNow.AddMinutes(61), token).ConfigureAwait(false), "summary due");
                        TestAssert.True(f.Notifier.Sent.Contains("signup-summary|" + _Operator + "|3"), "three withheld");
                        TestAssert.Equal(0, await f.Admins.RunDueAsync(DateTime.UtcNow.AddMinutes(62), token).ConfigureAwait(false), "once");
                    }
                }),
                Cases.Async(suite, "NoRecipientsNoMail", "Without recipients nobody is notified", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        await SignupAsync(f, "a@example.com", "203.0.113.1", token).ConfigureAwait(false);
                        TestAssert.Equal(0, await f.Admins.RunDueAsync(DateTime.UtcNow.AddDays(2), token).ConfigureAwait(false), "nothing sent");
                        TestAssert.True(!f.Notifier.Sent.Any(x => x.StartsWith("signup-", StringComparison.Ordinal)), "no notifications");
                    }
                }),
                Cases.Async(suite, "DigestOncePerDay", "The digest covers the day, goes out once across restarts, and is retried after a failure", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token, s => { s.Notifications.Recipients.Add(_Operator); s.Notifications.SignupAlertsPerHour = 0; }).ConfigureAwait(false))
                    {
                        // The digest hour is one hour from now, so records written now fall inside the period it covers.
                        DateTime due = DateTime.UtcNow.Date.AddHours(DateTime.UtcNow.Hour + 1);
                        f.Settings.Notifications.DigestHourUtc = due.Hour;
                        await SignupAsync(f, "yes@example.com", "203.0.113.1", token).ConfigureAwait(false);
                        await f.Signups.VerifyEmailAsync(RecordingNotifier.TokenFrom(f.Notifier.LastVerificationLink), token).ConfigureAwait(false);
                        User late = await SignupAsync(f, "late@example.com", "203.0.113.2", token).ConfigureAwait(false);
                        await BackdateAsync(f, late, 120, token).ConfigureAwait(false);
                        await f.Signups.DeleteExpiredAsync(DateTime.UtcNow, token).ConfigureAwait(false);

                        f.Notifier.DigestAccepted = false;
                        TestAssert.Equal(0, await f.Admins.RunDueAsync(due.AddMinutes(1), token).ConfigureAwait(false), "refused by the provider");
                        f.Notifier.DigestAccepted = true;
                        TestAssert.Equal(0, await f.Admins.RunDueAsync(due.AddMinutes(2), token).ConfigureAwait(false), "waits before retrying");
                        TestAssert.Equal(1, await f.Admins.RunDueAsync(due.AddMinutes(17), token).ConfigureAwait(false), "retried");
                        SignupDigest digest = f.Notifier.LastDigest!;
                        TestAssert.Equal(due, digest.ToUtc, "period end");
                        TestAssert.Equal("yes@example.com,late@example.com", String.Join(",", digest.SignedUp.Select(r => r.Message)), "signed up");
                        TestAssert.Equal("yes@example.com", String.Join(",", digest.Verified.Select(r => r.Message)), "verified");
                        TestAssert.Equal("late@example.com", String.Join(",", digest.Expired.Select(r => r.Message)), "expired, though the account is gone");

                        // The record of a sent digest carries the real clock, so move it to the time it stands for.
                        await f.Db.Executor.ExecuteAsync("UPDATE audit_records SET created_utc = @t WHERE event_type = @e", new SqlParameters().Add("t", due.AddMinutes(17)).Add("e", SignupEvents.DigestSent), token).ConfigureAwait(false);
                        AdminNotificationService restarted = new AdminNotificationService(f.Db, f.Settings, f.Notifier, new AuditService(f.Db));
                        TestAssert.Equal(0, await restarted.RunDueAsync(due.AddHours(5), token).ConfigureAwait(false), "not repeated after a restart");
                        TestAssert.Equal(1, await restarted.RunDueAsync(due.AddDays(1).AddMinutes(1), token).ConfigureAwait(false), "next day");
                    }
                }),
                Cases.Sync(suite, "OperatorTemplates", "Operator emails keep hostile input on one line and encoded, and cap long lists", () =>
                {
                    EmailService service = new EmailService(TestSettings.Create(new DatabaseSettings()));
                    EmailRendered alert = service.Render(new SignupAlertEmail { Email = "a@example.com", Name = "Hi\r\nBcc: x@example.com <b>bold</b>", SourceIp = "203.0.113.1" });
                    TestAssert.True(!alert.Subject.Contains('\n') && !alert.Subject.Contains('\r'), "one-line subject");
                    TestAssert.True(!alert.Html.Contains("<b>bold</b>", StringComparison.Ordinal), "encoded");
                    SignupDigest digest = new SignupDigest { SignedUp = Enumerable.Range(0, 250).Select(i => new AuditRecord { Message = "u" + i + "@example.com", SourceIp = "203.0.113.1" }).ToList() };
                    digest.Emails.Add(new AuditRecord { ResourceId = "verify_email", Message = "u1@example.com", Result = "failure" });
                    EmailRendered rendered = service.Render(new SignupDigestEmail { Digest = digest });
                    TestAssert.True(rendered.Text.Contains("and 50 more", StringComparison.Ordinal), "capped");
                    TestAssert.True(rendered.Text.Contains("verify_email: 1", StringComparison.Ordinal) && rendered.Text.Contains("(failure)", StringComparison.Ordinal), "email outcome");
                    TestAssert.True(service.Render(new SignupSummaryEmail { Count = 7 }).Subject.Contains("7 more signups", StringComparison.Ordinal), "summary subject");
                }),
                Cases.Async(suite, "HttpForgedForwardedHeader", "A forged X-Forwarded-For entry does not get around the limit, and sent email is recorded", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token, s => { s.Server.TrustForwardedHeaders = true; s.Signup.MaxPerAddressPerHour = 1; }).ConfigureAwait(false))
                    {
                        TestAssert.Equal(201, await HttpSignupAsync(f, "a@example.com", "198.51.100.1, 203.0.113.9", token).ConfigureAwait(false), "first");
                        TestAssert.Equal(429, await HttpSignupAsync(f, "b@example.com", "198.51.100.2, 203.0.113.9", token).ConfigureAwait(false), "forged first hop");
                        TestAssert.Equal(201, await HttpSignupAsync(f, "b@example.com", "203.0.113.10", token).ConfigureAwait(false), "another client");
                        PagedResult<AuditRecord> emails = await f.Server.Database.Audit.EnumerateAsync(new AuditFilter { EventType = SignupEvents.EmailSent }, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.True(emails.Items.Any(r => r.Message == "a@example.com" && r.ResourceId == "verify_email" && r.Result == "success" && r.TenantId.Length == 0), "email recorded outside any tenant");
                        TestAssert.Equal("203.0.113.9", (await f.Server.Database.Users.ReadByEmailAsync("a@example.com", token).ConfigureAwait(false))?.SignupIp, "the user keeps the address the load balancer saw");
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static Task<User> SignupAsync(CoreFixture f, string email, string ip, CancellationToken token)
        {
            return f.Signups.SignupAsync(new SignupRequest { Email = email, Password = _Password, AcceptTerms = true }, ip, token);
        }

        private static async Task<int> HttpSignupAsync(ServerFixture f, string email, string forwarded, CancellationToken token)
        {
            using (HttpClient client = f.BearerClient(null))
            {
                client.DefaultRequestHeaders.TryAddWithoutValidation("X-Forwarded-For", forwarded);
                using (HttpResponseMessage response = await client.PostAsync("/v3.0/api/auth/signup", ServerFixture.Json(new SignupRequest { Email = email, Password = _Password, AcceptTerms = true }), token).ConfigureAwait(false))
                {
                    return (int)response.StatusCode;
                }
            }
        }

        private static Task<int> BackdateAsync(CoreFixture f, User user, int minutes, CancellationToken token)
        {
            return f.Db.Executor.ExecuteAsync("UPDATE users SET created_utc = @t WHERE id = @id", new SqlParameters().Add("t", DateTime.UtcNow.AddMinutes(-minutes)).Add("id", user.Id), token);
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

        private static int Status(MuxCloudException? e)
        {
            return e == null ? 0 : MuxCloud.Server.Http.ErrorMapper.StatusCode(e);
        }

        #endregion
    }
}
