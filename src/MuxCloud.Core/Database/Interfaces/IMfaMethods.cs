namespace MuxCloud.Core.Database.Interfaces
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;

    /// <summary>
    /// MFA factor and recovery code data access.
    /// </summary>
    public interface IMfaMethods
    {
        /// <summary>
        /// A user's newest active factor, confirmed or pending.
        /// </summary>
        /// <param name="userId">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Factor, or null.</returns>
        Task<MfaFactor?> ReadFactorAsync(string userId, CancellationToken token = default);

        /// <summary>
        /// Replace a user's factors with one new (pending) factor.
        /// </summary>
        /// <param name="factor">Factor.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Created factor.</returns>
        Task<MfaFactor> ReplaceFactorAsync(MfaFactor factor, CancellationToken token = default);

        /// <summary>
        /// Update a factor.
        /// </summary>
        /// <param name="factor">Factor with changes.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Updated factor.</returns>
        Task<MfaFactor> UpdateFactorAsync(MfaFactor factor, CancellationToken token = default);

        /// <summary>
        /// Advance a factor's last used time step, only when the step is newer than the stored one, so one code cannot be
        /// used twice even by concurrent requests.
        /// </summary>
        /// <param name="factorId">Factor.</param>
        /// <param name="step">Accepted time step.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when the step was newer and was stored.</returns>
        Task<bool> AdvanceStepAsync(string factorId, long step, CancellationToken token = default);

        /// <summary>
        /// Replace a user's recovery codes, in one transaction.
        /// </summary>
        /// <param name="userId">User.</param>
        /// <param name="codes">New codes, hashed.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task ReplaceRecoveryCodesAsync(string userId, IReadOnlyList<MfaRecoveryCode> codes, CancellationToken token = default);

        /// <summary>
        /// Count a user's unused recovery codes.
        /// </summary>
        /// <param name="userId">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Count.</returns>
        Task<long> CountUnusedRecoveryCodesAsync(string userId, CancellationToken token = default);

        /// <summary>
        /// Use a recovery code once.
        /// </summary>
        /// <param name="userId">User.</param>
        /// <param name="codeHash">SHA-256 hex of the normalized code.</param>
        /// <param name="usedUtc">Time of use.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when an unused code matched and is now used.</returns>
        Task<bool> UseRecoveryCodeAsync(string userId, string codeHash, DateTime usedUtc, CancellationToken token = default);

        /// <summary>
        /// Delete a user's factors and recovery codes, in one transaction.
        /// </summary>
        /// <param name="userId">User.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        Task DeleteForUserAsync(string userId, CancellationToken token = default);
    }
}
