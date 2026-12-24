namespace MuxCloud.Core.Database.SqlServer.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// SqlServer schema: the migrations table and every versioned migration. Column types are SqlServer-specific.
    /// </summary>
    public static class SqlServerSchemaQueries
    {
        #region Public-Methods

        /// <summary>
        /// Statement that creates schema_migrations when missing.
        /// </summary>
        /// <returns>DDL.</returns>
        public static string CreateMigrationsTable()
        {
            return "IF OBJECT_ID(N'schema_migrations', N'U') IS NULL\n" +
                "CREATE TABLE schema_migrations (\n" +
                "    version INT NOT NULL PRIMARY KEY,\n" +
                "    description NVARCHAR(200) NOT NULL,\n" +
                "    applied_utc DATETIME2 NOT NULL\n" +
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
                    "IF OBJECT_ID(N'accounts', N'U') IS NULL\n" +
                    "CREATE TABLE accounts (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    name NVARCHAR(200) NOT NULL,\n" +
                    "    owner_user_id NVARCHAR(64) NOT NULL,\n" +
                    "    active BIT NOT NULL,\n" +
                    "    is_protected BIT NOT NULL,\n" +
                    "    created_utc DATETIME2 NOT NULL,\n" +
                    "    last_update_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF OBJECT_ID(N'tenants', N'U') IS NULL\n" +
                    "CREATE TABLE tenants (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    account_id NVARCHAR(64) NOT NULL,\n" +
                    "    name NVARCHAR(200) NOT NULL,\n" +
                    "    active BIT NOT NULL,\n" +
                    "    is_protected BIT NOT NULL,\n" +
                    "    created_utc DATETIME2 NOT NULL,\n" +
                    "    last_update_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_tenants_account')\n" +
                    "CREATE INDEX ix_tenants_account ON tenants (account_id)",
                    "IF OBJECT_ID(N'users', N'U') IS NULL\n" +
                    "CREATE TABLE users (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                    "    account_id NVARCHAR(64) NOT NULL,\n" +
                    "    email NVARCHAR(254) NOT NULL,\n" +
                    "    email_normalized NVARCHAR(254) NOT NULL,\n" +
                    "    first_name NVARCHAR(100) NOT NULL,\n" +
                    "    last_name NVARCHAR(100) NOT NULL,\n" +
                    "    password_hash NVARCHAR(200) NOT NULL,\n" +
                    "    password_salt NVARCHAR(200) NOT NULL,\n" +
                    "    password_algorithm NVARCHAR(50) NOT NULL,\n" +
                    "    password_iterations INT NOT NULL,\n" +
                    "    email_verified_utc DATETIME2,\n" +
                    "    terms_version NVARCHAR(50) NOT NULL,\n" +
                    "    terms_accepted_utc DATETIME2,\n" +
                    "    is_admin BIT NOT NULL,\n" +
                    "    is_tenant_admin BIT NOT NULL,\n" +
                    "    active BIT NOT NULL,\n" +
                    "    is_protected BIT NOT NULL,\n" +
                    "    last_login_utc DATETIME2,\n" +
                    "    created_utc DATETIME2 NOT NULL,\n" +
                    "    last_update_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_users_email')\n" +
                    "CREATE UNIQUE INDEX ux_users_email ON users (email_normalized)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_users_tenant')\n" +
                    "CREATE INDEX ix_users_tenant ON users (tenant_id)",
                    "IF OBJECT_ID(N'auth_sessions', N'U') IS NULL\n" +
                    "CREATE TABLE auth_sessions (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                    "    user_id NVARCHAR(64) NOT NULL,\n" +
                    "    client NVARCHAR(20) NOT NULL,\n" +
                    "    device_name NVARCHAR(100) NOT NULL,\n" +
                    "    source_ip NVARCHAR(64) NOT NULL,\n" +
                    "    user_agent NVARCHAR(500) NOT NULL,\n" +
                    "    refresh_token_hash NVARCHAR(128) NOT NULL,\n" +
                    "    previous_refresh_token_hash NVARCHAR(128) NOT NULL,\n" +
                    "    refresh_expires_utc DATETIME2 NOT NULL,\n" +
                    "    last_used_utc DATETIME2 NOT NULL,\n" +
                    "    revoked_utc DATETIME2,\n" +
                    "    revocation_reason NVARCHAR(200) NOT NULL,\n" +
                    "    created_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_auth_sessions_user')\n" +
                    "CREATE INDEX ix_auth_sessions_user ON auth_sessions (tenant_id, user_id)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_auth_sessions_refresh')\n" +
                    "CREATE INDEX ix_auth_sessions_refresh ON auth_sessions (refresh_token_hash)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_auth_sessions_prev_refresh')\n" +
                    "CREATE INDEX ix_auth_sessions_prev_refresh ON auth_sessions (previous_refresh_token_hash)",
                    "IF OBJECT_ID(N'one_time_tokens', N'U') IS NULL\n" +
                    "CREATE TABLE one_time_tokens (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                    "    user_id NVARCHAR(64) NOT NULL,\n" +
                    "    purpose INT NOT NULL,\n" +
                    "    token_hash NVARCHAR(128) NOT NULL,\n" +
                    "    expires_utc DATETIME2 NOT NULL,\n" +
                    "    used_utc DATETIME2,\n" +
                    "    created_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_one_time_tokens_hash')\n" +
                    "CREATE UNIQUE INDEX ux_one_time_tokens_hash ON one_time_tokens (token_hash)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_one_time_tokens_user')\n" +
                    "CREATE INDEX ix_one_time_tokens_user ON one_time_tokens (tenant_id, user_id)",
                    "IF OBJECT_ID(N'machines', N'U') IS NULL\n" +
                    "CREATE TABLE machines (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                    "    user_id NVARCHAR(64) NOT NULL,\n" +
                    "    name NVARCHAR(100) NOT NULL,\n" +
                    "    hostname NVARCHAR(200) NOT NULL,\n" +
                    "    os NVARCHAR(200) NOT NULL,\n" +
                    "    fingerprint NVARCHAR(128) NOT NULL,\n" +
                    "    mux_version NVARCHAR(64) NOT NULL,\n" +
                    "    protocol_version INT NOT NULL,\n" +
                    "    secret_encrypted NVARCHAR(512) NOT NULL,\n" +
                    "    secret_last4 NVARCHAR(8) NOT NULL,\n" +
                    "    last_seen_utc DATETIME2,\n" +
                    "    last_connected_utc DATETIME2,\n" +
                    "    last_disconnected_utc DATETIME2,\n" +
                    "    active_runs INT NOT NULL,\n" +
                    "    awaiting_approval INT NOT NULL,\n" +
                    "    remote_tool_approval BIT NOT NULL,\n" +
                    "    revoked_utc DATETIME2,\n" +
                    "    created_utc DATETIME2 NOT NULL,\n" +
                    "    last_update_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_machines_fingerprint')\n" +
                    "CREATE UNIQUE INDEX ux_machines_fingerprint ON machines (tenant_id, user_id, fingerprint)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_machines_tenant')\n" +
                    "CREATE INDEX ix_machines_tenant ON machines (tenant_id, user_id)",
                    "IF OBJECT_ID(N'machine_connections', N'U') IS NULL\n" +
                    "CREATE TABLE machine_connections (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                    "    machine_id NVARCHAR(64) NOT NULL,\n" +
                    "    node_id NVARCHAR(100) NOT NULL,\n" +
                    "    remote_ip NVARCHAR(64) NOT NULL,\n" +
                    "    protocol_version INT NOT NULL,\n" +
                    "    mux_version NVARCHAR(64) NOT NULL,\n" +
                    "    connected_utc DATETIME2 NOT NULL,\n" +
                    "    disconnected_utc DATETIME2,\n" +
                    "    close_code INT,\n" +
                    "    close_reason NVARCHAR(200) NOT NULL,\n" +
                    "    bytes_in BIGINT NOT NULL,\n" +
                    "    bytes_out BIGINT NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_machine_connections_machine')\n" +
                    "CREATE INDEX ix_machine_connections_machine ON machine_connections (tenant_id, machine_id)",
                    "IF OBJECT_ID(N'plans', N'U') IS NULL\n" +
                    "CREATE TABLE plans (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    code NVARCHAR(64) NOT NULL,\n" +
                    "    name NVARCHAR(100) NOT NULL,\n" +
                    "    price_cents BIGINT NOT NULL,\n" +
                    "    currency NVARCHAR(8) NOT NULL,\n" +
                    "    billing_interval NVARCHAR(16) NOT NULL,\n" +
                    "    active BIT NOT NULL,\n" +
                    "    is_public BIT NOT NULL,\n" +
                    "    created_utc DATETIME2 NOT NULL,\n" +
                    "    last_update_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_plans_code')\n" +
                    "CREATE UNIQUE INDEX ux_plans_code ON plans (code)",
                    "IF OBJECT_ID(N'plan_features', N'U') IS NULL\n" +
                    "CREATE TABLE plan_features (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    plan_id NVARCHAR(64) NOT NULL,\n" +
                    "    feature_key NVARCHAR(100) NOT NULL,\n" +
                    "    limit_value BIGINT\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_plan_features_key')\n" +
                    "CREATE UNIQUE INDEX ux_plan_features_key ON plan_features (plan_id, feature_key)",
                    "IF OBJECT_ID(N'subscriptions', N'U') IS NULL\n" +
                    "CREATE TABLE subscriptions (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    account_id NVARCHAR(64) NOT NULL,\n" +
                    "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                    "    plan_id NVARCHAR(64) NOT NULL,\n" +
                    "    status INT NOT NULL,\n" +
                    "    provider NVARCHAR(32) NOT NULL,\n" +
                    "    provider_customer_id NVARCHAR(200) NOT NULL,\n" +
                    "    provider_subscription_id NVARCHAR(200) NOT NULL,\n" +
                    "    current_period_end_utc DATETIME2,\n" +
                    "    cancel_at_period_end BIT NOT NULL,\n" +
                    "    created_utc DATETIME2 NOT NULL,\n" +
                    "    last_update_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_subscriptions_account')\n" +
                    "CREATE INDEX ix_subscriptions_account ON subscriptions (account_id)",
                    "IF OBJECT_ID(N'entitlement_overrides', N'U') IS NULL\n" +
                    "CREATE TABLE entitlement_overrides (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    account_id NVARCHAR(64) NOT NULL,\n" +
                    "    feature_key NVARCHAR(100) NOT NULL,\n" +
                    "    limit_value BIGINT,\n" +
                    "    reason NVARCHAR(500) NOT NULL,\n" +
                    "    expires_utc DATETIME2,\n" +
                    "    created_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_entitlement_overrides_account')\n" +
                    "CREATE INDEX ix_entitlement_overrides_account ON entitlement_overrides (account_id)",
                    "IF OBJECT_ID(N'audit_records', N'U') IS NULL\n" +
                    "CREATE TABLE audit_records (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                    "    user_id NVARCHAR(64) NOT NULL,\n" +
                    "    event_type NVARCHAR(100) NOT NULL,\n" +
                    "    result NVARCHAR(20) NOT NULL,\n" +
                    "    reason NVARCHAR(500) NOT NULL,\n" +
                    "    resource_type NVARCHAR(50) NOT NULL,\n" +
                    "    resource_id NVARCHAR(64) NOT NULL,\n" +
                    "    source_ip NVARCHAR(64) NOT NULL,\n" +
                    "    user_agent NVARCHAR(500) NOT NULL,\n" +
                    "    request_id NVARCHAR(64) NOT NULL,\n" +
                    "    message NVARCHAR(1000) NOT NULL,\n" +
                    "    created_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_audit_records_created')\n" +
                    "CREATE INDEX ix_audit_records_created ON audit_records (created_utc)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_audit_records_tenant')\n" +
                    "CREATE INDEX ix_audit_records_tenant ON audit_records (tenant_id, created_utc)",
                    "IF OBJECT_ID(N'request_history', N'U') IS NULL\n" +
                    "CREATE TABLE request_history (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                    "    user_id NVARCHAR(64) NOT NULL,\n" +
                    "    method NVARCHAR(16) NOT NULL,\n" +
                    "    path NVARCHAR(2048) NOT NULL,\n" +
                    "    path_template NVARCHAR(512) NOT NULL,\n" +
                    "    status_code INT NOT NULL,\n" +
                    "    duration_ms FLOAT NOT NULL,\n" +
                    "    request_bytes BIGINT NOT NULL,\n" +
                    "    response_bytes BIGINT NOT NULL,\n" +
                    "    source_ip NVARCHAR(64) NOT NULL,\n" +
                    "    user_agent NVARCHAR(500) NOT NULL,\n" +
                    "    is_relay BIT NOT NULL,\n" +
                    "    request_headers NVARCHAR(MAX) NOT NULL,\n" +
                    "    response_headers NVARCHAR(MAX) NOT NULL,\n" +
                    "    request_body NVARCHAR(MAX) NOT NULL,\n" +
                    "    response_body NVARCHAR(MAX) NOT NULL,\n" +
                    "    request_body_truncated BIT NOT NULL,\n" +
                    "    response_body_truncated BIT NOT NULL,\n" +
                    "    created_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_request_history_created')\n" +
                    "CREATE INDEX ix_request_history_created ON request_history (created_utc)"
                }),
                new SchemaMigration(2, "Push devices", new List<string>
                {
                    "IF OBJECT_ID(N'devices', N'U') IS NULL\n" +
                    "CREATE TABLE devices (\n" +
                    "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                    "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                    "    user_id NVARCHAR(64) NOT NULL,\n" +
                    "    expo_push_token NVARCHAR(256) NOT NULL,\n" +
                    "    platform NVARCHAR(16) NOT NULL,\n" +
                    "    name NVARCHAR(100) NOT NULL,\n" +
                    "    created_utc DATETIME2 NOT NULL,\n" +
                    "    last_update_utc DATETIME2 NOT NULL\n" +
                    ")",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_devices_token')\n" +
                    "CREATE UNIQUE INDEX ux_devices_token ON devices (tenant_id, user_id, expo_push_token)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_devices_user')\n" +
                    "CREATE INDEX ix_devices_user ON devices (tenant_id, user_id)",
                    "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_devices_token')\n" +
                    "CREATE INDEX ix_devices_token ON devices (expo_push_token)"
                }),
                new SchemaMigration(3, "Schema hygiene, session and audit columns", Migration3()),
                new SchemaMigration(4, "Tenancy, roles, credentials, and MFA", SqlServerMigration4Queries.Statements()),
                new SchemaMigration(5, "User locale", new List<string> { "IF COL_LENGTH(N'users', N'locale') IS NULL\nALTER TABLE users ADD locale NVARCHAR(16) NOT NULL CONSTRAINT df_users_locale DEFAULT N'en'" }),
                new SchemaMigration(6, "Index invitations by sender", new List<string> { "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_invitations_sender')\nCREATE INDEX ix_invitations_sender ON invitations (invited_by_user_id, created_utc)" }),
                // Existing users get the address their signup was audited with.
                new SchemaMigration(7, "User signup address", new List<string> { "IF COL_LENGTH(N'users', N'signup_ip') IS NULL\nALTER TABLE users ADD signup_ip NVARCHAR(64) NOT NULL CONSTRAINT df_users_signup_ip DEFAULT N''", "UPDATE users SET signup_ip = COALESCE((SELECT MAX(a.source_ip) FROM audit_records a WHERE a.event_type = N'auth.signup' AND a.resource_id = users.id), N'') WHERE signup_ip = N''" })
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
                "IF COL_LENGTH(N'auth_sessions', N'account_id') IS NULL\n" +
                "ALTER TABLE auth_sessions ADD account_id NVARCHAR(64) NOT NULL CONSTRAINT df_auth_sessions_account_id DEFAULT N''",
                "IF COL_LENGTH(N'auth_sessions', N'principal_type') IS NULL\n" +
                "ALTER TABLE auth_sessions ADD principal_type NVARCHAR(32) NOT NULL CONSTRAINT df_auth_sessions_principal_type DEFAULT N'User'",
                "IF COL_LENGTH(N'auth_sessions', N'auth_scheme') IS NULL\n" +
                "ALTER TABLE auth_sessions ADD auth_scheme NVARCHAR(32) NOT NULL CONSTRAINT df_auth_sessions_auth_scheme DEFAULT N'Cookie'",
                "IF COL_LENGTH(N'auth_sessions', N'access_expires_utc') IS NULL\n" +
                "ALTER TABLE auth_sessions ADD access_expires_utc DATETIME2 NULL",
                "IF COL_LENGTH(N'auth_sessions', N'active') IS NULL\n" +
                "ALTER TABLE auth_sessions ADD active BIT NOT NULL CONSTRAINT df_auth_sessions_active DEFAULT 1",
                "IF COL_LENGTH(N'auth_sessions', N'is_protected') IS NULL\n" +
                "ALTER TABLE auth_sessions ADD is_protected BIT NOT NULL CONSTRAINT df_auth_sessions_is_protected DEFAULT 0",
                "IF COL_LENGTH(N'auth_sessions', N'last_update_utc') IS NULL\n" +
                "ALTER TABLE auth_sessions ADD last_update_utc DATETIME2 NULL",
                "IF COL_LENGTH(N'one_time_tokens', N'active') IS NULL\n" +
                "ALTER TABLE one_time_tokens ADD active BIT NOT NULL CONSTRAINT df_one_time_tokens_active DEFAULT 1",
                "IF COL_LENGTH(N'one_time_tokens', N'last_update_utc') IS NULL\n" +
                "ALTER TABLE one_time_tokens ADD last_update_utc DATETIME2 NULL",
                "IF COL_LENGTH(N'machines', N'active') IS NULL\n" +
                "ALTER TABLE machines ADD active BIT NOT NULL CONSTRAINT df_machines_active DEFAULT 1",
                "IF COL_LENGTH(N'machines', N'is_protected') IS NULL\n" +
                "ALTER TABLE machines ADD is_protected BIT NOT NULL CONSTRAINT df_machines_is_protected DEFAULT 0",
                "IF COL_LENGTH(N'plan_features', N'active') IS NULL\n" +
                "ALTER TABLE plan_features ADD active BIT NOT NULL CONSTRAINT df_plan_features_active DEFAULT 1",
                "IF COL_LENGTH(N'plan_features', N'created_utc') IS NULL\n" +
                "ALTER TABLE plan_features ADD created_utc DATETIME2 NULL",
                "IF COL_LENGTH(N'plan_features', N'last_update_utc') IS NULL\n" +
                "ALTER TABLE plan_features ADD last_update_utc DATETIME2 NULL",
                "IF COL_LENGTH(N'subscriptions', N'active') IS NULL\n" +
                "ALTER TABLE subscriptions ADD active BIT NOT NULL CONSTRAINT df_subscriptions_active DEFAULT 1",
                "IF COL_LENGTH(N'entitlement_overrides', N'active') IS NULL\n" +
                "ALTER TABLE entitlement_overrides ADD active BIT NOT NULL CONSTRAINT df_entitlement_overrides_active DEFAULT 1",
                "IF COL_LENGTH(N'entitlement_overrides', N'last_update_utc') IS NULL\n" +
                "ALTER TABLE entitlement_overrides ADD last_update_utc DATETIME2 NULL",
                "IF COL_LENGTH(N'devices', N'active') IS NULL\n" +
                "ALTER TABLE devices ADD active BIT NOT NULL CONSTRAINT df_devices_active DEFAULT 1",
                "IF COL_LENGTH(N'audit_records', N'correlation_id') IS NULL\n" +
                "ALTER TABLE audit_records ADD correlation_id NVARCHAR(64) NOT NULL CONSTRAINT df_audit_records_correlation_id DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'trace_id') IS NULL\n" +
                "ALTER TABLE audit_records ADD trace_id NVARCHAR(64) NOT NULL CONSTRAINT df_audit_records_trace_id DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'auth_scheme') IS NULL\n" +
                "ALTER TABLE audit_records ADD auth_scheme NVARCHAR(32) NOT NULL CONSTRAINT df_audit_records_auth_scheme DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'principal_type') IS NULL\n" +
                "ALTER TABLE audit_records ADD principal_type NVARCHAR(32) NOT NULL CONSTRAINT df_audit_records_principal_type DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'session_id') IS NULL\n" +
                "ALTER TABLE audit_records ADD session_id NVARCHAR(64) NOT NULL CONSTRAINT df_audit_records_session_id DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'method') IS NULL\n" +
                "ALTER TABLE audit_records ADD method NVARCHAR(16) NOT NULL CONSTRAINT df_audit_records_method DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'path') IS NULL\n" +
                "ALTER TABLE audit_records ADD path NVARCHAR(512) NOT NULL CONSTRAINT df_audit_records_path DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'request_type') IS NULL\n" +
                "ALTER TABLE audit_records ADD request_type NVARCHAR(200) NOT NULL CONSTRAINT df_audit_records_request_type DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'authn_result') IS NULL\n" +
                "ALTER TABLE audit_records ADD authn_result NVARCHAR(32) NOT NULL CONSTRAINT df_audit_records_authn_result DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'authz_result') IS NULL\n" +
                "ALTER TABLE audit_records ADD authz_result NVARCHAR(32) NOT NULL CONSTRAINT df_audit_records_authz_result DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'required_permission') IS NULL\n" +
                "ALTER TABLE audit_records ADD required_permission NVARCHAR(100) NOT NULL CONSTRAINT df_audit_records_required_permission DEFAULT N''",
                "IF COL_LENGTH(N'audit_records', N'status_code') IS NULL\n" +
                "ALTER TABLE audit_records ADD status_code INT NOT NULL CONSTRAINT df_audit_records_status_code DEFAULT 0",
                "UPDATE auth_sessions SET account_id = COALESCE((SELECT u.account_id FROM users u WHERE u.id = auth_sessions.user_id), N'') WHERE account_id = N''",
                "UPDATE auth_sessions SET principal_type = N'Administrator' WHERE user_id IN (SELECT u.id FROM users u WHERE u.is_admin = 1)",
                "UPDATE auth_sessions SET auth_scheme = N'Bearer' WHERE client = N'mobile'",
                "UPDATE auth_sessions SET access_expires_utc = last_used_utc WHERE access_expires_utc IS NULL",
                "UPDATE auth_sessions SET active = 0 WHERE revoked_utc IS NOT NULL",
                "UPDATE auth_sessions SET last_update_utc = COALESCE(revoked_utc, last_used_utc) WHERE last_update_utc IS NULL",
                "UPDATE one_time_tokens SET active = 0 WHERE used_utc IS NOT NULL",
                "UPDATE one_time_tokens SET last_update_utc = COALESCE(used_utc, created_utc) WHERE last_update_utc IS NULL",
                "UPDATE machines SET active = 0 WHERE revoked_utc IS NOT NULL",
                "UPDATE plan_features SET created_utc = COALESCE((SELECT p.created_utc FROM plans p WHERE p.id = plan_features.plan_id), SYSUTCDATETIME()) WHERE created_utc IS NULL",
                "UPDATE plan_features SET last_update_utc = created_utc WHERE last_update_utc IS NULL",
                "UPDATE entitlement_overrides SET last_update_utc = created_utc WHERE last_update_utc IS NULL",
                "ALTER TABLE auth_sessions ALTER COLUMN access_expires_utc DATETIME2 NOT NULL",
                "ALTER TABLE auth_sessions ALTER COLUMN last_update_utc DATETIME2 NOT NULL",
                "ALTER TABLE one_time_tokens ALTER COLUMN last_update_utc DATETIME2 NOT NULL",
                "ALTER TABLE plan_features ALTER COLUMN created_utc DATETIME2 NOT NULL",
                "ALTER TABLE plan_features ALTER COLUMN last_update_utc DATETIME2 NOT NULL",
                "ALTER TABLE entitlement_overrides ALTER COLUMN last_update_utc DATETIME2 NOT NULL",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_request_history_tenant')\n" +
                "CREATE INDEX ix_request_history_tenant ON request_history (tenant_id, created_utc)"
            };
        }

        #endregion
    }
}
