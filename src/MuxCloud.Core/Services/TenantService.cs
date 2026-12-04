namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Security;

    /// <summary>
    /// Tenant lifecycle and members: create team tenants (each with its own account and free subscription), rename,
    /// transfer ownership, delete (owner, password confirmed, cascading), leave, list members, change roles, and remove
    /// members. A personal tenant belongs to one user: it cannot be deleted, left, transferred, or shared. A tenant always
    /// keeps an owner. Removing or losing a member revokes their sessions and API keys in that tenant.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class TenantService
    {
        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly SessionService _Sessions;
        private readonly MachineService _Machines;
        private readonly AuditService _Audit;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="sessions">Sessions, authorization, and status caches.</param>
        /// <param name="machines">Machines, revoked when a tenant is deleted.</param>
        /// <param name="audit">Audit service.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public TenantService(DatabaseDriverBase db, SessionService sessions, MachineService machines, AuditService audit)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(sessions);
            ArgumentNullException.ThrowIfNull(machines);
            ArgumentNullException.ThrowIfNull(audit);
            _Db = db;
            _Sessions = sessions;
            _Machines = machines;
            _Audit = audit;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// A page of the caller's tenants.
        /// </summary>
        /// <param name="user">User.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public Task<PagedResult<UserTenant>> ListMineAsync(User user, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            return _Db.Memberships.EnumerateTenantsAsync(user.Id, query, token);
        }

        /// <summary>
        /// Create a team tenant owned by the caller, with its own account and the free plan.
        /// </summary>
        /// <param name="user">Caller.</param>
        /// <param name="name">Name, 1 to 100 characters.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The caller's membership in the new tenant.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        /// <exception cref="MuxCloudException">400 for a bad name.</exception>
        public async Task<UserTenant> CreateAsync(User user, string? name, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            string trimmed = Name(name);
            Account account = new Account { Name = trimmed, OwnerUserId = user.Id };
            Tenant tenant = new Tenant { AccountId = account.Id, Name = trimmed, IsPersonal = false };
            TenantMembership membership = new TenantMembership { TenantId = tenant.Id, UserId = user.Id, Role = RoleNames.Owner };
            await _Db.Accounts.CreateAsync(account, token).ConfigureAwait(false);
            await _Db.Tenants.CreateAsync(tenant, token).ConfigureAwait(false);
            await _Db.Memberships.CreateAsync(membership, token).ConfigureAwait(false);
            Plan? free = await _Db.Plans.ReadByCodeAsync(Constants.FreePlanCode, token).ConfigureAwait(false);
            if (free != null)
            {
                await _Db.Subscriptions.CreateAsync(new Subscription { AccountId = account.Id, TenantId = tenant.Id, PlanId = free.Id, Status = SubscriptionStatusEnum.Active }, token).ConfigureAwait(false);
            }

            await _Audit.WriteAsync("tenant.create", "success", tenant.Id, user.Id, "tenant", tenant.Id, sourceIp, trimmed, token).ConfigureAwait(false);
            return new UserTenant { Membership = membership, TenantName = tenant.Name, IsPersonal = false };
        }

        /// <summary>
        /// The caller's tenant.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenant.</returns>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        /// <exception cref="MuxCloudException">404 when the tenant is gone.</exception>
        public async Task<Tenant> ReadAsync(AuthenticatedPrincipal principal, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            return await _Db.Tenants.ReadAsync(principal.TenantId, token).ConfigureAwait(false) ?? throw new ResourceNotFoundException("Tenant");
        }

        /// <summary>
        /// Rename the caller's tenant.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="name">Name, 1 to 100 characters.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Tenant.</returns>
        /// <exception cref="MuxCloudException">400, 404.</exception>
        public async Task<Tenant> RenameAsync(AuthenticatedPrincipal principal, string? name, string? sourceIp, CancellationToken token = default)
        {
            Tenant tenant = await ReadAsync(principal, token).ConfigureAwait(false);
            tenant.Name = Name(name);
            await _Db.Tenants.UpdateAsync(tenant, token).ConfigureAwait(false);
            _Sessions.Authorization.InvalidateTenant(tenant.Id);
            await _Audit.WriteAsync("tenant.update", "success", tenant.Id, principal.User.Id, "tenant", tenant.Id, sourceIp, tenant.Name, token).ConfigureAwait(false);
            return tenant;
        }

        /// <summary>
        /// Delete the caller's team tenant after confirming the password: its machines are revoked (tunnels close) and the
        /// tenant, its account, and everything in them are deleted.
        /// </summary>
        /// <param name="principal">Caller (an owner).</param>
        /// <param name="password">Current password.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">401 InvalidCredentials, 404, 409 for a personal or protected tenant.</exception>
        public async Task DeleteAsync(AuthenticatedPrincipal principal, string? password, string? sourceIp, CancellationToken token = default)
        {
            Tenant tenant = await ReadAsync(principal, token).ConfigureAwait(false);
            if (tenant.IsPersonal || tenant.IsProtected) throw new ConflictException("A personal tenant goes only with its account.");
            if (!PasswordHasher.Verify(password, principal.User.PasswordHash, principal.User.PasswordSalt, principal.User.PasswordIterations)) throw AuthenticationRequiredException.InvalidCredentials();
            List<Machine> machines = await _Machines.RevokeAllForTenantAsync(tenant.Id, principal.User, token).ConfigureAwait(false);
            List<TenantMembership> members = await _Db.Memberships.ListForTenantAsync(tenant.Id, token).ConfigureAwait(false);
            await _Db.Cascades.DeleteAccountAsync(tenant.AccountId, token).ConfigureAwait(false);
            await _Machines.CompleteDeletionAsync(principal.User, machines, token).ConfigureAwait(false);
            _Sessions.Authorization.InvalidateTenant(tenant.Id);
            _Sessions.Status.InvalidateTenant(tenant.Id);
            _Sessions.Status.InvalidateAccount(tenant.AccountId);
            await _Audit.WriteAsync("tenant.delete", "success", tenant.Id, principal.User.Id, "tenant", tenant.Id, sourceIp, members.Count + " members", token).ConfigureAwait(false);
        }

        /// <summary>
        /// Make another member the owner. The caller becomes an administrator.
        /// </summary>
        /// <param name="principal">Caller (an owner).</param>
        /// <param name="userId">New owner, an active member.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The new owner's membership.</returns>
        /// <exception cref="MuxCloudException">400 for the caller, 404 for a non-member, 409 for a personal tenant.</exception>
        public async Task<TenantMembership> TransferAsync(AuthenticatedPrincipal principal, string? userId, string? sourceIp, CancellationToken token = default)
        {
            Tenant tenant = await ReadAsync(principal, token).ConfigureAwait(false);
            if (tenant.IsPersonal) throw new ConflictException("A personal tenant cannot change hands. Create a team tenant to share.");
            if (String.Equals(userId, principal.User.Id, StringComparison.Ordinal)) throw InvalidInputException.ForField("userId", "Self", "You already own this tenant.");
            TenantMembership target = await MemberAsync(tenant.Id, userId, token).ConfigureAwait(false);
            TenantMembership own = await MemberAsync(tenant.Id, principal.User.Id, token).ConfigureAwait(false);
            target.Role = RoleNames.Owner;
            await _Db.Memberships.UpdateAsync(target, token).ConfigureAwait(false);
            own.Role = RoleNames.Admin;
            await _Db.Memberships.UpdateAsync(own, token).ConfigureAwait(false);
            Account? account = await _Db.Accounts.ReadAsync(tenant.AccountId, token).ConfigureAwait(false);
            if (account != null)
            {
                account.OwnerUserId = target.UserId;
                await _Db.Accounts.UpdateAsync(account, token).ConfigureAwait(false);
            }

            _Sessions.Authorization.InvalidateMembership(tenant.Id, target.UserId);
            _Sessions.Authorization.InvalidateMembership(tenant.Id, own.UserId);
            await _Audit.WriteAsync("tenant.transfer", "success", tenant.Id, principal.User.Id, "user", target.UserId, sourceIp, null, token).ConfigureAwait(false);
            return target;
        }

        /// <summary>
        /// Leave the caller's tenant: their sessions and API keys there end.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">409 for a personal tenant, 409 LastOwner for the last owner.</exception>
        public async Task LeaveAsync(AuthenticatedPrincipal principal, string? sourceIp, CancellationToken token = default)
        {
            Tenant tenant = await ReadAsync(principal, token).ConfigureAwait(false);
            if (tenant.IsPersonal) throw new ConflictException("You cannot leave your personal tenant.");
            TenantMembership own = await MemberAsync(tenant.Id, principal.User.Id, token).ConfigureAwait(false);
            await RequireAnotherOwnerAsync(tenant, own, token).ConfigureAwait(false);
            await EndMembershipAsync(tenant.Id, own.UserId, "left the tenant", token).ConfigureAwait(false);
            await _Audit.WriteAsync("tenant.leave", "success", tenant.Id, principal.User.Id, "user", principal.User.Id, sourceIp, null, token).ConfigureAwait(false);
        }

        /// <summary>
        /// A page of the members of the caller's tenant.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        public Task<PagedResult<TenantMember>> ListMembersAsync(AuthenticatedPrincipal principal, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            return _Db.Memberships.EnumerateMembersAsync(principal.TenantId, query, token);
        }

        /// <summary>
        /// A member's effective permissions in the caller's tenant.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="userId">Member.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Effective permissions.</returns>
        /// <exception cref="MuxCloudException">404 for a non-member.</exception>
        public async Task<EffectivePermissions> MemberPermissionsAsync(AuthenticatedPrincipal principal, string? userId, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            await MemberAsync(principal.TenantId, userId, token).ConfigureAwait(false);
            return await _Sessions.Authorization.GetAsync(principal.TenantId, userId!, token).ConfigureAwait(false) ?? throw new ResourceNotFoundException("Member");
        }

        /// <summary>
        /// Change a member's role. Granting or taking away owner needs an owner (tenant.transfer); a tenant keeps at least one owner.
        /// </summary>
        /// <param name="principal">Caller (members.manage).</param>
        /// <param name="userId">Member.</param>
        /// <param name="role">owner, admin, member, or viewer.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Updated membership.</returns>
        /// <exception cref="MuxCloudException">400 for an unknown role, 403 for owner changes by a non-owner, 404, 409 LastOwner or for a personal tenant.</exception>
        public async Task<TenantMembership> UpdateRoleAsync(AuthenticatedPrincipal principal, string? userId, string? role, string? sourceIp, CancellationToken token = default)
        {
            Tenant tenant = await ReadAsync(principal, token).ConfigureAwait(false);
            if (!RoleNames.IsTenantRole(role)) throw InvalidInputException.ForField("role", "Invalid", "role must be owner, admin, member, or viewer.");
            if (tenant.IsPersonal) throw new ConflictException("A personal tenant has one member. Create a team tenant to share.");
            TenantMembership target = await MemberAsync(tenant.Id, userId, token).ConfigureAwait(false);
            if ((role == RoleNames.Owner || target.Role == RoleNames.Owner) && !principal.Has(Permissions.TenantTransfer)) throw AuthorizationService.Denied(principal, Permissions.TenantTransfer, target.UserId);
            if (target.Role == RoleNames.Owner && role != RoleNames.Owner) await RequireAnotherOwnerAsync(tenant, target, token).ConfigureAwait(false);
            target.Role = role!;
            await _Db.Memberships.UpdateAsync(target, token).ConfigureAwait(false);
            _Sessions.Authorization.InvalidateMembership(tenant.Id, target.UserId);
            await _Audit.WriteAsync("member.update", "success", tenant.Id, principal.User.Id, "user", target.UserId, sourceIp, "role " + role, token).ConfigureAwait(false);
            return target;
        }

        /// <summary>
        /// Remove a member: their sessions and API keys in the tenant end.
        /// </summary>
        /// <param name="principal">Caller (members.manage).</param>
        /// <param name="userId">Member, not the caller (use leave).</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">400 for the caller, 403 for an owner removed by a non-owner, 404, 409 LastOwner.</exception>
        public async Task RemoveMemberAsync(AuthenticatedPrincipal principal, string? userId, string? sourceIp, CancellationToken token = default)
        {
            Tenant tenant = await ReadAsync(principal, token).ConfigureAwait(false);
            if (String.Equals(userId, principal.User.Id, StringComparison.Ordinal)) throw InvalidInputException.ForField("userId", "Self", "Use leave to remove yourself.");
            TenantMembership target = await MemberAsync(tenant.Id, userId, token).ConfigureAwait(false);
            if (target.Role == RoleNames.Owner && !principal.Has(Permissions.TenantTransfer)) throw AuthorizationService.Denied(principal, Permissions.TenantTransfer, target.UserId);
            await RequireAnotherOwnerAsync(tenant, target, token).ConfigureAwait(false);
            await EndMembershipAsync(tenant.Id, target.UserId, "removed from the tenant", token).ConfigureAwait(false);
            await _Audit.WriteAsync("member.remove", "success", tenant.Id, principal.User.Id, "user", target.UserId, sourceIp, null, token).ConfigureAwait(false);
        }

        #endregion

        #region Private-Methods

        private static string Name(string? name)
        {
            string trimmed = (name ?? String.Empty).Trim();
            if (trimmed.Length < 1 || trimmed.Length > 100) throw InvalidInputException.ForField("name", "Length", "name must be 1 to 100 characters.");
            return trimmed;
        }

        private async Task<TenantMembership> MemberAsync(string tenantId, string? userId, CancellationToken token)
        {
            TenantMembership? membership = String.IsNullOrWhiteSpace(userId) ? null : await _Db.Memberships.ReadAsync(tenantId, userId, token).ConfigureAwait(false);
            if (membership == null || !membership.Active) throw new ResourceNotFoundException("Member");
            return membership;
        }

        private async Task RequireAnotherOwnerAsync(Tenant tenant, TenantMembership membership, CancellationToken token)
        {
            if (membership.Role != RoleNames.Owner) return;
            if (await _Db.Memberships.CountOwnersAsync(tenant.Id, token).ConfigureAwait(false) <= 1)
            {
                throw new ConflictException(ErrorCodes.LastOwner, tenant.Name + " needs another owner first. Transfer ownership, or delete the tenant.");
            }
        }

        private async Task EndMembershipAsync(string tenantId, string userId, string reason, CancellationToken token)
        {
            DateTime now = DateTime.UtcNow;
            await _Db.Memberships.DeleteAsync(tenantId, userId, token).ConfigureAwait(false);
            await _Db.Sessions.RevokeAllForUserAsync(tenantId, userId, null, reason, now, token).ConfigureAwait(false);
            await _Db.Credentials.RevokeAllForUserAsync(tenantId, userId, now, token).ConfigureAwait(false);
            await _Db.Devices.DeleteForUserAsync(tenantId, userId, token).ConfigureAwait(false);
            _Sessions.Authorization.InvalidateMembership(tenantId, userId);
        }

        #endregion
    }
}
