namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;
    using MuxCloud.Core.Telemetry;
    using MuxCloud.Protocol;

    /// <summary>
    /// Push device registration and notification dispatch. Notifications carry the machine name, a generic phrase, and
    /// deep-link identifiers, never conversation content. They are sent only for approval_requested and run_completed,
    /// only when Push.Enabled is true, and only to accounts with the mobile.access entitlement. Devices Expo reports as
    /// DeviceNotRegistered are removed.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class DeviceService
    {
        #region Public-Members

        /// <summary>
        /// Push sender in use. Replace it in tests.
        /// </summary>
        public IPushSender Sender
        {
            get { return _Sender; }
            set { _Sender = value ?? throw new ArgumentNullException(nameof(Sender)); }
        }

        /// <summary>
        /// Called with a log line for each dispatch problem, or null.
        /// </summary>
        public Action<string>? Log { get; set; } = null;

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly AuthorizationService _Authorization;
        private readonly PushSettings _Settings;
        private readonly EntitlementService _Entitlements;
        private IPushSender _Sender;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="settings">Push settings.</param>
        /// <param name="entitlements">Entitlement service.</param>
        /// <param name="sender">Push sender.</param>
        /// <param name="authorization">Authorization, to find the members who can use a machine.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public DeviceService(DatabaseDriverBase db, PushSettings settings, EntitlementService entitlements, IPushSender sender, AuthorizationService authorization)
        {
            ArgumentNullException.ThrowIfNull(authorization);
            _Authorization = authorization;
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(entitlements);
            ArgumentNullException.ThrowIfNull(sender);
            _Db = db;
            _Settings = settings;
            _Entitlements = entitlements;
            _Sender = sender;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Register a device for push. Registering a token the user already registered returns that device.
        /// </summary>
        /// <param name="principal">Caller; the device belongs to them in their session's tenant.</param>
        /// <param name="request">Registration.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The device and whether it was created.</returns>
        /// <exception cref="MuxCloudException">400 for invalid input, 409 when the user has too many devices.</exception>
        public async Task<DeviceRegistration> RegisterAsync(AuthenticatedPrincipal principal, DeviceRegisterRequest request, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            ArgumentNullException.ThrowIfNull(request);
            User user = principal.User;
            string tenantId = principal.TenantId;
            string pushToken = (request.ExpoPushToken ?? String.Empty).Trim();
            if (!IsExpoToken(pushToken)) throw InvalidInputException.ForField("expoPushToken", "Invalid", "expoPushToken must be an Expo push token such as ExponentPushToken[xxxx].");
            string platform = (request.Platform ?? String.Empty).Trim().ToLowerInvariant();
            if (platform != "ios" && platform != "android") throw InvalidInputException.ForField("platform", "Invalid", "platform must be ios or android.");
            string name = (request.Name ?? String.Empty).Trim();
            if (name.Length > 100) throw InvalidInputException.ForField("name", "TooLong", "name must be at most 100 characters.", new Dictionary<string, string> { { "max", "100" } });
            Device? existing = await _Db.Devices.ReadByTokenAsync(tenantId, user.Id, pushToken, token).ConfigureAwait(false);
            if (existing != null)
            {
                if (existing.Platform != platform || (name.Length > 0 && existing.Name != name))
                {
                    existing.Platform = platform;
                    if (name.Length > 0) existing.Name = name;
                    await _Db.Devices.UpdateAsync(existing, token).ConfigureAwait(false);
                }

                return new DeviceRegistration { Device = existing, Created = false };
            }

            List<Device> current = await _Db.Devices.ListForUserAsync(tenantId, user.Id, token).ConfigureAwait(false);
            if (current.Count >= _Settings.MaxDevicesPerUser) throw new ConflictException("You have registered the maximum of " + _Settings.MaxDevicesPerUser + " devices. Remove one first.");
            Device device = new Device { TenantId = tenantId, UserId = user.Id, ExpoPushToken = pushToken, Platform = platform, Name = name };
            await _Db.Devices.CreateAsync(device, token).ConfigureAwait(false);
            return new DeviceRegistration { Device = device, Created = true };
        }

        /// <summary>
        /// A page of a user's devices.
        /// </summary>
        /// <param name="principal">Caller; the device belongs to them in their session's tenant.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page of devices.</returns>
        /// <exception cref="ArgumentNullException">user is null.</exception>
        public Task<PagedResult<Device>> ListAsync(AuthenticatedPrincipal principal, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            return _Db.Devices.EnumerateAsync(principal.TenantId, principal.User.Id, query, token);
        }

        /// <summary>
        /// Remove one of a user's devices.
        /// </summary>
        /// <param name="principal">Caller; the device belongs to them in their session's tenant.</param>
        /// <param name="deviceId">Device.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">404 when the device is missing or belongs to someone else.</exception>
        public async Task DeleteAsync(AuthenticatedPrincipal principal, string? deviceId, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            Device? device = String.IsNullOrWhiteSpace(deviceId) ? null : await _Db.Devices.ReadAsync(principal.TenantId, deviceId, token).ConfigureAwait(false);
            if (device == null || device.UserId != principal.User.Id) throw new ResourceNotFoundException("Device");
            await _Db.Devices.DeleteAsync(principal.TenantId, device.Id, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Whether a status kind produces a push notification.
        /// </summary>
        /// <param name="kind">Status kind.</param>
        /// <returns>True for approval_requested and run_completed.</returns>
        public static bool IsNotifiable(string? kind)
        {
            return kind == MachineStatusKinds.ApprovalRequested || kind == MachineStatusKinds.RunCompleted;
        }

        /// <summary>
        /// Send a push notification to the devices, in the machine's tenant, of every member who can use the machine (machines.relay.any, or machines.relay.own for the member who enrolled it).
        /// </summary>
        /// <param name="machine">Machine.</param>
        /// <param name="status">Status push.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Messages sent (0 when skipped).</returns>
        public async Task<int> NotifyAsync(Machine machine, MachineStatusPayload status, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(machine);
            ArgumentNullException.ThrowIfNull(status);
            if (!_Settings.Enabled || !IsNotifiable(status.Kind)) return 0;
            Tenant? tenant = await _Db.Tenants.ReadAsync(machine.TenantId, token).ConfigureAwait(false);
            if (tenant == null || !tenant.Active) return 0;
            EffectiveEntitlements entitlements = await _Entitlements.GetAsync(tenant.AccountId, token).ConfigureAwait(false);
            if (!EntitlementService.IsEnabled(entitlements, Constants.FeatureMobileAccess)) return 0;
            List<Device> devices = new List<Device>();
            foreach (TenantMembership membership in await _Db.Memberships.ListForTenantAsync(machine.TenantId, token).ConfigureAwait(false))
            {
                if (!membership.Active || !await CanRelayAsync(machine, membership.UserId, token).ConfigureAwait(false)) continue;
                devices.AddRange((await _Db.Devices.ListForUserAsync(machine.TenantId, membership.UserId, token).ConfigureAwait(false)).Where(d => d.Active));
            }

            if (devices.Count == 0) return 0;
            string title = String.IsNullOrWhiteSpace(machine.Name) ? "Mux" : machine.Name;
            string body = status.Kind == MachineStatusKinds.ApprovalRequested ? "A tool is waiting for your approval." : "A run finished.";
            List<PushMessage> messages = devices.Select(d => new PushMessage
            {
                To = d.ExpoPushToken,
                Title = title,
                Body = body,
                Data = new Dictionary<string, string>
                {
                    { "machineId", machine.Id },
                    { "sessionId", status.SessionId },
                    { "runId", status.RunId },
                    { "kind", status.Kind }
                }
            }).ToList();
            List<PushResult> results;
            long started = Stopwatch.GetTimestamp();
            using (Activity? span = MuxCloudTelemetry.StartSpan("push send", ActivityKind.Client))
            {
                try
                {
                    results = await _Sender.SendAsync(messages, token).ConfigureAwait(false);
                }
                catch (Exception e) when (!(e is OperationCanceledException))
                {
                    IntegrationMetrics.Push("error", 0, messages.Count, Stopwatch.GetElapsedTime(started).TotalSeconds);
                    MuxCloudTelemetry.Fail(span, e.GetType().Name);
                    Log?.Invoke("push dispatch failed for " + machine.Id + ": " + e.Message);
                    return 0;
                }

                int accepted = results.Count(r => r.Ok);
                string result = accepted == results.Count ? "success" : (accepted == 0 ? "failed" : "partial");
                IntegrationMetrics.Push(result, accepted, results.Count - accepted, Stopwatch.GetElapsedTime(started).TotalSeconds);
                span?.SetTag("muxcloud.push.result", result);
                if (accepted < results.Count) MuxCloudTelemetry.Fail(span, result);
            }

            foreach (PushResult result in results.Where(r => !r.Ok))
            {
                if (String.Equals(result.ErrorCode, "DeviceNotRegistered", StringComparison.Ordinal))
                {
                    await _Db.Devices.DeleteByTokenAsync(result.To, token).ConfigureAwait(false);
                    Log?.Invoke("removed an unregistered push device for " + machine.UserId);
                }
                else
                {
                    Log?.Invoke("push to a device of " + machine.UserId + " failed: " + result.ErrorCode);
                }
            }

            return results.Count(r => r.Ok);
        }

        #endregion

        #region Private-Methods

        private async Task<bool> CanRelayAsync(Machine machine, string userId, CancellationToken token)
        {
            User? user = await _Db.Users.ReadAsync(userId, token).ConfigureAwait(false);
            if (user == null || !user.Active) return false;
            EffectivePermissions? access = await _Authorization.GetAsync(machine.TenantId, userId, token).ConfigureAwait(false);
            if (access == null) return false;
            return access.Has(Permissions.MachinesRelayAny) || (access.Has(Permissions.MachinesRelayOwn) && machine.EnrolledByUserId == userId);
        }

        private static bool IsExpoToken(string value)
        {
            if (value.Length < 20 || value.Length > 256 || !value.EndsWith("]", StringComparison.Ordinal)) return false;
            return value.StartsWith("ExponentPushToken[", StringComparison.Ordinal) || value.StartsWith("ExpoPushToken[", StringComparison.Ordinal);
        }

        #endregion
    }
}
