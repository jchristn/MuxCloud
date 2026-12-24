namespace MuxCloud.Core.Database.Postgresql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Postgresql schema: the migrations table and every versioned migration. Column types are Postgresql-specific.
    /// </summary>
    public static class PostgresqlSchemaQueries
    {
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
                "    applied_utc TIMESTAMPTZ NOT NULL\n" +
                ")";
        }

        /// <summary>
        /// Every migration, in version order.
        /// </summary>
        /// <returns>Migrations.</returns>
        public static IReadOnlyList<SchemaMigration> Migrations()
        {
            return new List<SchemaMigration>
            {
                new SchemaMigration(1, "Initial schema", new List<string>
                {
                    "CREATE TABLE IF NOT EXISTS accounts (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    name VARCHAR(200) NOT NULL,\n" +
                    "    owner_user_id VARCHAR(64) NOT NULL,\n" +
                    "    active BOOLEAN NOT NULL,\n" +
                    "    is_protected BOOLEAN NOT NULL,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE TABLE IF NOT EXISTS tenants (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    account_id VARCHAR(64) NOT NULL,\n" +
                    "    name VARCHAR(200) NOT NULL,\n" +
                    "    active BOOLEAN NOT NULL,\n" +
                    "    is_protected BOOLEAN NOT NULL,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE INDEX IF NOT EXISTS ix_tenants_account ON tenants (account_id)",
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
                    "    password_iterations INTEGER NOT NULL,\n" +
                    "    email_verified_utc TIMESTAMPTZ,\n" +
                    "    terms_version VARCHAR(50) NOT NULL,\n" +
                    "    terms_accepted_utc TIMESTAMPTZ,\n" +
                    "    is_admin BOOLEAN NOT NULL,\n" +
                    "    is_tenant_admin BOOLEAN NOT NULL,\n" +
                    "    active BOOLEAN NOT NULL,\n" +
                    "    is_protected BOOLEAN NOT NULL,\n" +
                    "    last_login_utc TIMESTAMPTZ,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE UNIQUE INDEX IF NOT EXISTS ux_users_email ON users (email_normalized)",
                    "CREATE INDEX IF NOT EXISTS ix_users_tenant ON users (tenant_id)",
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
                    "    refresh_expires_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    last_used_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    revoked_utc TIMESTAMPTZ,\n" +
                    "    revocation_reason VARCHAR(200) NOT NULL,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE INDEX IF NOT EXISTS ix_auth_sessions_user ON auth_sessions (tenant_id, user_id)",
                    "CREATE INDEX IF NOT EXISTS ix_auth_sessions_refresh ON auth_sessions (refresh_token_hash)",
                    "CREATE INDEX IF NOT EXISTS ix_auth_sessions_prev_refresh ON auth_sessions (previous_refresh_token_hash)",
                    "CREATE TABLE IF NOT EXISTS one_time_tokens (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    purpose INTEGER NOT NULL,\n" +
                    "    token_hash VARCHAR(128) NOT NULL,\n" +
                    "    expires_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    used_utc TIMESTAMPTZ,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE UNIQUE INDEX IF NOT EXISTS ux_one_time_tokens_hash ON one_time_tokens (token_hash)",
                    "CREATE INDEX IF NOT EXISTS ix_one_time_tokens_user ON one_time_tokens (tenant_id, user_id)",
                    "CREATE TABLE IF NOT EXISTS machines (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    name VARCHAR(100) NOT NULL,\n" +
                    "    hostname VARCHAR(200) NOT NULL,\n" +
                    "    os VARCHAR(200) NOT NULL,\n" +
                    "    fingerprint VARCHAR(128) NOT NULL,\n" +
                    "    mux_version VARCHAR(64) NOT NULL,\n" +
                    "    protocol_version INTEGER NOT NULL,\n" +
                    "    secret_encrypted VARCHAR(512) NOT NULL,\n" +
                    "    secret_last4 VARCHAR(8) NOT NULL,\n" +
                    "    last_seen_utc TIMESTAMPTZ,\n" +
                    "    last_connected_utc TIMESTAMPTZ,\n" +
                    "    last_disconnected_utc TIMESTAMPTZ,\n" +
                    "    active_runs INTEGER NOT NULL,\n" +
                    "    awaiting_approval INTEGER NOT NULL,\n" +
                    "    remote_tool_approval BOOLEAN NOT NULL,\n" +
                    "    revoked_utc TIMESTAMPTZ,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE UNIQUE INDEX IF NOT EXISTS ux_machines_fingerprint ON machines (tenant_id, user_id, fingerprint)",
                    "CREATE INDEX IF NOT EXISTS ix_machines_tenant ON machines (tenant_id, user_id)",
                    "CREATE TABLE IF NOT EXISTS machine_connections (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    machine_id VARCHAR(64) NOT NULL,\n" +
                    "    node_id VARCHAR(100) NOT NULL,\n" +
                    "    remote_ip VARCHAR(64) NOT NULL,\n" +
                    "    protocol_version INTEGER NOT NULL,\n" +
                    "    mux_version VARCHAR(64) NOT NULL,\n" +
                    "    connected_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    disconnected_utc TIMESTAMPTZ,\n" +
                    "    close_code INTEGER,\n" +
                    "    close_reason VARCHAR(200) NOT NULL,\n" +
                    "    bytes_in BIGINT NOT NULL,\n" +
                    "    bytes_out BIGINT NOT NULL\n" +
                    ")",
                    "CREATE INDEX IF NOT EXISTS ix_machine_connections_machine ON machine_connections (tenant_id, machine_id)",
                    "CREATE TABLE IF NOT EXISTS plans (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    code VARCHAR(64) NOT NULL,\n" +
                    "    name VARCHAR(100) NOT NULL,\n" +
                    "    price_cents BIGINT NOT NULL,\n" +
                    "    currency VARCHAR(8) NOT NULL,\n" +
                    "    billing_interval VARCHAR(16) NOT NULL,\n" +
                    "    active BOOLEAN NOT NULL,\n" +
                    "    is_public BOOLEAN NOT NULL,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE UNIQUE INDEX IF NOT EXISTS ux_plans_code ON plans (code)",
                    "CREATE TABLE IF NOT EXISTS plan_features (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    plan_id VARCHAR(64) NOT NULL,\n" +
                    "    feature_key VARCHAR(100) NOT NULL,\n" +
                    "    limit_value BIGINT\n" +
                    ")",
                    "CREATE UNIQUE INDEX IF NOT EXISTS ux_plan_features_key ON plan_features (plan_id, feature_key)",
                    "CREATE TABLE IF NOT EXISTS subscriptions (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    account_id VARCHAR(64) NOT NULL,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    plan_id VARCHAR(64) NOT NULL,\n" +
                    "    status INTEGER NOT NULL,\n" +
                    "    provider VARCHAR(32) NOT NULL,\n" +
                    "    provider_customer_id VARCHAR(200) NOT NULL,\n" +
                    "    provider_subscription_id VARCHAR(200) NOT NULL,\n" +
                    "    current_period_end_utc TIMESTAMPTZ,\n" +
                    "    cancel_at_period_end BOOLEAN NOT NULL,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE INDEX IF NOT EXISTS ix_subscriptions_account ON subscriptions (account_id)",
                    "CREATE TABLE IF NOT EXISTS entitlement_overrides (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    account_id VARCHAR(64) NOT NULL,\n" +
                    "    feature_key VARCHAR(100) NOT NULL,\n" +
                    "    limit_value BIGINT,\n" +
                    "    reason VARCHAR(500) NOT NULL,\n" +
                    "    expires_utc TIMESTAMPTZ,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE INDEX IF NOT EXISTS ix_entitlement_overrides_account ON entitlement_overrides (account_id)",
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
                    "    message VARCHAR(1000) NOT NULL,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE INDEX IF NOT EXISTS ix_audit_records_created ON audit_records (created_utc)",
                    "CREATE INDEX IF NOT EXISTS ix_audit_records_tenant ON audit_records (tenant_id, created_utc)",
                    "CREATE TABLE IF NOT EXISTS request_history (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    method VARCHAR(16) NOT NULL,\n" +
                    "    path VARCHAR(2048) NOT NULL,\n" +
                    "    path_template VARCHAR(512) NOT NULL,\n" +
                    "    status_code INTEGER NOT NULL,\n" +
                    "    duration_ms DOUBLE PRECISION NOT NULL,\n" +
                    "    request_bytes BIGINT NOT NULL,\n" +
                    "    response_bytes BIGINT NOT NULL,\n" +
                    "    source_ip VARCHAR(64) NOT NULL,\n" +
                    "    user_agent VARCHAR(500) NOT NULL,\n" +
                    "    is_relay BOOLEAN NOT NULL,\n" +
                    "    request_headers TEXT NOT NULL,\n" +
                    "    response_headers TEXT NOT NULL,\n" +
                    "    request_body TEXT NOT NULL,\n" +
                    "    response_body TEXT NOT NULL,\n" +
                    "    request_body_truncated BOOLEAN NOT NULL,\n" +
                    "    response_body_truncated BOOLEAN NOT NULL,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE INDEX IF NOT EXISTS ix_request_history_created ON request_history (created_utc)"
                }),
                new SchemaMigration(2, "Push devices", new List<string>
                {
                    "CREATE TABLE IF NOT EXISTS devices (\n" +
                    "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id VARCHAR(64) NOT NULL,\n" +
                    "    user_id VARCHAR(64) NOT NULL,\n" +
                    "    expo_push_token VARCHAR(256) NOT NULL,\n" +
                    "    platform VARCHAR(16) NOT NULL,\n" +
                    "    name VARCHAR(100) NOT NULL,\n" +
                    "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                    "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                    ")",
                    "CREATE UNIQUE INDEX IF NOT EXISTS ux_devices_token ON devices (tenant_id, user_id, expo_push_token)",
                    "CREATE INDEX IF NOT EXISTS ix_devices_user ON devices (tenant_id, user_id)",
                    "CREATE INDEX IF NOT EXISTS ix_devices_token ON devices (expo_push_token)"
                }),
                new SchemaMigration(3, "Schema hygiene, session and audit columns", Migration3()),
                new SchemaMigration(4, "Tenancy, roles, credentials, and MFA", PostgresqlMigration4Queries.Statements()),
                new SchemaMigration(5, "User locale", new List<string> { "ALTER TABLE users ADD COLUMN IF NOT EXISTS locale VARCHAR(16) NOT NULL DEFAULT 'en'" }),
                new SchemaMigration(6, "Index invitations by sender", new List<string> { "CREATE INDEX IF NOT EXISTS ix_invitations_sender ON invitations (invited_by_user_id, created_utc)" }),
                // Existing users get the address their signup was audited with.
                new SchemaMigration(7, "User signup address", new List<string> { "ALTER TABLE users ADD COLUMN IF NOT EXISTS signup_ip VARCHAR(64) NOT NULL DEFAULT ''", "UPDATE users SET signup_ip = COALESCE((SELECT MAX(a.source_ip) FROM audit_records a WHERE a.event_type = 'auth.signup' AND a.resource_id = users.id), '') WHERE signup_ip = ''" })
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
                "ALTER TABLE auth_sessions ADD COLUMN IF NOT EXISTS account_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE auth_sessions ADD COLUMN IF NOT EXISTS principal_type VARCHAR(32) NOT NULL DEFAULT 'User'",
                "ALTER TABLE auth_sessions ADD COLUMN IF NOT EXISTS auth_scheme VARCHAR(32) NOT NULL DEFAULT 'Cookie'",
                "ALTER TABLE auth_sessions ADD COLUMN IF NOT EXISTS access_expires_utc TIMESTAMPTZ NULL",
                "ALTER TABLE auth_sessions ADD COLUMN IF NOT EXISTS active BOOLEAN NOT NULL DEFAULT TRUE",
                "ALTER TABLE auth_sessions ADD COLUMN IF NOT EXISTS is_protected BOOLEAN NOT NULL DEFAULT FALSE",
                "ALTER TABLE auth_sessions ADD COLUMN IF NOT EXISTS last_update_utc TIMESTAMPTZ NULL",
                "ALTER TABLE one_time_tokens ADD COLUMN IF NOT EXISTS active BOOLEAN NOT NULL DEFAULT TRUE",
                "ALTER TABLE one_time_tokens ADD COLUMN IF NOT EXISTS last_update_utc TIMESTAMPTZ NULL",
                "ALTER TABLE machines ADD COLUMN IF NOT EXISTS active BOOLEAN NOT NULL DEFAULT TRUE",
                "ALTER TABLE machines ADD COLUMN IF NOT EXISTS is_protected BOOLEAN NOT NULL DEFAULT FALSE",
                "ALTER TABLE plan_features ADD COLUMN IF NOT EXISTS active BOOLEAN NOT NULL DEFAULT TRUE",
                "ALTER TABLE plan_features ADD COLUMN IF NOT EXISTS created_utc TIMESTAMPTZ NULL",
                "ALTER TABLE plan_features ADD COLUMN IF NOT EXISTS last_update_utc TIMESTAMPTZ NULL",
                "ALTER TABLE subscriptions ADD COLUMN IF NOT EXISTS active BOOLEAN NOT NULL DEFAULT TRUE",
                "ALTER TABLE entitlement_overrides ADD COLUMN IF NOT EXISTS active BOOLEAN NOT NULL DEFAULT TRUE",
                "ALTER TABLE entitlement_overrides ADD COLUMN IF NOT EXISTS last_update_utc TIMESTAMPTZ NULL",
                "ALTER TABLE devices ADD COLUMN IF NOT EXISTS active BOOLEAN NOT NULL DEFAULT TRUE",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS correlation_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS trace_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS auth_scheme VARCHAR(32) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS principal_type VARCHAR(32) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS session_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS method VARCHAR(16) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS path VARCHAR(512) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS request_type VARCHAR(200) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS authn_result VARCHAR(32) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS authz_result VARCHAR(32) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS required_permission VARCHAR(100) NOT NULL DEFAULT ''",
                "ALTER TABLE audit_records ADD COLUMN IF NOT EXISTS status_code INTEGER NOT NULL DEFAULT 0",
                "UPDATE auth_sessions SET account_id = COALESCE((SELECT u.account_id FROM users u WHERE u.id = auth_sessions.user_id), '') WHERE account_id = ''",
                "UPDATE auth_sessions SET principal_type = 'Administrator' WHERE user_id IN (SELECT u.id FROM users u WHERE u.is_admin = TRUE)",
                "UPDATE auth_sessions SET auth_scheme = 'Bearer' WHERE client = 'mobile'",
                "UPDATE auth_sessions SET access_expires_utc = last_used_utc WHERE access_expires_utc IS NULL",
                "UPDATE auth_sessions SET active = FALSE WHERE revoked_utc IS NOT NULL",
                "UPDATE auth_sessions SET last_update_utc = COALESCE(revoked_utc, last_used_utc) WHERE last_update_utc IS NULL",
                "UPDATE one_time_tokens SET active = FALSE WHERE used_utc IS NOT NULL",
                "UPDATE one_time_tokens SET last_update_utc = COALESCE(used_utc, created_utc) WHERE last_update_utc IS NULL",
                "UPDATE machines SET active = FALSE WHERE revoked_utc IS NOT NULL",
                "UPDATE plan_features SET created_utc = COALESCE((SELECT p.created_utc FROM plans p WHERE p.id = plan_features.plan_id), now()) WHERE created_utc IS NULL",
                "UPDATE plan_features SET last_update_utc = created_utc WHERE last_update_utc IS NULL",
                "UPDATE entitlement_overrides SET last_update_utc = created_utc WHERE last_update_utc IS NULL",
                "ALTER TABLE auth_sessions ALTER COLUMN access_expires_utc SET NOT NULL",
                "ALTER TABLE auth_sessions ALTER COLUMN last_update_utc SET NOT NULL",
                "ALTER TABLE one_time_tokens ALTER COLUMN last_update_utc SET NOT NULL",
                "ALTER TABLE plan_features ALTER COLUMN created_utc SET NOT NULL",
                "ALTER TABLE plan_features ALTER COLUMN last_update_utc SET NOT NULL",
                "ALTER TABLE entitlement_overrides ALTER COLUMN last_update_utc SET NOT NULL",
                "CREATE INDEX IF NOT EXISTS ix_request_history_tenant ON request_history (tenant_id, created_utc)"
            };
        }

        #endregion
    }
}
