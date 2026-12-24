namespace MuxCloud.Core.Database.Mysql.Queries
{
    using System.Collections.Generic;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Mysql schema: the migrations table and every versioned migration. Column types are Mysql-specific.
    /// </summary>
    public static class MysqlSchemaQueries
    {
        #region Private-Members

        private static readonly Regex _AddColumn = new Regex(@"^ALTER TABLE (\w+) ADD COLUMN (\w+) ", RegexOptions.CultureInvariant);
        private static readonly Regex _CreateIndex = new Regex(@"^CREATE (?:UNIQUE )?INDEX (\w+) ON (\w+) ", RegexOptions.CultureInvariant);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Statement that creates schema_migrations when missing.
        /// </summary>
        /// <returns>DDL.</returns>
        public static string CreateMigrationsTable()
        {
            return "CREATE TABLE IF NOT EXISTS schema_migrations (\n" +
                "    version INTEGER NOT NULL PRIMARY KEY,\n" +
                "    description VARCHAR(200) NOT NULL,\n" +
                "    applied_utc DATETIME(6) NOT NULL\n" +
                ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin";
        }

        /// <summary>
        /// Every migration, in version order.
        /// </summary>
        /// <returns>Migrations.</returns>
        public static IReadOnlyList<SchemaMigration> Migrations()
        {
            return new List<SchemaMigration>
            {
                new SchemaMigration(1, "Initial schema", Guarded(new List<string>
                {
                    "CREATE TABLE IF NOT EXISTS accounts (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    name VARCHAR(200) NOT NULL,\n" +
                    "    owner_user_id VARCHAR(64) NOT NULL,\n" +
                    "    active TINYINT(1) NOT NULL,\n" +
                    "    is_protected TINYINT(1) NOT NULL,\n" +
                    "    created_utc DATETIME(6) NOT NULL,\n" +
                    "    last_update_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE TABLE IF NOT EXISTS tenants (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    account_id VARCHAR(64) NOT NULL,\n" +
                    "    name VARCHAR(200) NOT NULL,\n" +
                    "    active TINYINT(1) NOT NULL,\n" +
                    "    is_protected TINYINT(1) NOT NULL,\n" +
                    "    created_utc DATETIME(6) NOT NULL,\n" +
                    "    last_update_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE INDEX ix_tenants_account ON tenants (account_id)",
                    "CREATE TABLE IF NOT EXISTS users (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    account_id VARCHAR(64) NOT NULL,\n" +
                    "    email VARCHAR(254) NOT NULL,\n" +
                    "    email_normalized VARCHAR(254) NOT NULL,\n" +
                    "    first_name VARCHAR(100) NOT NULL,\n" +
                    "    last_name VARCHAR(100) NOT NULL,\n" +
                    "    password_hash VARCHAR(200) NOT NULL,\n" +
                    "    password_salt VARCHAR(200) NOT NULL,\n" +
                    "    password_algorithm VARCHAR(50) NOT NULL,\n" +
                    "    password_iterations INT NOT NULL,\n" +
                    "    email_verified_utc DATETIME(6),\n" +
                    "    terms_version VARCHAR(50) NOT NULL,\n" +
                    "    terms_accepted_utc DATETIME(6),\n" +
                    "    is_admin TINYINT(1) NOT NULL,\n" +
                    "    is_tenant_admin TINYINT(1) NOT NULL,\n" +
                    "    active TINYINT(1) NOT NULL,\n" +
                    "    is_protected TINYINT(1) NOT NULL,\n" +
                    "    last_login_utc DATETIME(6),\n" +
                    "    created_utc DATETIME(6) NOT NULL,\n" +
                    "    last_update_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE UNIQUE INDEX ux_users_email ON users (email_normalized)",
                    "CREATE INDEX ix_users_tenant ON users (tenant_id)",
                    "CREATE TABLE IF NOT EXISTS auth_sessions (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    client VARCHAR(20) NOT NULL,\n" +
                    "    device_name VARCHAR(100) NOT NULL,\n" +
                    "    source_ip VARCHAR(64) NOT NULL,\n" +
                    "    user_agent VARCHAR(500) NOT NULL,\n" +
                    "    refresh_token_hash VARCHAR(128) NOT NULL,\n" +
                    "    previous_refresh_token_hash VARCHAR(128) NOT NULL,\n" +
                    "    refresh_expires_utc DATETIME(6) NOT NULL,\n" +
                    "    last_used_utc DATETIME(6) NOT NULL,\n" +
                    "    revoked_utc DATETIME(6),\n" +
                    "    revocation_reason VARCHAR(200) NOT NULL,\n" +
                    "    created_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE INDEX ix_auth_sessions_user ON auth_sessions (tenant_id, user_id)",
                    "CREATE INDEX ix_auth_sessions_refresh ON auth_sessions (refresh_token_hash)",
                    "CREATE INDEX ix_auth_sessions_prev_refresh ON auth_sessions (previous_refresh_token_hash)",
                    "CREATE TABLE IF NOT EXISTS one_time_tokens (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    purpose INT NOT NULL,\n" +
                    "    token_hash VARCHAR(128) NOT NULL,\n" +
                    "    expires_utc DATETIME(6) NOT NULL,\n" +
                    "    used_utc DATETIME(6),\n" +
                    "    created_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE UNIQUE INDEX ux_one_time_tokens_hash ON one_time_tokens (token_hash)",
                    "CREATE INDEX ix_one_time_tokens_user ON one_time_tokens (tenant_id, user_id)",
                    "CREATE TABLE IF NOT EXISTS machines (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    name VARCHAR(100) NOT NULL,\n" +
                    "    hostname VARCHAR(200) NOT NULL,\n" +
                    "    os VARCHAR(200) NOT NULL,\n" +
                    "    fingerprint VARCHAR(128) NOT NULL,\n" +
                    "    mux_version VARCHAR(64) NOT NULL,\n" +
                    "    protocol_version INT NOT NULL,\n" +
                    "    secret_encrypted VARCHAR(512) NOT NULL,\n" +
                    "    secret_last4 VARCHAR(8) NOT NULL,\n" +
                    "    last_seen_utc DATETIME(6),\n" +
                    "    last_connected_utc DATETIME(6),\n" +
                    "    last_disconnected_utc DATETIME(6),\n" +
                    "    active_runs INT NOT NULL,\n" +
                    "    awaiting_approval INT NOT NULL,\n" +
                    "    remote_tool_approval TINYINT(1) NOT NULL,\n" +
                    "    revoked_utc DATETIME(6),\n" +
                    "    created_utc DATETIME(6) NOT NULL,\n" +
                    "    last_update_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE UNIQUE INDEX ux_machines_fingerprint ON machines (tenant_id, user_id, fingerprint)",
                    "CREATE INDEX ix_machines_tenant ON machines (tenant_id, user_id)",
                    "CREATE TABLE IF NOT EXISTS machine_connections (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    machine_id VARCHAR(64) NOT NULL,\n" +
                    "    node_id VARCHAR(100) NOT NULL,\n" +
                    "    remote_ip VARCHAR(64) NOT NULL,\n" +
                    "    protocol_version INT NOT NULL,\n" +
                    "    mux_version VARCHAR(64) NOT NULL,\n" +
                    "    connected_utc DATETIME(6) NOT NULL,\n" +
                    "    disconnected_utc DATETIME(6),\n" +
                    "    close_code INT,\n" +
                    "    close_reason VARCHAR(200) NOT NULL,\n" +
                    "    bytes_in BIGINT NOT NULL,\n" +
                    "    bytes_out BIGINT NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE INDEX ix_machine_connections_machine ON machine_connections (tenant_id, machine_id)",
                    "CREATE TABLE IF NOT EXISTS plans (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    code VARCHAR(64) NOT NULL,\n" +
                    "    name VARCHAR(100) NOT NULL,\n" +
                    "    price_cents BIGINT NOT NULL,\n" +
                    "    currency VARCHAR(8) NOT NULL,\n" +
                    "    billing_interval VARCHAR(16) NOT NULL,\n" +
                    "    active TINYINT(1) NOT NULL,\n" +
                    "    is_public TINYINT(1) NOT NULL,\n" +
                    "    created_utc DATETIME(6) NOT NULL,\n" +
                    "    last_update_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE UNIQUE INDEX ux_plans_code ON plans (code)",
                    "CREATE TABLE IF NOT EXISTS plan_features (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    plan_id VARCHAR(64) NOT NULL,\n" +
                    "    feature_key VARCHAR(100) NOT NULL,\n" +
                    "    limit_value BIGINT\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE UNIQUE INDEX ux_plan_features_key ON plan_features (plan_id, feature_key)",
                    "CREATE TABLE IF NOT EXISTS subscriptions (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    account_id VARCHAR(64) NOT NULL,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    plan_id VARCHAR(64) NOT NULL,\n" +
                    "    status INT NOT NULL,\n" +
                    "    provider VARCHAR(32) NOT NULL,\n" +
                    "    provider_customer_id VARCHAR(200) NOT NULL,\n" +
                    "    provider_subscription_id VARCHAR(200) NOT NULL,\n" +
                    "    current_period_end_utc DATETIME(6),\n" +
                    "    cancel_at_period_end TINYINT(1) NOT NULL,\n" +
                    "    created_utc DATETIME(6) NOT NULL,\n" +
                    "    last_update_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE INDEX ix_subscriptions_account ON subscriptions (account_id)",
                    "CREATE TABLE IF NOT EXISTS entitlement_overrides (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    account_id VARCHAR(64) NOT NULL,\n" +
                    "    feature_key VARCHAR(100) NOT NULL,\n" +
                    "    limit_value BIGINT,\n" +
                    "    reason VARCHAR(500) NOT NULL,\n" +
                    "    expires_utc DATETIME(6),\n" +
                    "    created_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE INDEX ix_entitlement_overrides_account ON entitlement_overrides (account_id)",
                    "CREATE TABLE IF NOT EXISTS audit_records (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    event_type VARCHAR(100) NOT NULL,\n" +
                    "    result VARCHAR(20) NOT NULL,\n" +
                    "    reason VARCHAR(500) NOT NULL,\n" +
                    "    resource_type VARCHAR(50) NOT NULL,\n" +
                    "    resource_id VARCHAR(64) NOT NULL,\n" +
                    "    source_ip VARCHAR(64) NOT NULL,\n" +
                    "    user_agent VARCHAR(500) NOT NULL,\n" +
                    "    request_id VARCHAR(64) NOT NULL,\n" +
                    "    message TEXT NOT NULL,\n" +
                    "    created_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE INDEX ix_audit_records_created ON audit_records (created_utc)",
                    "CREATE INDEX ix_audit_records_tenant ON audit_records (tenant_id, created_utc)",
                    "CREATE TABLE IF NOT EXISTS request_history (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    method VARCHAR(16) NOT NULL,\n" +
                    "    path TEXT NOT NULL,\n" +
                    "    path_template VARCHAR(512) NOT NULL,\n" +
                    "    status_code INT NOT NULL,\n" +
                    "    duration_ms DOUBLE NOT NULL,\n" +
                    "    request_bytes BIGINT NOT NULL,\n" +
                    "    response_bytes BIGINT NOT NULL,\n" +
                    "    source_ip VARCHAR(64) NOT NULL,\n" +
                    "    user_agent VARCHAR(500) NOT NULL,\n" +
                    "    is_relay TINYINT(1) NOT NULL,\n" +
                    "    request_headers MEDIUMTEXT NOT NULL,\n" +
                    "    response_headers MEDIUMTEXT NOT NULL,\n" +
                    "    request_body MEDIUMTEXT NOT NULL,\n" +
                    "    response_body MEDIUMTEXT NOT NULL,\n" +
                    "    request_body_truncated TINYINT(1) NOT NULL,\n" +
                    "    response_body_truncated TINYINT(1) NOT NULL,\n" +
                    "    created_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE INDEX ix_request_history_created ON request_history (created_utc)"
                })),
                new SchemaMigration(2, "Push devices", Guarded(new List<string>
                {
                    "CREATE TABLE IF NOT EXISTS devices (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    expo_push_token VARCHAR(256) NOT NULL,\n" +
                    "    platform VARCHAR(16) NOT NULL,\n" +
                    "    name VARCHAR(100) NOT NULL,\n" +
                    "    created_utc DATETIME(6) NOT NULL,\n" +
                    "    last_update_utc DATETIME(6) NOT NULL\n" +
                    ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                    "CREATE UNIQUE INDEX ux_devices_token ON devices (tenant_id, user_id, expo_push_token)",
                    "CREATE INDEX ix_devices_user ON devices (tenant_id, user_id)",
                    "CREATE INDEX ix_devices_token ON devices (expo_push_token)"
                })),
                new SchemaMigration(3, "Schema hygiene, session and audit columns", Guarded(Migration3())),
                new SchemaMigration(4, "Tenancy, roles, credentials, and MFA", Guarded(MysqlMigration4Queries.Statements())),
                new SchemaMigration(5, "User locale", Guarded(new List<string> { "ALTER TABLE users ADD COLUMN locale VARCHAR(16) NOT NULL DEFAULT 'en'" })),
                new SchemaMigration(6, "Index invitations by sender", Guarded(new List<string> { "CREATE INDEX ix_invitations_sender ON invitations (invited_by_user_id, created_utc)" })),
                // Existing users get the address their signup was audited with.
                new SchemaMigration(7, "User signup address", Guarded(new List<string> { "ALTER TABLE users ADD COLUMN signup_ip VARCHAR(64) NOT NULL DEFAULT ''", "UPDATE users SET signup_ip = COALESCE((SELECT MAX(a.source_ip) FROM audit_records a WHERE a.event_type = 'auth.signup' AND a.resource_id = users.id), '') WHERE signup_ip = ''" }))
            };
        }

        #endregion

        #region Private-Methods

        // Migration 3, schema hygiene: created, last-update, active, and protected columns where they were missing (except on
        // the append-only logs, decision D14), backfilled from existing data; session and audit columns; and a tenant index on
        // request history.
        private static List<string> Migration3()
        {
            return new List<string>
            {
                "ALTER TABLE auth_sessions ADD COLUMN account_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE auth_sessions ADD COLUMN principal_type VARCHAR(32) NOT NULL DEFAULT 'User'",
                "ALTER TABLE auth_sessions ADD COLUMN auth_scheme VARCHAR(32) NOT NULL DEFAULT 'Cookie'",
                "ALTER TABLE auth_sessions ADD COLUMN access_expires_utc DATETIME(6) NULL",
                "ALTER TABLE auth_sessions ADD COLUMN active TINYINT(1) NOT NULL DEFAULT TRUE",
                "ALTER TABLE auth_sessions ADD COLUMN is_protected TINYINT(1) NOT NULL DEFAULT FALSE",
                "ALTER TABLE auth_sessions ADD COLUMN last_update_utc DATETIME(6) NULL",
                "ALTER TABLE one_time_tokens ADD COLUMN active TINYINT(1) NOT NULL DEFAULT TRUE",
                "ALTER TABLE one_time_tokens ADD COLUMN last_update_utc DATETIME(6) NULL",
                "ALTER TABLE machines ADD COLUMN active TINYINT(1) NOT NULL DEFAULT TRUE",
                "ALTER TABLE machines ADD COLUMN is_protected TINYINT(1) NOT NULL DEFAULT FALSE",
                "ALTER TABLE plan_features ADD COLUMN active TINYINT(1) NOT NULL DEFAULT TRUE",
                "ALTER TABLE plan_features ADD COLUMN created_utc DATETIME(6) NULL",
                "ALTER TABLE plan_features ADD COLUMN last_update_utc DATETIME(6) NULL",
                "ALTER TABLE subscriptions ADD COLUMN active TINYINT(1) NOT NULL DEFAULT TRUE",
                "ALTER TABLE entitlement_overrides ADD COLUMN active TINYINT(1) NOT NULL DEFAULT TRUE",
                "ALTER TABLE entitlement_overrides ADD COLUMN last_update_utc DATETIME(6) NULL",
                "ALTER TABLE devices ADD COLUMN active TINYINT(1) NOT NULL DEFAULT TRUE",
                "ALTER TABLE audit_records ADD COLUMN correlation_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN trace_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN auth_scheme VARCHAR(32) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN principal_type VARCHAR(32) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN session_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN method VARCHAR(16) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN path VARCHAR(512) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN request_type VARCHAR(200) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN authn_result VARCHAR(32) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN authz_result VARCHAR(32) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN required_permission VARCHAR(100) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN status_code INTEGER NOT NULL DEFAULT 0",
                "UPDATE auth_sessions SET account_id = COALESCE((SELECT u.account_id FROM users u WHERE u.id = auth_sessions.user_id), '') WHERE account_id = ''",
                "UPDATE auth_sessions SET principal_type = 'Administrator' WHERE user_id IN (SELECT u.id FROM users u WHERE u.is_admin = TRUE)",
                "UPDATE auth_sessions SET auth_scheme = 'Bearer' WHERE client = 'mobile'",
                "UPDATE auth_sessions SET access_expires_utc = last_used_utc WHERE access_expires_utc IS NULL",
                "UPDATE auth_sessions SET active = FALSE WHERE revoked_utc IS NOT NULL",
                "UPDATE auth_sessions SET last_update_utc = COALESCE(revoked_utc, last_used_utc) WHERE last_update_utc IS NULL",
                "UPDATE one_time_tokens SET active = FALSE WHERE used_utc IS NOT NULL",
                "UPDATE one_time_tokens SET last_update_utc = COALESCE(used_utc, created_utc) WHERE last_update_utc IS NULL",
                "UPDATE machines SET active = FALSE WHERE revoked_utc IS NOT NULL",
                "UPDATE plan_features SET created_utc = COALESCE((SELECT p.created_utc FROM plans p WHERE p.id = plan_features.plan_id), UTC_TIMESTAMP(6)) WHERE created_utc IS NULL",
                "UPDATE plan_features SET last_update_utc = created_utc WHERE last_update_utc IS NULL",
                "UPDATE entitlement_overrides SET last_update_utc = created_utc WHERE last_update_utc IS NULL",
                "ALTER TABLE auth_sessions MODIFY COLUMN access_expires_utc DATETIME(6) NOT NULL",
                "ALTER TABLE auth_sessions MODIFY COLUMN last_update_utc DATETIME(6) NOT NULL",
                "ALTER TABLE one_time_tokens MODIFY COLUMN last_update_utc DATETIME(6) NOT NULL",
                "ALTER TABLE plan_features MODIFY COLUMN created_utc DATETIME(6) NOT NULL",
                "ALTER TABLE plan_features MODIFY COLUMN last_update_utc DATETIME(6) NOT NULL",
                "ALTER TABLE entitlement_overrides MODIFY COLUMN last_update_utc DATETIME(6) NOT NULL",
                "CREATE INDEX ix_request_history_tenant ON request_history (tenant_id, created_utc)"
            };
        }

        // Guard every ALTER TABLE ... ADD COLUMN and CREATE INDEX so a migration that stopped half way (Mysql DDL is not
        // transactional) reruns cleanly: what the interrupted run created is detected in information_schema and skipped.
        private static List<MigrationStep> Guarded(List<string> statements)
        {
            List<MigrationStep> steps = new List<MigrationStep>();
            foreach (string sql in statements)
            {
                Match column = _AddColumn.Match(sql);
                Match index = _CreateIndex.Match(sql);
                if (column.Success)
                {
                    steps.Add(new MigrationStep(sql, "SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = '" + column.Groups[1].Value + "' AND column_name = '" + column.Groups[2].Value + "'"));
                }
                else if (index.Success)
                {
                    steps.Add(new MigrationStep(sql, "SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema = DATABASE() AND table_name = '" + index.Groups[2].Value + "' AND index_name = '" + index.Groups[1].Value + "'"));
                }
                else
                {
                    steps.Add(new MigrationStep(sql));
                }
            }

            return steps;
        }

        #endregion
    }
}
