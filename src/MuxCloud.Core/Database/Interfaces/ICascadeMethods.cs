namespace MuxCloud.Core.Database.Interfaces
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Cascading deletes. Each method removes a parent and every row that belongs to it in one transaction, so a failure
    /// leaves nothing half deleted and the call can simply be repeated. The append-only logs (audit records and request
    /// history) are kept; retention prunes them. Callers enforce protection flags and raise events.
    /// </summary>
    public interface ICascadeMethods
    {
        /// <summary>
        /// Delete a machine and its connection history.
        /// </summary>
        /// <param name="tenantId">Tenant identifier.</param>
        /// <param name="machineId">Machine identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task DeleteMachineAsync(string tenantId, string machineId, CancellationToken token = default);

        /// <summary>
        /// Delete a user, in every tenant, with the machines they enrolled (and connection history), sessions, one-time
        /// tokens, push devices, memberships, API key credentials, and MFA factors and recovery codes. When
        /// <paramref name="ownedAccountId"/> is set, the account is deleted in the same transaction (see
        /// <see cref="DeleteAccountAsync"/>).
        /// </summary>
        /// <param name="tenantId">The user's personal tenant. Required; rows go in every tenant.</param>
        /// <param name="userId">User identifier.</param>
        /// <param name="ownedAccountId">Account the user owns and that goes with them, or null to keep the account.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task DeleteUserAsync(string tenantId, string userId, string? ownedAccountId, CancellationToken token = default);

        /// <summary>
        /// Delete a tenant with its machines (and connection history), sessions, one-time tokens, push devices,
        /// subscriptions, memberships, and credentials. Users whose personal tenant it is go too, with their
        /// rows in every tenant. Invitations lose the invited address and are revoked, but who sent them and when is kept.
        /// </summary>
        /// <param name="tenantId">Tenant identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task DeleteTenantAsync(string tenantId, CancellationToken token = default);

        /// <summary>
        /// Delete an account with every tenant of it that is not protected (each as in <see cref="DeleteTenantAsync"/>), its
        /// remaining users, subscriptions, and entitlement overrides.
        /// </summary>
        /// <param name="accountId">Account identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task DeleteAccountAsync(string accountId, CancellationToken token = default);

        /// <summary>
        /// Delete a plan and its features. A plan that any subscription references is kept.
        /// </summary>
        /// <param name="planId">Plan identifier.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when deleted; false when the plan does not exist.</returns>
        /// <exception cref="InvalidOperationException">A subscription references the plan.</exception>
        /// <exception cref="MuxCloud.Core.Exceptions.ConcurrencyConflictException">A subscription to the plan was created while it was being deleted; nothing was deleted.</exception>
        Task<bool> DeletePlanAsync(string planId, CancellationToken token = default);
    }
}
