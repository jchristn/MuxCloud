namespace MuxCloud.Core.Database.Postgresql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Postgresql migration 4: tenant memberships, roles and permissions, invitations, credentials, and MFA, with existing
    /// users made owners of their personal tenants.
    /// </summary>
    public static class PostgresqlMigration4Queries
    {
        #region Public-Methods

        /// <summary>
        /// Statements of migration 4, in order. ADD COLUMN statements use IF NOT EXISTS.
        /// </summary>
        /// <returns>Statements.</returns>
        public static List<string> Statements()
        {
            return new List<string>
            {
                "CREATE TABLE IF NOT EXISTS tenant_memberships (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    tenant_id VARCHAR(64) NOT NULL,\n" +
                "    user_id VARCHAR(64) NOT NULL,\n" +
                "    role VARCHAR(64) NOT NULL,\n" +
                "    active BOOLEAN NOT NULL,\n" +
                "    is_protected BOOLEAN NOT NULL,\n" +
                "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_tenant_memberships ON tenant_memberships (tenant_id, user_id)",
                "CREATE INDEX IF NOT EXISTS ix_tenant_memberships_user ON tenant_memberships (user_id)",
                "CREATE TABLE IF NOT EXISTS roles (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    name VARCHAR(254) NOT NULL,\n" +
                "    display_name VARCHAR(254) NOT NULL,\n" +
                "    description VARCHAR(254) NOT NULL,\n" +
                "    scope VARCHAR(64) NOT NULL,\n" +
                "    is_builtin BOOLEAN NOT NULL,\n" +
                "    active BOOLEAN NOT NULL,\n" +
                "    is_protected BOOLEAN NOT NULL,\n" +
                "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_roles_name ON roles (name)",
                "CREATE TABLE IF NOT EXISTS permissions (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    name VARCHAR(254) NOT NULL,\n" +
                "    description VARCHAR(254) NOT NULL,\n" +
                "    active BOOLEAN NOT NULL,\n" +
                "    is_protected BOOLEAN NOT NULL,\n" +
                "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_permissions_name ON permissions (name)",
                "CREATE TABLE IF NOT EXISTS role_permissions (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    role_id VARCHAR(64) NOT NULL,\n" +
                "    permission_id VARCHAR(64) NOT NULL,\n" +
                "    effect VARCHAR(64) NOT NULL,\n" +
                "    active BOOLEAN NOT NULL,\n" +
                "    is_protected BOOLEAN NOT NULL,\n" +
                "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_role_permissions ON role_permissions (role_id, permission_id)",
                "CREATE TABLE IF NOT EXISTS invitations (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    tenant_id VARCHAR(64) NOT NULL,\n" +
                "    email VARCHAR(254) NOT NULL,\n" +
                "    email_normalized VARCHAR(254) NOT NULL,\n" +
                "    role VARCHAR(64) NOT NULL,\n" +
                "    invited_by_user_id VARCHAR(64) NOT NULL,\n" +
                "    status VARCHAR(64) NOT NULL,\n" +
                "    expires_utc TIMESTAMPTZ NOT NULL,\n" +
                "    accepted_utc TIMESTAMPTZ NULL,\n" +
                "    accepted_by_user_id VARCHAR(64) NOT NULL,\n" +
                "    active BOOLEAN NOT NULL,\n" +
                "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                ")",
                "CREATE INDEX IF NOT EXISTS ix_invitations_tenant ON invitations (tenant_id, created_utc)",
                "CREATE INDEX IF NOT EXISTS ix_invitations_email ON invitations (email_normalized)",
                "CREATE TABLE IF NOT EXISTS credentials (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    tenant_id VARCHAR(64) NOT NULL,\n" +
                "    user_id VARCHAR(64) NOT NULL,\n" +
                "    name VARCHAR(254) NOT NULL,\n" +
                "    access_key VARCHAR(64) NOT NULL,\n" +
                "    secret_encrypted VARCHAR(512) NOT NULL,\n" +
                "    secret_last4 VARCHAR(64) NOT NULL,\n" +
                "    expires_utc TIMESTAMPTZ NULL,\n" +
                "    last_used_utc TIMESTAMPTZ NULL,\n" +
                "    revoked_utc TIMESTAMPTZ NULL,\n" +
                "    active BOOLEAN NOT NULL,\n" +
                "    is_protected BOOLEAN NOT NULL,\n" +
                "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_credentials_access_key ON credentials (access_key)",
                "CREATE INDEX IF NOT EXISTS ix_credentials_user ON credentials (tenant_id, user_id)",
                "CREATE TABLE IF NOT EXISTS mfa_factors (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    user_id VARCHAR(64) NOT NULL,\n" +
                "    kind VARCHAR(64) NOT NULL,\n" +
                "    secret_encrypted VARCHAR(512) NOT NULL,\n" +
                "    confirmed_utc TIMESTAMPTZ NULL,\n" +
                "    last_used_step BIGINT NOT NULL,\n" +
                "    active BOOLEAN NOT NULL,\n" +
                "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                ")",
                "CREATE INDEX IF NOT EXISTS ix_mfa_factors_user ON mfa_factors (user_id)",
                "CREATE TABLE IF NOT EXISTS mfa_recovery_codes (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    user_id VARCHAR(64) NOT NULL,\n" +
                "    code_hash VARCHAR(64) NOT NULL,\n" +
                "    used_utc TIMESTAMPTZ NULL,\n" +
                "    active BOOLEAN NOT NULL,\n" +
                "    created_utc TIMESTAMPTZ NOT NULL,\n" +
                "    last_update_utc TIMESTAMPTZ NOT NULL\n" +
                ")",
                "CREATE INDEX IF NOT EXISTS ix_mfa_recovery_codes_user ON mfa_recovery_codes (user_id)",
                "ALTER TABLE machines ADD COLUMN IF NOT EXISTS enrolled_by_user_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE tenants ADD COLUMN IF NOT EXISTS is_personal BOOLEAN NOT NULL DEFAULT FALSE",
                "ALTER TABLE users ADD COLUMN IF NOT EXISTS mfa_enabled BOOLEAN NOT NULL DEFAULT FALSE",
                "UPDATE machines SET enrolled_by_user_id = user_id WHERE enrolled_by_user_id = ''",
                "UPDATE tenants SET is_personal = TRUE WHERE is_protected = FALSE AND id IN (SELECT u.tenant_id FROM users u)",
                "INSERT INTO tenant_memberships (id, tenant_id, user_id, role, active, is_protected, created_utc, last_update_utc)\n" +
                "SELECT 'tmb_' || SUBSTRING(u.id FROM 5), u.tenant_id, u.id, 'owner', TRUE, FALSE, u.created_utc, u.created_utc FROM users u\n" +
                "WHERE NOT EXISTS (SELECT 1 FROM tenant_memberships m WHERE m.tenant_id = u.tenant_id AND m.user_id = u.id)",
                "CREATE INDEX IF NOT EXISTS ix_machines_enrolled_by ON machines (tenant_id, enrolled_by_user_id)"
            };
        }

        #endregion
    }
}
