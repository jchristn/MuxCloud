namespace MuxCloud.Core.Database.SqlServer.Queries
{
    using System.Collections.Generic;

    /// <summary>
    /// SqlServer migration 4: tenant memberships, roles and permissions, invitations, credentials, and MFA, with existing
    /// users made owners of their personal tenants.
    /// </summary>
    public static class SqlServerMigration4Queries
    {
        #region Public-Methods

        /// <summary>
        /// Statements of migration 4, in order. Every statement checks for what it creates.
        /// </summary>
        /// <returns>Statements.</returns>
        public static List<string> Statements()
        {
            return new List<string>
            {
                "IF OBJECT_ID(N'tenant_memberships', N'U') IS NULL\n" +
                "CREATE TABLE tenant_memberships (\n" +
                "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                "    user_id NVARCHAR(64) NOT NULL,\n" +
                "    role NVARCHAR(64) NOT NULL,\n" +
                "    active BIT NOT NULL,\n" +
                "    is_protected BIT NOT NULL,\n" +
                "    created_utc DATETIME2 NOT NULL,\n" +
                "    last_update_utc DATETIME2 NOT NULL\n" +
                ")",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_tenant_memberships')\n" +
                "CREATE UNIQUE INDEX ux_tenant_memberships ON tenant_memberships (tenant_id, user_id)",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_tenant_memberships_user')\n" +
                "CREATE INDEX ix_tenant_memberships_user ON tenant_memberships (user_id)",
                "IF OBJECT_ID(N'roles', N'U') IS NULL\n" +
                "CREATE TABLE roles (\n" +
                "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    name NVARCHAR(254) NOT NULL,\n" +
                "    display_name NVARCHAR(254) NOT NULL,\n" +
                "    description NVARCHAR(254) NOT NULL,\n" +
                "    scope NVARCHAR(64) NOT NULL,\n" +
                "    is_builtin BIT NOT NULL,\n" +
                "    active BIT NOT NULL,\n" +
                "    is_protected BIT NOT NULL,\n" +
                "    created_utc DATETIME2 NOT NULL,\n" +
                "    last_update_utc DATETIME2 NOT NULL\n" +
                ")",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_roles_name')\n" +
                "CREATE UNIQUE INDEX ux_roles_name ON roles (name)",
                "IF OBJECT_ID(N'permissions', N'U') IS NULL\n" +
                "CREATE TABLE permissions (\n" +
                "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    name NVARCHAR(254) NOT NULL,\n" +
                "    description NVARCHAR(254) NOT NULL,\n" +
                "    active BIT NOT NULL,\n" +
                "    is_protected BIT NOT NULL,\n" +
                "    created_utc DATETIME2 NOT NULL,\n" +
                "    last_update_utc DATETIME2 NOT NULL\n" +
                ")",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_permissions_name')\n" +
                "CREATE UNIQUE INDEX ux_permissions_name ON permissions (name)",
                "IF OBJECT_ID(N'role_permissions', N'U') IS NULL\n" +
                "CREATE TABLE role_permissions (\n" +
                "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    role_id NVARCHAR(64) NOT NULL,\n" +
                "    permission_id NVARCHAR(64) NOT NULL,\n" +
                "    effect NVARCHAR(64) NOT NULL,\n" +
                "    active BIT NOT NULL,\n" +
                "    is_protected BIT NOT NULL,\n" +
                "    created_utc DATETIME2 NOT NULL,\n" +
                "    last_update_utc DATETIME2 NOT NULL\n" +
                ")",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_role_permissions')\n" +
                "CREATE UNIQUE INDEX ux_role_permissions ON role_permissions (role_id, permission_id)",
                "IF OBJECT_ID(N'invitations', N'U') IS NULL\n" +
                "CREATE TABLE invitations (\n" +
                "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                "    email NVARCHAR(254) NOT NULL,\n" +
                "    email_normalized NVARCHAR(254) NOT NULL,\n" +
                "    role NVARCHAR(64) NOT NULL,\n" +
                "    invited_by_user_id NVARCHAR(64) NOT NULL,\n" +
                "    status NVARCHAR(64) NOT NULL,\n" +
                "    expires_utc DATETIME2 NOT NULL,\n" +
                "    accepted_utc DATETIME2 NULL,\n" +
                "    accepted_by_user_id NVARCHAR(64) NOT NULL,\n" +
                "    active BIT NOT NULL,\n" +
                "    created_utc DATETIME2 NOT NULL,\n" +
                "    last_update_utc DATETIME2 NOT NULL\n" +
                ")",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_invitations_tenant')\n" +
                "CREATE INDEX ix_invitations_tenant ON invitations (tenant_id, created_utc)",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_invitations_email')\n" +
                "CREATE INDEX ix_invitations_email ON invitations (email_normalized)",
                "IF OBJECT_ID(N'credentials', N'U') IS NULL\n" +
                "CREATE TABLE credentials (\n" +
                "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    tenant_id NVARCHAR(64) NOT NULL,\n" +
                "    user_id NVARCHAR(64) NOT NULL,\n" +
                "    name NVARCHAR(254) NOT NULL,\n" +
                "    access_key NVARCHAR(64) NOT NULL,\n" +
                "    secret_encrypted NVARCHAR(512) NOT NULL,\n" +
                "    secret_last4 NVARCHAR(64) NOT NULL,\n" +
                "    expires_utc DATETIME2 NULL,\n" +
                "    last_used_utc DATETIME2 NULL,\n" +
                "    revoked_utc DATETIME2 NULL,\n" +
                "    active BIT NOT NULL,\n" +
                "    is_protected BIT NOT NULL,\n" +
                "    created_utc DATETIME2 NOT NULL,\n" +
                "    last_update_utc DATETIME2 NOT NULL\n" +
                ")",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ux_credentials_access_key')\n" +
                "CREATE UNIQUE INDEX ux_credentials_access_key ON credentials (access_key)",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_credentials_user')\n" +
                "CREATE INDEX ix_credentials_user ON credentials (tenant_id, user_id)",
                "IF OBJECT_ID(N'mfa_factors', N'U') IS NULL\n" +
                "CREATE TABLE mfa_factors (\n" +
                "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    user_id NVARCHAR(64) NOT NULL,\n" +
                "    kind NVARCHAR(64) NOT NULL,\n" +
                "    secret_encrypted NVARCHAR(512) NOT NULL,\n" +
                "    confirmed_utc DATETIME2 NULL,\n" +
                "    last_used_step BIGINT NOT NULL,\n" +
                "    active BIT NOT NULL,\n" +
                "    created_utc DATETIME2 NOT NULL,\n" +
                "    last_update_utc DATETIME2 NOT NULL\n" +
                ")",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_mfa_factors_user')\n" +
                "CREATE INDEX ix_mfa_factors_user ON mfa_factors (user_id)",
                "IF OBJECT_ID(N'mfa_recovery_codes', N'U') IS NULL\n" +
                "CREATE TABLE mfa_recovery_codes (\n" +
                "    id NVARCHAR(64) NOT NULL PRIMARY KEY,\n" +
                "    user_id NVARCHAR(64) NOT NULL,\n" +
                "    code_hash NVARCHAR(64) NOT NULL,\n" +
                "    used_utc DATETIME2 NULL,\n" +
                "    active BIT NOT NULL,\n" +
                "    created_utc DATETIME2 NOT NULL,\n" +
                "    last_update_utc DATETIME2 NOT NULL\n" +
                ")",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_mfa_recovery_codes_user')\n" +
                "CREATE INDEX ix_mfa_recovery_codes_user ON mfa_recovery_codes (user_id)",
                "IF COL_LENGTH(N'machines', N'enrolled_by_user_id') IS NULL\n" +
                "ALTER TABLE machines ADD enrolled_by_user_id NVARCHAR(64) NOT NULL CONSTRAINT df_machines_enrolled_by_user_id DEFAULT N''",
                "IF COL_LENGTH(N'tenants', N'is_personal') IS NULL\n" +
                "ALTER TABLE tenants ADD is_personal BIT NOT NULL CONSTRAINT df_tenants_is_personal DEFAULT 0",
                "IF COL_LENGTH(N'users', N'mfa_enabled') IS NULL\n" +
                "ALTER TABLE users ADD mfa_enabled BIT NOT NULL CONSTRAINT df_users_mfa_enabled DEFAULT 0",
                "UPDATE machines SET enrolled_by_user_id = user_id WHERE enrolled_by_user_id = N''",
                "UPDATE tenants SET is_personal = 1 WHERE is_protected = 0 AND id IN (SELECT u.tenant_id FROM users u)",
                "INSERT INTO tenant_memberships (id, tenant_id, user_id, role, active, is_protected, created_utc, last_update_utc)\n" +
                "SELECT N'tmb_' + SUBSTRING(u.id, 5, 64), u.tenant_id, u.id, N'owner', 1, 0, u.created_utc, u.created_utc FROM users u\n" +
                "WHERE NOT EXISTS (SELECT 1 FROM tenant_memberships m WHERE m.tenant_id = u.tenant_id AND m.user_id = u.id)",
                "IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'ix_machines_enrolled_by')\n" +
                "CREATE INDEX ix_machines_enrolled_by ON machines (tenant_id, enrolled_by_user_id)"
            };
        }

        #endregion
    }
}
