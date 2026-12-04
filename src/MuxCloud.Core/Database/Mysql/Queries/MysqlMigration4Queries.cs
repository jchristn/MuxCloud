namespace MuxCloud.Core.Database.Mysql.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Mysql migration 4: tenant memberships, roles and permissions, invitations, credentials, and MFA, with existing
    /// users made owners of their personal tenants.
    /// </summary>
    public static class MysqlMigration4Queries
    {
        #region Public-Methods

        /// <summary>
        /// Statements of migration 4, in order. ADD COLUMN and CREATE INDEX statements are guarded by the caller.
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
                "    active TINYINT(1) NOT NULL,\n" +
                "    is_protected TINYINT(1) NOT NULL,\n" +
                "    created_utc DATETIME(6) NOT NULL,\n" +
                "    last_update_utc DATETIME(6) NOT NULL\n" +
                ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                "CREATE UNIQUE INDEX ux_tenant_memberships ON tenant_memberships (tenant_id, user_id)",
                "CREATE INDEX ix_tenant_memberships_user ON tenant_memberships (user_id)",
                "CREATE TABLE IF NOT EXISTS roles (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    name VARCHAR(254) NOT NULL,\n" +
                "    display_name VARCHAR(254) NOT NULL,\n" +
                "    description VARCHAR(254) NOT NULL,\n" +
                "    scope VARCHAR(64) NOT NULL,\n" +
                "    is_builtin TINYINT(1) NOT NULL,\n" +
                "    active TINYINT(1) NOT NULL,\n" +
                "    is_protected TINYINT(1) NOT NULL,\n" +
                "    created_utc DATETIME(6) NOT NULL,\n" +
                "    last_update_utc DATETIME(6) NOT NULL\n" +
                ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                "CREATE UNIQUE INDEX ux_roles_name ON roles (name)",
                "CREATE TABLE IF NOT EXISTS permissions (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    name VARCHAR(254) NOT NULL,\n" +
                "    description VARCHAR(254) NOT NULL,\n" +
                "    active TINYINT(1) NOT NULL,\n" +
                "    is_protected TINYINT(1) NOT NULL,\n" +
                "    created_utc DATETIME(6) NOT NULL,\n" +
                "    last_update_utc DATETIME(6) NOT NULL\n" +
                ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                "CREATE UNIQUE INDEX ux_permissions_name ON permissions (name)",
                "CREATE TABLE IF NOT EXISTS role_permissions (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    role_id VARCHAR(64) NOT NULL,\n" +
                "    permission_id VARCHAR(64) NOT NULL,\n" +
                "    effect VARCHAR(64) NOT NULL,\n" +
                "    active TINYINT(1) NOT NULL,\n" +
                "    is_protected TINYINT(1) NOT NULL,\n" +
                "    created_utc DATETIME(6) NOT NULL,\n" +
                "    last_update_utc DATETIME(6) NOT NULL\n" +
                ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                "CREATE UNIQUE INDEX ux_role_permissions ON role_permissions (role_id, permission_id)",
                "CREATE TABLE IF NOT EXISTS invitations (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    tenant_id VARCHAR(64) NOT NULL,\n" +
                "    email VARCHAR(254) NOT NULL,\n" +
                "    email_normalized VARCHAR(254) NOT NULL,\n" +
                "    role VARCHAR(64) NOT NULL,\n" +
                "    invited_by_user_id VARCHAR(64) NOT NULL,\n" +
                "    status VARCHAR(64) NOT NULL,\n" +
                "    expires_utc DATETIME(6) NOT NULL,\n" +
                "    accepted_utc DATETIME(6) NULL,\n" +
                "    accepted_by_user_id VARCHAR(64) NOT NULL,\n" +
                "    active TINYINT(1) NOT NULL,\n" +
                "    created_utc DATETIME(6) NOT NULL,\n" +
                "    last_update_utc DATETIME(6) NOT NULL\n" +
                ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                "CREATE INDEX ix_invitations_tenant ON invitations (tenant_id, created_utc)",
                "CREATE INDEX ix_invitations_email ON invitations (email_normalized)",
                "CREATE TABLE IF NOT EXISTS credentials (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    tenant_id VARCHAR(64) NOT NULL,\n" +
                "    user_id VARCHAR(64) NOT NULL,\n" +
                "    name VARCHAR(254) NOT NULL,\n" +
                "    access_key VARCHAR(64) NOT NULL,\n" +
                "    secret_encrypted VARCHAR(512) NOT NULL,\n" +
                "    secret_last4 VARCHAR(64) NOT NULL,\n" +
                "    expires_utc DATETIME(6) NULL,\n" +
                "    last_used_utc DATETIME(6) NULL,\n" +
                "    revoked_utc DATETIME(6) NULL,\n" +
                "    active TINYINT(1) NOT NULL,\n" +
                "    is_protected TINYINT(1) NOT NULL,\n" +
                "    created_utc DATETIME(6) NOT NULL,\n" +
                "    last_update_utc DATETIME(6) NOT NULL\n" +
                ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                "CREATE UNIQUE INDEX ux_credentials_access_key ON credentials (access_key)",
                "CREATE INDEX ix_credentials_user ON credentials (tenant_id, user_id)",
                "CREATE TABLE IF NOT EXISTS mfa_factors (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    user_id VARCHAR(64) NOT NULL,\n" +
                "    kind VARCHAR(64) NOT NULL,\n" +
                "    secret_encrypted VARCHAR(512) NOT NULL,\n" +
                "    confirmed_utc DATETIME(6) NULL,\n" +
                "    last_used_step BIGINT NOT NULL,\n" +
                "    active TINYINT(1) NOT NULL,\n" +
                "    created_utc DATETIME(6) NOT NULL,\n" +
                "    last_update_utc DATETIME(6) NOT NULL\n" +
                ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                "CREATE INDEX ix_mfa_factors_user ON mfa_factors (user_id)",
                "CREATE TABLE IF NOT EXISTS mfa_recovery_codes (\n" +
                "    id VARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    user_id VARCHAR(64) NOT NULL,\n" +
                "    code_hash VARCHAR(64) NOT NULL,\n" +
                "    used_utc DATETIME(6) NULL,\n" +
                "    active TINYINT(1) NOT NULL,\n" +
                "    created_utc DATETIME(6) NOT NULL,\n" +
                "    last_update_utc DATETIME(6) NOT NULL\n" +
                ") ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_bin",
                "CREATE INDEX ix_mfa_recovery_codes_user ON mfa_recovery_codes (user_id)",
                "ALTER TABLE machines ADD COLUMN enrolled_by_user_id VARCHAR(64) NOT NULL DEFAULT ''",
                "ALTER TABLE tenants ADD COLUMN is_personal TINYINT(1) NOT NULL DEFAULT FALSE",
                "ALTER TABLE users ADD COLUMN mfa_enabled TINYINT(1) NOT NULL DEFAULT FALSE",
                "UPDATE machines SET enrolled_by_user_id = user_id WHERE enrolled_by_user_id = ''",
                "UPDATE tenants SET is_personal = TRUE WHERE is_protected = FALSE AND id IN (SELECT u.tenant_id FROM users u)",
                "INSERT INTO tenant_memberships (id, tenant_id, user_id, role, active, is_protected, created_utc, last_update_utc)\n" +
                "SELECT CONCAT('tmb_', SUBSTRING(u.id, 5)), u.tenant_id, u.id, 'owner', TRUE, FALSE, u.created_utc, u.created_utc FROM users u\n" +
                "WHERE NOT EXISTS (SELECT 1 FROM tenant_memberships m WHERE m.tenant_id = u.tenant_id AND m.user_id = u.id)",
                "CREATE INDEX ix_machines_enrolled_by ON machines (tenant_id, enrolled_by_user_id)"
            };
        }

        #endregion
    }
}
