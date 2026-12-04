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
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public SignupService(DatabaseDriverBase db, MuxCloudSettings settings, IAccountNotifier notifier, AuditService audit, PasswordService passwords, OneTimeTokenService oneTimeTokens, AttemptLimiter anonymousLimiter)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(notifier);
            ArgumentNullException.ThrowIfNull(audit);
            ArgumentNullException.ThrowIfNull(passwords);
            ArgumentNullException.ThrowIfNull(oneTimeTokens);
            ArgumentNullException.ThrowIfNull(anonymousLimiter);
            _Db = db;
            _Settings = settings;
            _Notifier = notifier;
            _Audit = audit;
            _Passwords = passwords;
            _OneTimeTokens = oneTimeTokens;
            _AnonymousLimiter = anonymousLimiter;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create a user with a personal account and tenant, subscribe it to the free plan, and send the verification email.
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
            if (await _Db.Users.ReadByEmailAsync(normalized, token).ConfigureAwait(false) != null) throw new ConflictException(ErrorCodes.EmailInUse, "An account with this email already exists.");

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

            await _Audit.WriteAsync("auth.signup", "success", tenant.Id, user.Id, "user", user.Id, sourceIp, null, token).ConfigureAwait(false);
            if (_Settings.Auth.RequireEmailVerification)
            {
                await SendVerificationLinkAsync(user, token).ConfigureAwait(false);
            }
            else
            {
                await _Notifier.SendWelcomeAsync(user, token).ConfigureAwait(false);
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
            bool first = user.EmailVerifiedUtc == null;
            if (first)
            {
                user.EmailVerifiedUtc = DateTime.UtcNow;
                await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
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
            User? user = await _Db.Users.ReadByEmailAsync(AccountInput.NormalizeEmail(email), token).ConfigureAwait(false);
            if (user == null || user.EmailVerifiedUtc != null || !user.Active) return;
            await SendVerificationLinkAsync(user, token).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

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
