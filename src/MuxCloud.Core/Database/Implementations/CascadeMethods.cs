namespace MuxCloud.Core.Database.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database.Interfaces;

    /// <summary>
    /// Portable-SQL cascading deletes, each in one transaction.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class CascadeMethods : ICascadeMethods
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
        public CascadeMethods(DatabaseExecutor db)
        {
            ArgumentNullException.ThrowIfNull(db);
            _Db = db;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task DeleteMachineAsync(string tenantId, string machineId, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("tenant_id", tenantId).Add("machine_id", machineId);
            List<SqlStatement> statements = new List<SqlStatement>
            {
                new SqlStatement("DELETE FROM machine_connections WHERE tenant_id = @tenant_id AND machine_id = @machine_id", p),
                new SqlStatement("DELETE FROM machines WHERE tenant_id = @tenant_id AND id = @machine_id", p)
            };
            await _Db.ExecuteTransactionAsync(statements, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task DeleteUserAsync(string tenantId, string userId, string? ownedAccountId, CancellationToken token = default)
        {
            List<SqlStatement> statements = UserStatements(tenantId, userId);
            if (!String.IsNullOrEmpty(ownedAccountId)) statements.AddRange(await AccountStatementsAsync(ownedAccountId, token).ConfigureAwait(false));
            await _Db.ExecuteTransactionAsync(statements, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task DeleteTenantAsync(string tenantId, CancellationToken token = default)
        {
            await _Db.ExecuteTransactionAsync(TenantStatements(tenantId), token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task DeleteAccountAsync(string accountId, CancellationToken token = default)
        {
            List<SqlStatement> statements = await AccountStatementsAsync(accountId, token).ConfigureAwait(false);
            await _Db.ExecuteTransactionAsync(statements, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public async Task<bool> DeletePlanAsync(string planId, CancellationToken token = default)
        {
            SqlParameters p = new SqlParameters().Add("plan_id", planId);
            if (await _Db.ScalarAsync("SELECT COUNT(*) FROM plans WHERE id = @plan_id", p, token).ConfigureAwait(false) == 0) return false;
            long subscriptions = await _Db.ScalarAsync("SELECT COUNT(*) FROM subscriptions WHERE plan_id = @plan_id", p, token).ConfigureAwait(false);
            if (subscriptions > 0) throw new InvalidOperationException("Plan " + planId + " has " + subscriptions + " subscription(s) and cannot be deleted.");
            List<SqlStatement> statements = new List<SqlStatement>
            {
                new SqlStatement("DELETE FROM plan_features WHERE plan_id = @plan_id", p),
                new SqlStatement("DELETE FROM plans WHERE id = @plan_id AND NOT EXISTS (SELECT 1 FROM subscriptions s WHERE s.plan_id = @plan_id)", p, 1)
            };
            await _Db.ExecuteTransactionAsync(statements, token).ConfigureAwait(false);
            return true;
        }

        #endregion

        #region Private-Methods

        private static List<SqlStatement> UserStatements(string tenantId, string userId)
        {
            SqlParameters p = new SqlParameters().Add("tenant_id", tenantId).Add("user_id", userId);
            return new List<SqlStatement>
            {
                new SqlStatement("DELETE FROM machine_connections WHERE tenant_id = @tenant_id AND machine_id IN (SELECT m.id FROM machines m WHERE m.tenant_id = @tenant_id AND m.user_id = @user_id)", p),
                new SqlStatement("DELETE FROM machines WHERE tenant_id = @tenant_id AND user_id = @user_id", p),
                new SqlStatement("DELETE FROM auth_sessions WHERE tenant_id = @tenant_id AND user_id = @user_id", p),
                new SqlStatement("DELETE FROM one_time_tokens WHERE tenant_id = @tenant_id AND user_id = @user_id", p),
                new SqlStatement("DELETE FROM devices WHERE tenant_id = @tenant_id AND user_id = @user_id", p),
                new SqlStatement("DELETE FROM users WHERE tenant_id = @tenant_id AND id = @user_id", p)
            };
        }

        private static List<SqlStatement> TenantStatements(string tenantId)
        {
            SqlParameters p = new SqlParameters().Add("tenant_id", tenantId);
            List<SqlStatement> statements = new List<SqlStatement>();
            foreach (string table in new[] { "machine_connections", "machines", "auth_sessions", "one_time_tokens", "devices", "users", "subscriptions" })
            {
                statements.Add(new SqlStatement("DELETE FROM " + table + " WHERE tenant_id = @tenant_id", p));
            }

            statements.Add(new SqlStatement("DELETE FROM tenants WHERE id = @tenant_id", p));
            return statements;
        }

        private async Task<List<SqlStatement>> AccountStatementsAsync(string accountId, CancellationToken token)
        {
            SqlParameters p = new SqlParameters().Add("account_id", accountId);
            List<string> tenants = await _Db.QueryAsync("SELECT id FROM tenants WHERE account_id = @account_id AND is_protected = @protected", new SqlParameters().Add("account_id", accountId).Add("protected", false), reader => Converters.String(reader, "id"), token).ConfigureAwait(false);
            List<SqlStatement> statements = new List<SqlStatement>();
            foreach (string tenantId in tenants) statements.AddRange(TenantStatements(tenantId));
            statements.Add(new SqlStatement("DELETE FROM users WHERE account_id = @account_id AND tenant_id NOT IN (SELECT t.id FROM tenants t WHERE t.account_id = @account_id AND t.is_protected = @protected)", new SqlParameters().Add("account_id", accountId).Add("protected", true)));
            statements.Add(new SqlStatement("DELETE FROM subscriptions WHERE account_id = @account_id", p));
            statements.Add(new SqlStatement("DELETE FROM entitlement_overrides WHERE account_id = @account_id", p));
            statements.Add(new SqlStatement("DELETE FROM accounts WHERE id = @account_id", p));
            return statements;
        }

        #endregion
    }
}
