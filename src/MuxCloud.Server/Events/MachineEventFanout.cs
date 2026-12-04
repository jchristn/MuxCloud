namespace MuxCloud.Server.Events
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Responses;
    using MuxCloud.Core.Services;
    using MuxCloud.Protocol;
    using MuxCloud.Server.Tunnel;

    /// <summary>
    /// Turns machine, account, and entitlement changes into account events and tunnel closes: machine online, offline,
    /// updated, and removed; machine.status pushes (state and push notifications); disconnecting a disabled or deleted user;
    /// and subscription updates.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class MachineEventFanout
    {
        #region Private-Members

        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate and subscribe to the started server's machine, account, and entitlement events.
        /// </summary>
        /// <param name="server">Server, already started far enough that its services exist.</param>
        /// <exception cref="ArgumentNullException">server is null.</exception>
        /// <exception cref="InvalidOperationException">The server's services do not exist yet.</exception>
        public MachineEventFanout(MuxCloudServer server)
        {
            ArgumentNullException.ThrowIfNull(server);
            _Server = server;
            _Server.Machines.MachineRevoked += OnMachineRevoked;
            _Server.Accounts.UserDisconnected += OnUserDisconnected;
            _Server.Entitlements.Changed += OnEntitlementsChanged;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Publish a machine event with its current state to the event sockets of the machine's tenant. Failures are logged, not thrown.
        /// </summary>
        /// <param name="machineId">Machine.</param>
        /// <param name="type">machine.online, machine.offline, or machine.updated.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task PublishMachineAsync(string machineId, string type, CancellationToken token = default)
        {
            try
            {
                Machine? machine = await _Server.Database.Machines.ReadAsync(machineId, token).ConfigureAwait(false);
                if (machine == null) return;
                _Server.Events.Publish(machine.TenantId, new EventMessage { Type = type, Machine = DtoMapper.ToDto(machine, _Server.Registry.IsOnline(machineId)) });
            }
            catch (Exception e)
            {
                _Server.LogError("event publish failed for " + machineId + ": " + e.Message);
            }
        }

        /// <summary>
        /// Apply a machine.status push: store the state, publish machine.updated, and send push notifications for notifiable
        /// kinds. Failures are logged, not thrown.
        /// </summary>
        /// <param name="machine">Machine.</param>
        /// <param name="status">Status.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">machine or status is null.</exception>
        public async Task HandleMachineStatusAsync(Machine machine, MachineStatusPayload status, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(machine);
            ArgumentNullException.ThrowIfNull(status);
            try
            {
                await _Server.Database.Machines.UpdateStatusAsync(machine.Id, status.ActiveRuns, status.AwaitingApproval, status.RemoteToolApproval, status.MuxVersion, DateTime.UtcNow, token).ConfigureAwait(false);
                await PublishMachineAsync(machine.Id, "machine.updated", token).ConfigureAwait(false);
                if (DeviceService.IsNotifiable(status.Kind))
                {
                    Machine current = await _Server.Database.Machines.ReadAsync(machine.Id, token).ConfigureAwait(false) ?? machine;
                    await _Server.Devices.NotifyAsync(current, status, token).ConfigureAwait(false);
                }
            }
            catch (Exception e)
            {
                _Server.LogError("machine status failed for " + machine.Id + ": " + e.Message);
            }
        }

        #endregion

        #region Private-Methods

        private void OnMachineRevoked(object? sender, MachineRevokedEventArgs e)
        {
            _ = Task.Run(async () =>
            {
                MachineTunnel? tunnel = _Server.Registry.Get(e.MachineId);
                if (tunnel != null) await tunnel.CloseAsync(TunnelCloseCodes.Revoked, e.Deleted ? "machine removed" : "machine revoked").ConfigureAwait(false);
                if (e.Deleted) _Server.Events.Publish(e.TenantId, new EventMessage { Type = "machine.removed", MachineId = e.MachineId });
                else await PublishMachineAsync(e.MachineId, "machine.updated", CancellationToken.None).ConfigureAwait(false);
            });
        }

        private void OnUserDisconnected(object? sender, User user)
        {
            _ = Task.Run(async () =>
            {
                List<MachineTunnel> tunnels = _Server.Registry.ForUser(user.Id);
                foreach (MachineTunnel tunnel in tunnels) await tunnel.CloseAsync(TunnelCloseCodes.Revoked, "account disabled").ConfigureAwait(false);
                await _Server.Events.DisconnectUserAsync(user.Id).ConfigureAwait(false);
            });
        }

        private void OnEntitlementsChanged(object? sender, string accountId)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    List<Subscription> subscriptions = await _Server.Database.Subscriptions.EnumerateForAccountAsync(accountId, CancellationToken.None).ConfigureAwait(false);
                    if (subscriptions.Count == 0) return;
                    EffectiveEntitlements entitlements = await _Server.Entitlements.GetAsync(accountId, CancellationToken.None).ConfigureAwait(false);
                    foreach (string tenantId in subscriptions.Select(s => s.TenantId).Distinct()) _Server.Events.Publish(tenantId, new EventMessage { Type = "subscription.updated", Entitlements = entitlements });
                }
                catch (Exception ex)
                {
                    _Server.LogError("entitlement event failed for " + accountId + ": " + ex.Message);
                }
            });
        }

        #endregion
    }
}
