namespace MuxCloud.Core.Database.Sqlite.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// Sqlite migration 4: tenant memberships, roles and permissions, invitations, credentials, and MFA, with existing
    /// users made owners of their personal tenants.
    /// </summary>
    public static class SqliteMigration4Queries
    {
        #region Public-Methods

        /// <summary>
        /// Statements of migration 4, in order. ADD COLUMN statements are guarded by the caller.
        /// </summary>
        /// <returns>Statements.</returns>
        public static List<string> Statements()
        {
            return new List<string>
            {
                "CREATE TABLE IF NOT EXISTS tenant_memberships (\n" +
                "    id TEXT NOT NULL PRIMARY KEY,\n" +
                "    tenant_id TEXT NOT NULL,\n" +
                "    user_id TEXT NOT NULL,\n" +
                "    role TEXT NOT NULL,\n" +
                "    active INTEGER NOT NULL,\n" +
                "    is_protected INTEGER NOT NULL,\n" +
                "    created_utc TEXT NOT NULL,\n" +
                "    last_update_utc TEXT NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_tenant_memberships ON tenant_memberships (tenant_id, user_id)",
                "CREATE INDEX IF NOT EXISTS ix_tenant_memberships_user ON tenant_memberships (user_id)",
                "CREATE TABLE IF NOT EXISTS roles (\n" +
                "    id TEXT NOT NULL PRIMARY KEY,\n" +
                "    name TEXT NOT NULL,\n" +
                "    display_name TEXT NOT NULL,\n" +
                "    description TEXT NOT NULL,\n" +
                "    scope TEXT NOT NULL,\n" +
                "    is_builtin INTEGER NOT NULL,\n" +
                "    active INTEGER NOT NULL,\n" +
                "    is_protected INTEGER NOT NULL,\n" +
                "    created_utc TEXT NOT NULL,\n" +
                "    last_update_utc TEXT NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_roles_name ON roles (name)",
                "CREATE TABLE IF NOT EXISTS permissions (\n" +
                "    id TEXT NOT NULL PRIMARY KEY,\n" +
                "    name TEXT NOT NULL,\n" +
                "    description TEXT NOT NULL,\n" +
                "    active INTEGER NOT NULL,\n" +
                "    is_protected INTEGER NOT NULL,\n" +
                "    created_utc TEXT NOT NULL,\n" +
                "    last_update_utc TEXT NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_permissions_name ON permissions (name)",
                "CREATE TABLE IF NOT EXISTS role_permissions (\n" +
                "    id TEXT NOT NULL PRIMARY KEY,\n" +
                "    role_id TEXT NOT NULL,\n" +
                "    permission_id TEXT NOT NULL,\n" +
                "    effect TEXT NOT NULL,\n" +
                "    active INTEGER NOT NULL,\n" +
                "    is_protected INTEGER NOT NULL,\n" +
                "    created_utc TEXT NOT NULL,\n" +
                "    last_update_utc TEXT NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_role_permissions ON role_permissions (role_id, permission_id)",
                "CREATE TABLE IF NOT EXISTS invitations (\n" +
                "    id TEXT NOT NULL PRIMARY KEY,\n" +
                "    tenant_id TEXT NOT NULL,\n" +
                "    email TEXT NOT NULL,\n" +
                "    email_normalized TEXT NOT NULL,\n" +
                "    role TEXT NOT NULL,\n" +
                "    invited_by_user_id TEXT NOT NULL,\n" +
                "    status TEXT NOT NULL,\n" +
                "    expires_utc TEXT NOT NULL,\n" +
                "    accepted_utc TEXT,\n" +
                "    accepted_by_user_id TEXT NOT NULL,\n" +
                "    active INTEGER NOT NULL,\n" +
                "    created_utc TEXT NOT NULL,\n" +
                "    last_update_utc TEXT NOT NULL\n" +
                ")",
                "CREATE INDEX IF NOT EXISTS ix_invitations_tenant ON invitations (tenant_id, created_utc)",
                "CREATE INDEX IF NOT EXISTS ix_invitations_email ON invitations (email_normalized)",
                "CREATE TABLE IF NOT EXISTS credentials (\n" +
                "    id TEXT NOT NULL PRIMARY KEY,\n" +
                "    tenant_id TEXT NOT NULL,\n" +
                "    user_id TEXT NOT NULL,\n" +
                "    name TEXT NOT NULL,\n" +
                "    access_key TEXT NOT NULL,\n" +
                "    secret_encrypted TEXT NOT NULL,\n" +
                "    secret_last4 TEXT NOT NULL,\n" +
                "    expires_utc TEXT,\n" +
                "    last_used_utc TEXT,\n" +
                "    revoked_utc TEXT,\n" +
                "    active INTEGER NOT NULL,\n" +
                "    is_protected INTEGER NOT NULL,\n" +
                "    created_utc TEXT NOT NULL,\n" +
                "    last_update_utc TEXT NOT NULL\n" +
                ")",
                "CREATE UNIQUE INDEX IF NOT EXISTS ux_credentials_access_key ON credentials (access_key)",
                "CREATE INDEX IF NOT EXISTS ix_credentials_user ON credentials (tenant_id, user_id)",
                "CREATE TABLE IF NOT EXISTS mfa_factors (\n" +
                "    id TEXT NOT NULL PRIMARY KEY,\n" +
                "    user_id TEXT NOT NULL,\n" +
                "    kind TEXT NOT NULL,\n" +
                "    secret_encrypted TEXT NOT NULL,\n" +
                "    confirmed_utc TEXT,\n" +
                "    last_used_step INTEGER NOT NULL,\n" +
                "    active INTEGER NOT NULL,\n" +
                "    created_utc TEXT NOT NULL,\n" +
                "    last_update_utc TEXT NOT NULL\n" +
                ")",
                "CREATE INDEX IF NOT EXISTS ix_mfa_factors_user ON mfa_factors (user_id)",
                "CREATE TABLE IF NOT EXISTS mfa_recovery_codes (\n" +
                "    id TEXT NOT NULL PRIMARY KEY,\n" +
                "    user_id TEXT NOT NULL,\n" +
                "    code_hash TEXT NOT NULL,\n" +
                "    used_utc TEXT,\n" +
                "    active INTEGER NOT NULL,\n" +
                "    created_utc TEXT NOT NULL,\n" +
                "    last_update_utc TEXT NOT NULL\n" +
                ")",
                "CREATE INDEX IF NOT EXISTS ix_mfa_recovery_codes_user ON mfa_recovery_codes (user_id)",
                "ALTER TABLE machines ADD COLUMN enrolled_by_user_id TEXT NOT NULL DEFAULT ''",
                "ALTER TABLE tenants ADD COLUMN is_personal INTEGER NOT NULL DEFAULT 0",
                "ALTER TABLE users ADD COLUMN mfa_enabled INTEGER NOT NULL DEFAULT 0",
                "UPDATE machines SET enrolled_by_user_id = user_id WHERE enrolled_by_user_id = ''",
                "UPDATE tenants SET is_personal = 1 WHERE is_protected = 0 AND id IN (SELECT u.tenant_id FROM users u)",
                "INSERT INTO tenant_memberships (id, tenant_id, user_id, role, active, is_protected, created_utc, last_update_utc)\n" +
                "SELECT 'tmb_' || SUBSTR(u.id, 5), u.tenant_id, u.id, 'owner', 1, 0, u.created_utc, u.created_utc FROM users u\n" +
                "WHERE NOT EXISTS (SELECT 1 FROM tenant_memberships m WHERE m.tenant_id = u.tenant_id AND m.user_id = u.id)",
                "CREATE INDEX IF NOT EXISTS ix_machines_enrolled_by ON machines (tenant_id, enrolled_by_user_id)"
            };
        }

        #endregion
    }
}
