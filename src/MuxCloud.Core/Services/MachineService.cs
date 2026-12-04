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
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Security;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;
    using MuxCloud.Core.Telemetry;
    using MuxCloud.Protocol;

    /// <summary>
    /// Machine enrollment and lifecycle. Machine secrets are stored AES-256-GCM encrypted with a key derived from the
    /// signing key, plus their last four characters for display.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class MachineService
    {
        #region Public-Members

        /// <summary>
        /// Raised when a machine is revoked or deleted, so its live tunnel can be closed.
        /// </summary>
        public event EventHandler<MachineRevokedEventArgs>? MachineRevoked;

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly MuxCloudSettings _Settings;
        private readonly TokenProtector _Protector;
        private readonly SessionService _Sessions;
        private readonly EntitlementService _Entitlements;
        private readonly IAccountNotifier _Notifier;
        private readonly AuditService _Audit;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="settings">Settings.</param>
        /// <param name="protector">Secret protector.</param>
        /// <param name="sessions">Session service (credential checks).</param>
        /// <param name="entitlements">Entitlement service.</param>
        /// <param name="notifier">Notifier.</param>
        /// <param name="audit">Audit service.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public MachineService(DatabaseDriverBase db, MuxCloudSettings settings, TokenProtector protector, SessionService sessions, EntitlementService entitlements, IAccountNotifier notifier, AuditService audit)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(protector);
            ArgumentNullException.ThrowIfNull(sessions);
            ArgumentNullException.ThrowIfNull(entitlements);
            ArgumentNullException.ThrowIfNull(notifier);
            ArgumentNullException.ThrowIfNull(audit);
            _Db = db;
            _Settings = settings;
            _Protector = protector;
            _Sessions = sessions;
            _Entitlements = entitlements;
            _Notifier = notifier;
            _Audit = audit;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Enroll a machine with the user's credentials. Re-enrolling the same fingerprint keeps the machine and rotates its secret.
        /// </summary>
        /// <param name="request">Enrollment request.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The machine and its new secret.</returns>
        /// <exception cref="MuxCloudException">400, 401, 402 EntitlementExceeded, 403, 429.</exception>
        public Task<EnrollResult> EnrollAsync(EnrollRequest request, string sourceIp, CancellationToken token = default)
        {
            return MuxCloudTelemetry.TraceAsync("machine enroll", () => EnrollCoreAsync(request, sourceIp, token));
        }

        private async Task<EnrollResult> EnrollCoreAsync(EnrollRequest request, string sourceIp, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            string name = Required(request.MachineName, 1, 100, "machineName");
            string fingerprint = Required(request.Fingerprint, 16, 128, "fingerprint");
            string hostname = Optional(request.Hostname, 200, "hostname");
            string os = Optional(request.Os, 200, "os");
            string muxVersion = Optional(request.MuxVersion, 64, "muxVersion");
            User user = await _Sessions.AuthenticateCredentialsAsync(request.Email, request.Password, sourceIp, "machine.enroll", token).ConfigureAwait(false);
            if (user.MfaEnabled && !await _Sessions.Mfa.VerifyAsync(user, request.MfaCode, token).ConfigureAwait(false))
            {
                await _Audit.WriteAsync("machine.enroll", "failure", user.TenantId, user.Id, "user", user.Id, sourceIp, "MFA code missing or wrong", token).ConfigureAwait(false);
                throw new AuthenticationRequiredException(ErrorCodes.MfaRequired, "This account uses MFA. Enter a current authenticator code or a recovery code.");
            }

            EffectivePermissions access = await ResolveEnrollTenantAsync(user, request.TenantId, sourceIp, token).ConfigureAwait(false);
            string tenantId = access.TenantId;
            string secret = TunnelProof.CreateMachineSecret();
            Machine? existing = await _Db.Machines.ReadByFingerprintAsync(tenantId, user.Id, fingerprint, token).ConfigureAwait(false);
            if (existing != null)
            {
                existing.Name = name;
                existing.Hostname = hostname;
                existing.Os = os;
                if (muxVersion.Length > 0) existing.MuxVersion = muxVersion;
                existing.SecretEncrypted = _Protector.EncryptSecret(secret);
                existing.SecretLast4 = TunnelProof.Last4(secret);
                existing.RevokedUtc = null;
                existing.Active = true;
                await _Db.Machines.UpdateAsync(existing, token).ConfigureAwait(false);
                await _Audit.WriteAsync("machine.enroll", "success", tenantId, user.Id, "machine", existing.Id, sourceIp, "re-enrolled; secret rotated", token).ConfigureAwait(false);
                return new EnrollResult { Machine = existing, Secret = secret, Reenrolled = true, TenantName = access.TenantName };
            }

            EffectiveEntitlements entitlements = await _Entitlements.GetAsync(access.TenantAccountId, token).ConfigureAwait(false);
            long? limit = EntitlementService.Limit(entitlements, Constants.FeatureMachinesMax);
            if (limit.HasValue)
            {
                long count = await _Db.Machines.CountActiveAsync(tenantId, null, token).ConfigureAwait(false);
                if (count >= limit.Value) throw new EntitlementExceededException(Constants.FeatureMachinesMax, "Your plan allows " + limit.Value + " machines. Remove one or upgrade to add another.");
            }

            Machine machine = new Machine
            {
                TenantId = tenantId,
                UserId = user.Id,
                EnrolledByUserId = user.Id,
                Name = name,
                Hostname = hostname,
                Os = os,
                Fingerprint = fingerprint,
                MuxVersion = muxVersion,
                SecretEncrypted = _Protector.EncryptSecret(secret),
                SecretLast4 = TunnelProof.Last4(secret)
            };
            await _Db.Machines.CreateAsync(machine, token).ConfigureAwait(false);
            await _Audit.WriteAsync("machine.enroll", "success", tenantId, user.Id, "machine", machine.Id, sourceIp, "new machine " + name, token).ConfigureAwait(false);
            await _Notifier.SendMachineEnrolledAsync(user, machine, sourceIp, _Settings.Server.PublicUrl + "/machines/" + Uri.EscapeDataString(machine.Id), token).ConfigureAwait(false);
            return new EnrollResult { Machine = machine, Secret = secret, Reenrolled = false, TenantName = access.TenantName };
        }

        /// <summary>
        /// Read a machine of the caller's tenant (machines.read is checked by the route).
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="machineId">Machine identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Machine.</returns>
        /// <exception cref="MuxCloudException">404 when the machine is missing or in another tenant.</exception>
        public async Task<Machine> ReadForTenantAsync(AuthenticatedPrincipal principal, string? machineId, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            if (String.IsNullOrWhiteSpace(machineId)) throw new ResourceNotFoundException("Machine");
            Machine? machine = await _Db.Machines.ReadAsync(principal.TenantId, machineId, token).ConfigureAwait(false);
            if (machine == null) throw new ResourceNotFoundException("Machine");
            return machine;
        }

        /// <summary>
        /// Read a machine the caller may manage: machines.manage for any machine of the tenant, machines.manage.own for
        /// the ones they enrolled.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="machineId">Machine identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Machine.</returns>
        /// <exception cref="MuxCloudException">404 when the machine is missing or in another tenant, 403 without the permission.</exception>
        public async Task<Machine> ReadForManageAsync(AuthenticatedPrincipal principal, string? machineId, CancellationToken token = default)
        {
            Machine machine = await ReadForTenantAsync(principal, machineId, token).ConfigureAwait(false);
            if (principal.Has(Permissions.MachinesManage)) return machine;
            if (principal.Has(Permissions.MachinesManageOwn) && machine.EnrolledByUserId == principal.User.Id) return machine;
            throw AuthorizationService.Denied(principal, Permissions.MachinesManage, machine.Id);
        }

        /// <summary>
        /// Read a machine the caller may relay to (see <see cref="CanRelay"/>).
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="machineId">Machine identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Machine.</returns>
        /// <exception cref="MuxCloudException">404 when the machine is missing or in another tenant, 403 without the permission.</exception>
        public async Task<Machine> ReadForRelayAsync(AuthenticatedPrincipal principal, string? machineId, CancellationToken token = default)
        {
            Machine machine = await ReadForTenantAsync(principal, machineId, token).ConfigureAwait(false);
            if (CanRelay(principal, machine)) return machine;
            throw AuthorizationService.Denied(principal, principal.Has(Permissions.MachinesRelayOwn) ? Permissions.MachinesRelayAny : Permissions.MachinesRelayOwn, machine.Id);
        }

        /// <summary>
        /// Whether a caller may relay to a machine: machines.relay.any, or machines.relay.own for one they enrolled.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="machine">Machine.</param>
        /// <returns>True when the machine is in the caller's tenant and the role allows it.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static bool CanRelay(AuthenticatedPrincipal principal, Machine machine)
        {
            ArgumentNullException.ThrowIfNull(principal);
            ArgumentNullException.ThrowIfNull(machine);
            if (machine.TenantId != principal.TenantId) return false;
            if (principal.Has(Permissions.MachinesRelayAny)) return true;
            return principal.Has(Permissions.MachinesRelayOwn) && machine.EnrolledByUserId == principal.User.Id;
        }

        /// <summary>
        /// Rename a machine.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="machineId">Machine identifier.</param>
        /// <param name="name">New name, 1 to 100 characters.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Updated machine.</returns>
        /// <exception cref="MuxCloudException">400, 403, 404.</exception>
        public async Task<Machine> RenameAsync(AuthenticatedPrincipal principal, string? machineId, string? name, CancellationToken token = default)
        {
            Machine machine = await ReadForManageAsync(principal, machineId, token).ConfigureAwait(false);
            machine.Name = Required(name, 1, 100, "name");
            return await _Db.Machines.UpdateAsync(machine, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Revoke a machine: its secret stops working and its tunnel closes with 4403.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="machineId">Machine.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Revoked machine.</returns>
        /// <exception cref="MuxCloudException">403, 404.</exception>
        public async Task<Machine> RevokeAsync(AuthenticatedPrincipal principal, string? machineId, CancellationToken token = default)
        {
            Machine machine = await ReadForManageAsync(principal, machineId, token).ConfigureAwait(false);
            await RevokeInternalAsync(principal.User, machine, true, token).ConfigureAwait(false);
            return machine;
        }

        /// <summary>
        /// A machine signs itself out (its owner ran <c>mux cloud logout</c> or signed out on another mux surface). The
        /// request is authenticated by a sign-out proof over the machine secret rather than by a user session. A valid
        /// request revokes the machine, which also closes its tunnel; the owner gets no email because they asked for it.
        /// </summary>
        /// <param name="request">Signed request.</param>
        /// <param name="sourceIp">Caller address, for the audit log.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The revoked machine.</returns>
        /// <exception cref="MuxCloudException">401 when the machine is unknown, already revoked, or the proof or timestamp is invalid.</exception>
        public async Task<Machine> SignOutAsync(MachineSignOutRequest request, string sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(request);
            AuthenticationRequiredException rejected = new AuthenticationRequiredException("The sign-out request could not be verified.");
            if (String.IsNullOrWhiteSpace(request.MachineId) || request.MachineId.Length > 64) throw rejected;
            Machine? machine = await _Db.Machines.ReadAsync(request.MachineId, token).ConfigureAwait(false);
            if (machine == null || machine.RevokedUtc != null) throw rejected;
            string? secret = GetSecret(machine);
            bool valid = secret != null
                && TunnelProof.IsTimestampFresh(request.TimestampUtc, DateTime.UtcNow)
                && TunnelProof.VerifySignOutProof(secret, machine.Id, request.TimestampUtc, request.Nonce, request.Proof);
            if (!valid)
            {
                await _Audit.WriteAsync("machine.signout", "failure", machine.TenantId, machine.UserId, "machine", machine.Id, sourceIp, "invalid proof", token).ConfigureAwait(false);
                throw rejected;
            }

            User user = await _Db.Users.ReadAsync(machine.UserId, token).ConfigureAwait(false)
                ?? throw rejected;
            await RevokeInternalAsync(user, machine, false, token).ConfigureAwait(false);
            await _Audit.WriteAsync("machine.signout", "success", machine.TenantId, machine.UserId, "machine", machine.Id, sourceIp, "signed out from the machine", token).ConfigureAwait(false);
            return machine;
        }

        /// <summary>
        /// Revoke and delete a machine with its history.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="machineId">Machine.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">403, 404.</exception>
        public async Task DeleteAsync(AuthenticatedPrincipal principal, string? machineId, CancellationToken token = default)
        {
            Machine machine = await ReadForManageAsync(principal, machineId, token).ConfigureAwait(false);
            await DeleteInternalAsync(principal.User, machine, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Revoke every machine a user enrolled, in every tenant, ahead of account deletion, closing their tunnels. The rows are deleted by the
        /// caller's cascade; <see cref="CompleteDeletionAsync"/> then announces each deletion.
        /// </summary>
        /// <param name="user">Owner.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The machines revoked, including ones already revoked.</returns>
        public async Task<List<Machine>> RevokeAllForUserAsync(User user, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            List<Machine> machines = await _Db.Machines.ListForUserAsync(null, user.Id, token).ConfigureAwait(false);
            foreach (Machine machine in machines) await RevokeInternalAsync(user, machine, false, token).ConfigureAwait(false);
            return machines;
        }

        /// <summary>
        /// Revoke every machine of a tenant ahead of the tenant's deletion, closing their tunnels.
        /// </summary>
        /// <param name="tenantId">Tenant.</param>
        /// <param name="actor">Who deletes the tenant.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The machines revoked, including ones already revoked.</returns>
        /// <exception cref="ArgumentNullException">actor is null.</exception>
        public async Task<List<Machine>> RevokeAllForTenantAsync(string tenantId, User actor, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(actor);
            List<Machine> machines = new List<Machine>();
            for (int page = 1; ; page++)
            {
                PagedResult<Machine> batch = await _Db.Machines.EnumerateAsync(new MachineFilter { TenantId = tenantId, IncludeRevoked = true }, new ListQuery { PageNumber = page, PageSize = 1000 }, token).ConfigureAwait(false);
                machines.AddRange(batch.Items);
                if (batch.Items.Count < 1000) break;
            }

            foreach (Machine machine in machines) await RevokeInternalAsync(actor, machine, false, token).ConfigureAwait(false);
            return machines;
        }

        /// <summary>
        /// Audit and announce the deletion of machines whose rows a cascade removed.
        /// </summary>
        /// <param name="user">Owner.</param>
        /// <param name="machines">Machines deleted.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task CompleteDeletionAsync(User user, IReadOnlyList<Machine> machines, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(user);
            ArgumentNullException.ThrowIfNull(machines);
            foreach (Machine machine in machines) await AnnounceDeletedAsync(user, machine, token).ConfigureAwait(false);
        }

        /// <summary>
        /// A page of the machines of the caller's tenant. The filter's tenant is replaced with the caller's.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="filter">Filter, with the live connection set for the online filter and sort.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of machines.</returns>
        /// <exception cref="ArgumentNullException">principal, filter, or query is null.</exception>
        public Task<PagedResult<Machine>> EnumerateForTenantAsync(AuthenticatedPrincipal principal, MachineFilter filter, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            ArgumentNullException.ThrowIfNull(filter);
            filter.TenantId = principal.TenantId;
            return _Db.Machines.EnumerateAsync(filter, query, token);
        }

        /// <summary>
        /// Counts over all of the machines of the caller's tenant.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="onlineIds">Identifiers of the machines with a live tunnel.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Summary.</returns>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        public Task<MachineSummary> SummaryForTenantAsync(AuthenticatedPrincipal principal, IReadOnlyCollection<string> onlineIds, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            return _Db.Machines.SummaryAsync(new MachineFilter { TenantId = principal.TenantId, OnlineIds = onlineIds }, token);
        }

        /// <summary>
        /// Decrypt a machine's secret for handshake verification.
        /// </summary>
        /// <param name="machine">Machine.</param>
        /// <returns>Secret, or null when revoked or undecryptable.</returns>
        public string? GetSecret(Machine machine)
        {
            ArgumentNullException.ThrowIfNull(machine);
            if (machine.RevokedUtc != null) return null;
            return _Protector.DecryptSecret(machine.SecretEncrypted);
        }

        #endregion

        #region Private-Methods

        private async Task<EffectivePermissions> ResolveEnrollTenantAsync(User user, string? requested, string sourceIp, CancellationToken token)
        {
            List<UserTenant> tenants = await _Db.Memberships.ListTenantsAsync(user.Id, token).ConfigureAwait(false);
            UserTenant? chosen = null;
            string wanted = (requested ?? String.Empty).Trim();
            if (wanted.Length > 0)
            {
                chosen = tenants.FirstOrDefault(t => t.Membership.TenantId == wanted);
                if (chosen == null)
                {
                    List<UserTenant> named = tenants.Where(t => String.Equals(t.TenantName, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (named.Count > 1) throw new ConflictException(ErrorCodes.TenantSelectionRequired, "Several of your tenants are named " + wanted + ". Use the tenant id.");
                    chosen = named.FirstOrDefault();
                }

                if (chosen == null) throw InvalidInputException.ForField("tenantId", "NotAMember", "You are not a member of a tenant " + wanted + ".");
            }
            else if (tenants.Count == 1)
            {
                chosen = tenants[0];
            }
            else if (tenants.Count == 0)
            {
                throw new AccessDeniedException(ErrorCodes.AccountDisabled, "This account is disabled.");
            }
            else
            {
                throw new ConflictException(ErrorCodes.TenantSelectionRequired, "You belong to several tenants. Choose one with tenantId: " + String.Join(", ", tenants.Select(t => t.TenantName + " (" + t.Membership.TenantId + ")")) + ".");
            }

            EffectivePermissions? access = await _Sessions.Authorization.GetAsync(chosen.Membership.TenantId, user.Id, token).ConfigureAwait(false);
            if (access == null || !await _Sessions.Status.IsActiveAsync(access.TenantId, access.TenantAccountId, token).ConfigureAwait(false)) throw new AccessDeniedException(ErrorCodes.AccountDisabled, "This account is disabled.");
            if (!access.Has(Permissions.MachinesEnroll))
            {
                await _Audit.WriteAsync("machine.enroll", "denied", access.TenantId, user.Id, "tenant", access.TenantId, sourceIp, "role " + access.Role + " cannot enroll machines", token).ConfigureAwait(false);
                throw new AccessDeniedException("Your role in this tenant does not allow enrolling machines.") { RequiredPermission = Permissions.MachinesEnroll, TenantId = access.TenantId, Reason = "The " + Permissions.MachinesEnroll + " permission is required." };
            }

            return access;
        }

        private async Task RevokeInternalAsync(User user, Machine machine, bool notify, CancellationToken token)
        {
            if (machine.RevokedUtc == null)
            {
                machine.RevokedUtc = DateTime.UtcNow;
                machine.Active = false;
                machine.SecretEncrypted = String.Empty;
                await _Db.Machines.UpdateAsync(machine, token).ConfigureAwait(false);
                await _Audit.WriteAsync("machine.revoke", "success", machine.TenantId, user.Id, "machine", machine.Id, null, null, token).ConfigureAwait(false);
                if (notify) await _Notifier.SendMachineRevokedAsync(user, machine, token).ConfigureAwait(false);
            }

            MachineRevoked?.Invoke(this, new MachineRevokedEventArgs(machine.Id, machine.TenantId, machine.UserId, false));
        }

        private async Task DeleteInternalAsync(User user, Machine machine, CancellationToken token)
        {
            await RevokeInternalAsync(user, machine, false, token).ConfigureAwait(false);
            await _Db.Cascades.DeleteMachineAsync(machine.TenantId, machine.Id, token).ConfigureAwait(false);
            await AnnounceDeletedAsync(user, machine, token).ConfigureAwait(false);
        }

        private async Task AnnounceDeletedAsync(User user, Machine machine, CancellationToken token)
        {
            await _Audit.WriteAsync("machine.delete", "success", machine.TenantId, user.Id, "machine", machine.Id, null, null, token).ConfigureAwait(false);
            MachineRevoked?.Invoke(this, new MachineRevokedEventArgs(machine.Id, machine.TenantId, machine.UserId, true));
        }

        private static string Required(string? value, int min, int max, string field)
        {
            string trimmed = (value ?? String.Empty).Trim();
            if (trimmed.Length < min || trimmed.Length > max) throw InvalidInputException.ForField(field, "Length", field + " must be " + min + " to " + max + " characters.", new Dictionary<string, string> { { "min", min.ToString(System.Globalization.CultureInfo.InvariantCulture) }, { "max", max.ToString(System.Globalization.CultureInfo.InvariantCulture) } });
            return trimmed;
        }

        private static string Optional(string? value, int max, string field)
        {
            string trimmed = (value ?? String.Empty).Trim();
            if (trimmed.Length > max) throw InvalidInputException.ForField(field, "TooLong", field + " must be at most " + max + " characters.", new Dictionary<string, string> { { "max", max.ToString(System.Globalization.CultureInfo.InvariantCulture) } });
            return trimmed;
        }

        #endregion
    }
}
