namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Tenant invitations: by email with a role (never owner), single use, expiring after <see cref="ExpiryDays"/> days,
    /// delivered by email with a link to the invitations inbox, and accepted or declined there by the signed-in user whose
    /// email they were sent to. Personal tenants cannot invite.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class InvitationService
    {
        #region Public-Members

        /// <summary>
        /// Days an invitation stays open.
        /// </summary>
        public const int ExpiryDays = 7;

        /// <summary>
        /// Days over which a user's invitations are counted against <see cref="InvitationSettings.MaxPerUserPerWeek"/>.
        /// </summary>
        public const int LimitDays = 7;

        /// <summary>
        /// Days the record of who sent an invitation outlives its tenant.
        /// </summary>
        public const int OrphanDays = 30;

        #endregion

        #region Private-Members

        // Counting and inserting must not interleave for one sender, or parallel requests pass the limit together. Senders
        // share a fixed set of locks by hash. The locks are per server node.
        private readonly SemaphoreSlim[] _SenderLocks = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
        private readonly DatabaseDriverBase _Db;
        private readonly MuxCloudSettings _Settings;
        private readonly IAccountNotifier _Notifier;
        private readonly SessionService _Sessions;
        private readonly AuditService _Audit;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="settings">Settings (public URL).</param>
        /// <param name="notifier">Sends the invitation email.</param>
        /// <param name="sessions">Authorization cache, invalidated on acceptance.</param>
        /// <param name="audit">Audit service.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public InvitationService(DatabaseDriverBase db, MuxCloudSettings settings, IAccountNotifier notifier, SessionService sessions, AuditService audit)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(notifier);
            ArgumentNullException.ThrowIfNull(sessions);
            ArgumentNullException.ThrowIfNull(audit);
            _Db = db;
            _Settings = settings;
            _Notifier = notifier;
            _Sessions = sessions;
            _Audit = audit;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Invite an email address to the caller's tenant. Each user may send
        /// <see cref="InvitationSettings.MaxPerUserPerWeek"/> invitations in <see cref="LimitDays"/> days, across every
        /// tenant; revoked, declined, and expired ones count.
        /// </summary>
        /// <param name="principal">Caller (invitations.manage).</param>
        /// <param name="email">Address.</param>
        /// <param name="role">admin, member, or viewer. Default member.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Invitation.</returns>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        /// <exception cref="MuxCloudException">400 for a bad email or role, 409 for a personal tenant, an existing member, or a pending invitation, 429 when the caller has reached the limit.</exception>
        public async Task<Invitation> CreateAsync(AuthenticatedPrincipal principal, string? email, string? role, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            Tenant tenant = await _Db.Tenants.ReadAsync(principal.TenantId, token).ConfigureAwait(false) ?? throw new ResourceNotFoundException("Tenant");
            if (tenant.IsPersonal) throw new ConflictException("A personal tenant cannot be shared. Create a team tenant and invite people there.");
            string address = (email ?? String.Empty).Trim();
            AccountInput.ValidateEmail(address);
            string chosen = String.IsNullOrWhiteSpace(role) ? RoleNames.Member : role.Trim();
            if (!RoleNames.IsTenantRole(chosen) || chosen == RoleNames.Owner) throw InvalidInputException.ForField("role", "Invalid", "role must be admin, member, or viewer. Make someone owner by transferring ownership.");
            string normalized = AccountInput.NormalizeEmail(address);
            User? existing = await _Db.Users.ReadByEmailAsync(normalized, token).ConfigureAwait(false);
            if (existing != null && await _Db.Memberships.ReadAsync(tenant.Id, existing.Id, token).ConfigureAwait(false) != null) throw new ConflictException(address + " is already a member.");
            Invitation invitation;
            SemaphoreSlim sender = _SenderLocks[(uint)principal.User.Id.GetHashCode(StringComparison.Ordinal) % (uint)_SenderLocks.Length];
            await sender.WaitAsync(token).ConfigureAwait(false);
            try
            {
                DateTime now = DateTime.UtcNow;
                if (await _Db.Invitations.ReadPendingAsync(tenant.Id, normalized, now, token).ConfigureAwait(false) != null) throw new ConflictException(address + " already has a pending invitation. Revoke it to send a new one.");
                await RequireBudgetAsync(principal, tenant.Id, now, sourceIp, token).ConfigureAwait(false);
                invitation = new Invitation
                {
                    TenantId = tenant.Id,
                    Email = address,
                    EmailNormalized = normalized,
                    Role = chosen,
                    InvitedByUserId = principal.User.Id,
                    ExpiresUtc = now.AddDays(ExpiryDays)
                };
                await _Db.Invitations.CreateAsync(invitation, token).ConfigureAwait(false);
            }
            finally
            {
                sender.Release();
            }

            await _Audit.WriteAsync("invitation.create", "success", tenant.Id, principal.User.Id, "invitation", invitation.Id, sourceIp, chosen, token).ConfigureAwait(false);
            string inviter = (principal.User.FirstName + " " + principal.User.LastName).Trim();
            await _Notifier.SendInvitationAsync(invitation, tenant.Name, inviter.Length > 0 ? inviter : principal.User.Email, _Settings.Server.PublicUrl + "/invitations", existing != null ? existing.Locale : principal.User.Locale, token).ConfigureAwait(false);
            return invitation;
        }

        /// <summary>
        /// A page of the caller's tenant's invitations, every status.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        public Task<PagedResult<Invitation>> ListAsync(AuthenticatedPrincipal principal, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            return _Db.Invitations.EnumerateForTenantAsync(principal.TenantId, query, token);
        }

        /// <summary>
        /// The email addresses of the users who sent invitations.
        /// </summary>
        /// <param name="invitations">Invitations.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Address by user id; users since deleted are absent.</returns>
        /// <exception cref="ArgumentNullException">invitations is null.</exception>
        public async Task<Dictionary<string, string>> SenderEmailsAsync(IEnumerable<Invitation> invitations, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(invitations);
            Dictionary<string, string> emails = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string userId in invitations.Select(i => i.InvitedByUserId).Distinct(StringComparer.Ordinal))
            {
                User? user = await _Db.Users.ReadAsync(userId, token).ConfigureAwait(false);
                if (user != null) emails[userId] = user.Email;
            }

            return emails;
        }

        /// <summary>
        /// Revoke a pending invitation of the caller's tenant.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="id">Invitation.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Revoked invitation.</returns>
        /// <exception cref="MuxCloudException">404 when missing or no longer pending.</exception>
        public async Task<Invitation> RevokeAsync(AuthenticatedPrincipal principal, string? id, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            Invitation? invitation = String.IsNullOrWhiteSpace(id) ? null : await _Db.Invitations.ReadAsync(principal.TenantId, id, token).ConfigureAwait(false);
            if (invitation == null || invitation.Status != "pending") throw new ResourceNotFoundException("Invitation");
            invitation.Status = "revoked";
            invitation.Active = false;
            if (!await _Db.Invitations.UpdateAsync(invitation, true, token).ConfigureAwait(false)) throw new ResourceNotFoundException("Invitation");
            await _Audit.WriteAsync("invitation.revoke", "success", principal.TenantId, principal.User.Id, "invitation", invitation.Id, sourceIp, null, token).ConfigureAwait(false);
            return invitation;
        }

        /// <summary>
        /// A page of the pending, unexpired invitations sent to the user's email.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public Task<PagedResult<Invitation>> InboxAsync(User user, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return _Db.Invitations.EnumeratePendingForEmailAsync(user.EmailNormalized, DateTime.UtcNow, query, token);
        }

        /// <summary>
        /// Accept an invitation sent to the user's email: they become a member with its role. An invitation works once.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="id">Invitation.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The new membership with its tenant.</returns>
        /// <exception cref="MuxCloudException">404 when missing, used, expired, revoked, or for another email.</exception>
        public async Task<UserTenant> AcceptAsync(User user, string? id, string? sourceIp, CancellationToken token = default)
        {
            Invitation invitation = await OpenForAsync(user, id, token).ConfigureAwait(false);
            Tenant tenant = await _Db.Tenants.ReadAsync(invitation.TenantId, token).ConfigureAwait(false) ?? throw new ResourceNotFoundException("Invitation");
            invitation.Status = "accepted";
            invitation.AcceptedUtc = DateTime.UtcNow;
            invitation.AcceptedByUserId = user.Id;
            invitation.Active = false;
            if (!await _Db.Invitations.UpdateAsync(invitation, true, token).ConfigureAwait(false)) throw new ResourceNotFoundException("Invitation");
            TenantMembership? membership = await _Db.Memberships.ReadAsync(tenant.Id, user.Id, token).ConfigureAwait(false);
            if (membership == null)
            {
                membership = await _Db.Memberships.CreateAsync(new TenantMembership { TenantId = tenant.Id, UserId = user.Id, Role = invitation.Role }, token).ConfigureAwait(false);
            }

            _Sessions.Authorization.InvalidateMembership(tenant.Id, user.Id);
            await _Audit.WriteAsync("invitation.accept", "success", tenant.Id, user.Id, "invitation", invitation.Id, sourceIp, invitation.Role, token).ConfigureAwait(false);
            return new UserTenant { Membership = membership, TenantName = tenant.Name, IsPersonal = tenant.IsPersonal };
        }

        /// <summary>
        /// Decline an invitation sent to the user's email.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="id">Invitation.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">404 when missing, used, expired, revoked, or for another email.</exception>
        public async Task DeclineAsync(User user, string? id, string? sourceIp, CancellationToken token = default)
        {
            Invitation invitation = await OpenForAsync(user, id, token).ConfigureAwait(false);
            invitation.Status = "declined";
            invitation.Active = false;
            if (!await _Db.Invitations.UpdateAsync(invitation, true, token).ConfigureAwait(false)) throw new ResourceNotFoundException("Invitation");
            await _Audit.WriteAsync("invitation.decline", "success", invitation.TenantId, user.Id, "invitation", invitation.Id, sourceIp, null, token).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private async Task RequireBudgetAsync(AuthenticatedPrincipal principal, string tenantId, DateTime now, string? sourceIp, CancellationToken token)
        {
            int limit = _Settings.Invitations.MaxPerUserPerWeek;
            TimeSpan window = TimeSpan.FromDays(LimitDays);
            List<DateTime> sent = await _Db.Invitations.ReadSentTimesAsync(principal.User.Id, now - window, token).ConfigureAwait(false);
            if (sent.Count < limit) return;
            await _Audit.WriteAsync("invitation.create", "denied", tenantId, principal.User.Id, "invitation", null, sourceIp, "limit of " + limit + " in " + LimitDays + " days", token).ConfigureAwait(false);
            // The next one is allowed when enough of the oldest have left the window.
            TimeSpan wait = limit == 0 ? window : sent[sent.Count - limit] + window - now;
            throw new InvitationLimitException(limit, (int)Math.Ceiling(wait.TotalSeconds));
        }

        private async Task<Invitation> OpenForAsync(User user, string? id, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(user);
            Invitation? invitation = String.IsNullOrWhiteSpace(id) ? null : await _Db.Invitations.ReadAsync(id, token).ConfigureAwait(false);
            if (invitation == null || invitation.Status != "pending" || invitation.ExpiresUtc <= DateTime.UtcNow || invitation.EmailNormalized != user.EmailNormalized)
            {
                throw new ResourceNotFoundException("Invitation");
            }

            return invitation;
        }

        #endregion
    }
}
