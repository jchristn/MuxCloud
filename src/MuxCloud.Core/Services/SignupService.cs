namespace MuxCloud.Core.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;
    using MuxCloud.Core.Telemetry;

    /// <summary>
    /// Onboarding: signup, email verification, and resending the verification email. Each signup gets a personal account and
    /// tenant; email is unique across the service (recorded departures from AUTHENTICATION.md).
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class SignupService
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly MuxCloudSettings _Settings;
        private readonly IAccountNotifier _Notifier;
        private readonly AuditService _Audit;
        private readonly PasswordService _Passwords;
        private readonly OneTimeTokenService _OneTimeTokens;
        private readonly AttemptLimiter _AnonymousLimiter;
        private readonly AnonymousEmailGuard _Guard;
        private readonly EmailDomainScreen _Screen;
        private readonly SignupCaptcha _Captcha;
        private readonly AdminNotificationService _Admins;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="settings">Settings.</param>
        /// <param name="notifier">Notifier.</param>
        /// <param name="audit">Audit service.</param>
        /// <param name="passwords">Password service, for the length policy and hashing.</param>
        /// <param name="oneTimeTokens">One-time token service.</param>
        /// <param name="anonymousLimiter">Per-IP limiter for unauthenticated requests, shared with <see cref="PasswordService"/>.</param>
        /// <param name="guard">Signup and anonymous email limits, shared with <see cref="PasswordService"/>.</param>
        /// <param name="screen">Email domain screen.</param>
        /// <param name="captcha">CAPTCHA check.</param>
        /// <param name="admins">Operator notifications.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public SignupService(DatabaseDriverBase db, MuxCloudSettings settings, IAccountNotifier notifier, AuditService audit, PasswordService passwords, OneTimeTokenService oneTimeTokens, AttemptLimiter anonymousLimiter, AnonymousEmailGuard guard, EmailDomainScreen screen, SignupCaptcha captcha, AdminNotificationService admins)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(notifier);
            ArgumentNullException.ThrowIfNull(audit);
            ArgumentNullException.ThrowIfNull(passwords);
            ArgumentNullException.ThrowIfNull(oneTimeTokens);
            ArgumentNullException.ThrowIfNull(anonymousLimiter);
            ArgumentNullException.ThrowIfNull(guard);
            ArgumentNullException.ThrowIfNull(screen);
            ArgumentNullException.ThrowIfNull(captcha);
            ArgumentNullException.ThrowIfNull(admins);
            _Db = db;
            _Settings = settings;
            _Notifier = notifier;
            _Audit = audit;
            _Passwords = passwords;
            _OneTimeTokens = oneTimeTokens;
            _AnonymousLimiter = anonymousLimiter;
            _Guard = guard;
            _Screen = screen;
            _Captcha = captcha;
            _Admins = admins;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create a user with a personal account and tenant, subscribe it to the free plan, send the verification email, and
        /// tell the operators. Refuses disposable and undeliverable email domains, and more accounts per hour than the settings
        /// allow from one IP or for one address. Requires a CAPTCHA when one is configured.
        /// </summary>
        /// <param name="request">Signup request.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>New user.</returns>
        /// <exception cref="MuxCloudException">400 for invalid input, 409 EmailInUse, 429 when rate limited.</exception>
        public Task<User> SignupAsync(SignupRequest request, string sourceIp, CancellationToken token = default)
        {
            return MuxCloudTelemetry.TraceAsync("auth signup", () => SignupCoreAsync(request, sourceIp, token));
        }

        private async Task<User> SignupCoreAsync(SignupRequest request, string sourceIp, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ConsumeAnonymous(sourceIp);
            string email = (request.Email ?? String.Empty).Trim();
            AccountInput.ValidateEmail(email);
            _Passwords.ValidatePassword(request.Password);
            if (!request.AcceptTerms) throw InvalidInputException.ForField("acceptTerms", "Required", "acceptTerms must be true.");
            string first = AccountInput.Limit(request.FirstName, 100, "firstName");
            string last = AccountInput.Limit(request.LastName, 100, "lastName");
            string normalized = AccountInput.NormalizeEmail(email);
            await RequireAsync(() => _Captcha.RequireAsync(request.CaptchaToken, token), email, sourceIp, token).ConfigureAwait(false);
            if (await _Db.Users.ReadByEmailAsync(normalized, token).ConfigureAwait(false) != null) throw new ConflictException(ErrorCodes.EmailInUse, "An account with this email already exists.");
            await RequireAsync(() => _Screen.RequireAcceptableAsync(email, token), email, sourceIp, token).ConfigureAwait(false);

            _Guard.ReserveSignup(sourceIp, normalized);
            User user;
            try
            {
                if (_Settings.Auth.RequireEmailVerification)
                {
                    _Guard.RequireRecipient(normalized);
                    if (!_Guard.TryReserveSend(OneTimeTokenPurposeEnum.EmailVerification, out int retry)) throw new RateLimitedException(retry);
                }

                user = await CreateAsync(request, email, normalized, first, last, sourceIp, token).ConfigureAwait(false);
            }
            catch (Exception)
            {
                _Guard.ReleaseSignup(sourceIp, normalized);
                throw;
            }

            await _Audit.WriteAsync("auth.signup", "success", user.TenantId, user.Id, "user", user.Id, sourceIp, null, token).ConfigureAwait(false);
            if (_Settings.Auth.RequireEmailVerification)
            {
                await SendVerificationLinkAsync(user, token).ConfigureAwait(false);
            }
            else
            {
                await _Notifier.SendWelcomeAsync(user, token).ConfigureAwait(false);
            }

            await _Admins.RegisteredAsync(user, sourceIp, token).ConfigureAwait(false);
            return user;
        }

        private async Task RequireAsync(Func<Task> check, string email, string sourceIp, CancellationToken token)
        {
            try
            {
                await check().ConfigureAwait(false);
            }
            catch (InvalidInputException)
            {
                await _Admins.RefusedAsync(email, sourceIp, token).ConfigureAwait(false);
                throw;
            }
        }

        private async Task<User> CreateAsync(SignupRequest request, string email, string normalized, string first, string last, string sourceIp, CancellationToken token)
        {
            DateTime now = DateTime.UtcNow;
            Account account = new Account { Name = email };
            Tenant tenant = new Tenant { AccountId = account.Id, Name = email, IsPersonal = true };
            User user = new User
            {
                TenantId = tenant.Id,
                AccountId = account.Id,
                Email = email,
                EmailNormalized = normalized,
                FirstName = first,
                LastName = last,
                TermsVersion = _Settings.Auth.TermsVersion,
                TermsAcceptedUtc = now,
                IsTenantAdmin = true,
                Locale = SupportedLocales.Normalize(request.Locale),
                SignupIp = sourceIp,
                EmailVerifiedUtc = _Settings.Auth.RequireEmailVerification ? null : now
            };
            _Passwords.ApplyPassword(user, request.Password!);
            account.OwnerUserId = user.Id;
            await _Db.Accounts.CreateAsync(account, token).ConfigureAwait(false);
            await _Db.Tenants.CreateAsync(tenant, token).ConfigureAwait(false);
            try
            {
                await _Db.Users.CreateAsync(user, token).ConfigureAwait(false);
                await _Db.Memberships.CreateAsync(new TenantMembership { TenantId = tenant.Id, UserId = user.Id, Role = RoleNames.Owner }, token).ConfigureAwait(false);
            }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                await _Db.Tenants.DeleteAsync(tenant.Id, token).ConfigureAwait(false);
                await _Db.Accounts.DeleteAsync(account.Id, token).ConfigureAwait(false);
                if (await _Db.Users.ReadByEmailAsync(normalized, token).ConfigureAwait(false) != null) throw new ConflictException(ErrorCodes.EmailInUse, "An account with this email already exists.");
                throw;
            }

            Plan? free = await _Db.Plans.ReadByCodeAsync(Constants.FreePlanCode, token).ConfigureAwait(false);
            if (free != null)
            {
                await _Db.Subscriptions.CreateAsync(new Subscription { AccountId = account.Id, TenantId = tenant.Id, PlanId = free.Id, Status = SubscriptionStatusEnum.Active }, token).ConfigureAwait(false);
            }

            return user;
        }

        /// <summary>
        /// Confirm an email address.
        /// </summary>
        /// <param name="value">Token value from the email.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Verified user.</returns>
        /// <exception cref="MuxCloudException">400 InvalidToken.</exception>
        public async Task<User> VerifyEmailAsync(string? value, CancellationToken token = default)
        {
            OneTimeToken record = await _OneTimeTokens.ConsumeAsync(value, OneTimeTokenPurposeEnum.EmailVerification, token).ConfigureAwait(false);
            User user = await _Db.Users.ReadAsync(record.UserId, token).ConfigureAwait(false) ?? throw new InvalidTokenException("The verification link is invalid or has expired.");
            RequireWithinDeadline(user, _Settings);
            bool first = user.EmailVerifiedUtc == null;
            if (first)
            {
                user.EmailVerifiedUtc = DateTime.UtcNow;
                await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
                await _Admins.VerifiedAsync(user, token).ConfigureAwait(false);
                await _Notifier.SendWelcomeAsync(user, token).ConfigureAwait(false);
            }

            await _Audit.WriteAsync("auth.verify", "success", user.TenantId, user.Id, "user", user.Id, null, null, token).ConfigureAwait(false);
            return user;
        }

        /// <summary>
        /// Send a new verification email to an unverified user. Reveals nothing about whether the address exists.
        /// </summary>
        /// <param name="email">Email.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">429 when rate limited.</exception>
        public async Task ResendVerificationAsync(string? email, string sourceIp, CancellationToken token = default)
        {
            ConsumeAnonymous(sourceIp);
            _Guard.RequireRecipient(email);
            User? user = await _Db.Users.ReadByEmailAsync(AccountInput.NormalizeEmail(email), token).ConfigureAwait(false);
            if (user == null || user.EmailVerifiedUtc != null || !user.Active || PastDeadline(user, _Settings, DateTime.UtcNow)) return;
            if (!_Guard.TryReserveSend(OneTimeTokenPurposeEnum.EmailVerification, out _)) return;
            await SendVerificationLinkAsync(user, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Delete accounts that were not verified within the time allowed, with everything that belongs to them. Accounts that
        /// ever signed in, administrators, and protected users are never touched. Sends the owners no email.
        /// </summary>
        /// <param name="nowUtc">Current time, UTC.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Accounts deleted; 0 while email verification is not required.</returns>
        public async Task<long> DeleteExpiredAsync(DateTime nowUtc, CancellationToken token = default)
        {
            if (!_Settings.Auth.RequireEmailVerification) return 0;
            long deleted = 0;
            foreach (User user in await _Db.Users.ListNeverVerifiedAsync(nowUtc.AddMinutes(-_Settings.Signup.UnverifiedLifetimeMinutes), token).ConfigureAwait(false))
            {
                Account? account = await _Db.Accounts.ReadAsync(user.AccountId, token).ConfigureAwait(false);
                if (account != null && account.IsProtected) continue;
                string? owned = account != null && account.OwnerUserId == user.Id ? account.Id : null;
                await _Db.Cascades.DeleteUserAsync(user.TenantId, user.Id, owned, token).ConfigureAwait(false);
                await _Admins.ExpiredAsync(user, token).ConfigureAwait(false);
                deleted++;
            }

            return deleted;
        }

        /// <summary>
        /// Refuse to verify a new account whose time has run out, whether or not it has been deleted yet, so that a click
        /// cannot race the deletion.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="settings">Settings.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="InvalidTokenException">400 when the time has run out.</exception>
        public static void RequireWithinDeadline(User user, MuxCloudSettings settings)
        {
            if (PastDeadline(user, settings, DateTime.UtcNow)) throw new InvalidTokenException("The account was not verified in time. Sign up again.");
        }

        #endregion

        #region Private-Methods

        // The same accounts as IUserMethods.ListNeverVerifiedAsync.
        private static bool PastDeadline(User user, MuxCloudSettings settings, DateTime nowUtc)
        {
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(settings);
            if (!settings.Auth.RequireEmailVerification || user.EmailVerifiedUtc != null || user.LastLoginUtc != null || user.IsAdmin || user.IsProtected) return false;
            return user.CreatedUtc <= nowUtc.AddMinutes(-settings.Signup.UnverifiedLifetimeMinutes);
        }

        private async Task SendVerificationLinkAsync(User user, CancellationToken token)
        {
            string value = await _OneTimeTokens.CreateAsync(user, OneTimeTokenPurposeEnum.EmailVerification, token).ConfigureAwait(false);
            await _Notifier.SendVerificationAsync(user, _Settings.Server.PublicUrl + "/verify?token=" + Uri.EscapeDataString(value), token).ConfigureAwait(false);
        }

        private void ConsumeAnonymous(string sourceIp)
        {
            if (!_AnonymousLimiter.TryConsume("ip:" + (sourceIp ?? String.Empty), out int retry)) throw new RateLimitedException(retry);
        }

        #endregion
    }
}
