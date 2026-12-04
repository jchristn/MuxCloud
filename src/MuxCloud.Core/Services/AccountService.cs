namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Security;
    using MuxCloud.Core.Services.Interfaces;

    /// <summary>
    /// Account lifecycle: profile updates, deletion (self-service and administrative), and administrative user updates.
    /// Signup, sessions, and passwords live in <see cref="SignupService"/>, <see cref="SessionService"/>, and
    /// <see cref="PasswordService"/>.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class AccountService
    {
        #region Public-Members

        /// <summary>
        /// Raised when a user's sessions and machines must be disconnected (user disabled or deleted). The argument is the user.
        /// </summary>
        public event EventHandler<User>? UserDisconnected;

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly IAccountNotifier _Notifier;
        private readonly AuditService _Audit;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="notifier">Notifier.</param>
        /// <param name="audit">Audit service.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public AccountService(DatabaseDriverBase db, IAccountNotifier notifier, AuditService audit)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(notifier);
            ArgumentNullException.ThrowIfNull(audit);
            _Db = db;
            _Notifier = notifier;
            _Audit = audit;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Update a user's name.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="firstName">First name, or null to keep.</param>
        /// <param name="lastName">Last name, or null to keep.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Updated user.</returns>
        /// <exception cref="MuxCloudException">400 when a value is too long.</exception>
        public Task<User> UpdateProfileAsync(User user, string? firstName, string? lastName, CancellationToken token = default)
        {
            return UpdateProfileAsync(user, firstName, lastName, null, token);
        }

        /// <summary>
        /// Update a user's name and preferred locale.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="firstName">First name, or null to keep.</param>
        /// <param name="lastName">Last name, or null to keep.</param>
        /// <param name="locale">Locale (a supported code or a regional tag of one), or null to keep.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Updated user.</returns>
        /// <exception cref="MuxCloudException">400 when a value is too long or the locale is not supported.</exception>
        public async Task<User> UpdateProfileAsync(User user, string? firstName, string? lastName, string? locale, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            string? code = null;
            if (locale != null)
            {
                code = SupportedLocales.TryNormalize(locale);
                if (code == null) throw InvalidInputException.ForField("locale", "Invalid", "locale must be one of " + String.Join(", ", SupportedLocales.All) + ".");
            }

            if (firstName != null) user.FirstName = AccountInput.Limit(firstName, 100, "firstName");
            if (lastName != null) user.LastName = AccountInput.Limit(lastName, 100, "lastName");
            if (code != null) user.Locale = code;
            return await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Delete a user and everything they own: machines (their tunnels close), sessions, tokens, push devices, subscriptions, overrides,
        /// tenant, and account.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="machines">Machine service, used to revoke and delete the user's machines.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">409 for a protected user, 409 LastOwner while the user is the last owner of a team tenant.</exception>
        public async Task DeleteUserAsync(User user, MachineService machines, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(machines);
            if (user.IsProtected) throw new ConflictException("The protected administrator cannot be deleted.");
            foreach (UserTenant tenant in await _Db.Memberships.ListTenantsAsync(user.Id, token).ConfigureAwait(false))
            {
                if (tenant.IsPersonal || tenant.Membership.Role != RoleNames.Owner) continue;
                if (await _Db.Memberships.CountOwnersAsync(tenant.Membership.TenantId, token).ConfigureAwait(false) <= 1)
                {
                    throw new ConflictException(ErrorCodes.LastOwner, "You are the last owner of " + tenant.TenantName + ". Transfer ownership or delete that tenant first.");
                }
            }

            // Revoking first closes the machines' tunnels; the rows then go in one transaction, so a failure leaves nothing
            // half deleted and the deletion can be repeated.
            List<Machine> revoked = await machines.RevokeAllForUserAsync(user, token).ConfigureAwait(false);
            Account? account = await _Db.Accounts.ReadAsync(user.AccountId, token).ConfigureAwait(false);
            string? ownedAccountId = account != null && !account.IsProtected && account.OwnerUserId == user.Id ? account.Id : null;
            await _Db.Cascades.DeleteUserAsync(user.TenantId, user.Id, ownedAccountId, token).ConfigureAwait(false);
            await machines.CompleteDeletionAsync(user, revoked, token).ConfigureAwait(false);
            UserDisconnected?.Invoke(this, user);
            await _Audit.WriteAsync("account.delete", "success", user.TenantId, user.Id, "user", user.Id, null, null, token).ConfigureAwait(false);
            await _Notifier.SendAccountDeletedAsync(user, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Delete the caller's own account after confirming the password.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="password">Current password.</param>
        /// <param name="machines">Machine service.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">401 InvalidCredentials, 409 for a protected user.</exception>
        public async Task DeleteOwnAccountAsync(AuthenticatedPrincipal principal, string? password, MachineService machines, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            if (!PasswordHasher.Verify(password, principal.User.PasswordHash, principal.User.PasswordSalt, principal.User.PasswordIterations)) throw AuthenticationRequiredException.InvalidCredentials();
            await DeleteUserAsync(principal.User, machines, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Administrative update of a user. Disabling a user revokes their sessions and disconnects their machines.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="active">Active flag, or null.</param>
        /// <param name="isAdmin">Admin flag, or null.</param>
        /// <param name="emailVerified">Verified flag, or null.</param>
        /// <param name="firstName">First name, or null.</param>
        /// <param name="lastName">Last name, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Updated user.</returns>
        /// <exception cref="MuxCloudException">409 when disabling or demoting the protected administrator.</exception>
        public async Task<User> AdminUpdateAsync(User user, bool? active, bool? isAdmin, bool? emailVerified, string? firstName, string? lastName, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            if (user.IsProtected && (active == false || isAdmin == false)) throw new ConflictException("The protected administrator cannot be disabled or demoted.");
            bool disabling = active == false && user.Active;
            if (active.HasValue) user.Active = active.Value;
            if (isAdmin.HasValue) user.IsAdmin = isAdmin.Value;
            if (emailVerified.HasValue) user.EmailVerifiedUtc = emailVerified.Value ? (user.EmailVerifiedUtc ?? DateTime.UtcNow) : null;
            if (firstName != null) user.FirstName = AccountInput.Limit(firstName, 100, "firstName");
            if (lastName != null) user.LastName = AccountInput.Limit(lastName, 100, "lastName");
            await _Db.Users.UpdateAsync(user, token).ConfigureAwait(false);
            if (disabling)
            {
                await _Db.Sessions.RevokeAllForUserAsync(null, user.Id, null, "user disabled", DateTime.UtcNow, token).ConfigureAwait(false);
                UserDisconnected?.Invoke(this, user);
            }

            return user;
        }

        #endregion
    }
}
