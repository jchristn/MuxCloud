namespace MuxCloud.Core.Database.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database.Implementations.Rows;
    using MuxCloud.Core.Database.Interfaces;
    using MuxCloud.Core.Models;

    /// <summary>
    /// MFA factor and recovery code data access. Portable SQL; engine differences live in the dialect.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class MfaMethods : IMfaMethods
    {
        #region Private-Members

        private readonly DatabaseExecutor _Db;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Executor.</param>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public MfaMethods(DatabaseExecutor db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public Task<MfaFactor?> ReadFactorAsync(string userId, CancellationToken token = default)
        {
            return _Db.QueryFirstAsync("SELECT " + MfaFactorRow.Columns + " FROM mfa_factors WHERE user_id = @user_id AND active = @active ORDER BY created_utc DESC, id DESC", new SqlParameters().Add("user_id", userId).Add("active", true), MfaFactorRow.Map, token);
        }

        /// <inheritdoc />
        public async Task<MfaFactor> ReplaceFactorAsync(MfaFactor factor, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(factor);
            List<SqlStatement> statements = new List<SqlStatement>
            {
                new SqlStatement("DELETE FROM mfa_factors WHERE user_id = @user_id", new SqlParameters().Add("user_id", factor.UserId)),
                new SqlStatement(MfaFactorRow.Insert, MfaFactorRow.Parameters(factor))
            };
            await _Db.ExecuteTransactionAsync(statements, token).ConfigureAwait(false);
            return factor;
        }

        /// <inheritdoc />
        public async Task<MfaFactor> UpdateFactorAsync(MfaFactor factor, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(factor);
            factor.LastUpdateUtc = DateTime.UtcNow;
            await _Db.ExecuteAsync(MfaFactorRow.Update, MfaFactorRow.Parameters(factor), token).ConfigureAwait(false);
            return factor;
        }

        /// <inheritdoc />
        public async Task<bool> AdvanceStepAsync(string factorId, long step, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("id", factorId).Add("step", step).Add("t", DateTime.UtcNow);
            return await _Db.ExecuteAsync("UPDATE mfa_factors SET last_used_step = @step, last_update_utc = @t WHERE id = @id AND last_used_step < @step", p, token).ConfigureAwait(false) > 0;
        }

        /// <inheritdoc />
        public async Task ReplaceRecoveryCodesAsync(string userId, IReadOnlyList<MfaRecoveryCode> codes, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(codes);
            List<SqlStatement> statements = new List<SqlStatement> { new SqlStatement("DELETE FROM mfa_recovery_codes WHERE user_id = @user_id", new SqlParameters().Add("user_id", userId)) };
            foreach (MfaRecoveryCode code in codes) statements.Add(new SqlStatement(MfaRecoveryCodeRow.Insert, MfaRecoveryCodeRow.Parameters(code)));
            await _Db.ExecuteTransactionAsync(statements, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public Task<long> CountUnusedRecoveryCodesAsync(string userId, CancellationToken token = default)
        {
            return _Db.ScalarAsync("SELECT COUNT(*) FROM mfa_recovery_codes WHERE user_id = @user_id AND used_utc IS NULL", new SqlParameters().Add("user_id", userId), token);
        }

        /// <inheritdoc />
        public async Task<bool> UseRecoveryCodeAsync(string userId, string codeHash, DateTime usedUtc, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("user_id", userId).Add("h", codeHash).Add("t", usedUtc).Add("inactive", false);
            return await _Db.ExecuteAsync("UPDATE mfa_recovery_codes SET used_utc = @t, active = @inactive, last_update_utc = @t WHERE user_id = @user_id AND code_hash = @h AND used_utc IS NULL", p, token).ConfigureAwait(false) == 1;
        }

        /// <inheritdoc />
        public async Task DeleteForUserAsync(string userId, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("user_id", userId);
            List<SqlStatement> statements = new List<SqlStatement>
            {
                new SqlStatement("DELETE FROM mfa_recovery_codes WHERE user_id = @user_id", p),
                new SqlStatement("DELETE FROM mfa_factors WHERE user_id = @user_id", p)
            };
            await _Db.ExecuteTransactionAsync(statements, token).ConfigureAwait(false);
        }

        #endregion
    }
}
