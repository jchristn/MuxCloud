namespace MuxCloud.Core.Database.Implementations.Rows
{
    using System;
    using System.Data.Common;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Column mapping for the credentials table: column list, row mapper, parameters, and portable insert and update statements.
    /// Thread safety: stateless.
    /// </summary>
    public static class CredentialRow
    {
        #region Public-Members

        /// <summary>
        /// Table name.
        /// </summary>
        public const string Table = "credentials";

        /// <summary>
        /// Comma-separated column list.
        /// </summary>
        public const string Columns = "id, tenant_id, user_id, name, access_key, secret_encrypted, secret_last4, expires_utc, last_used_utc, revoked_utc, active, is_protected, created_utc, last_update_utc";

        /// <summary>
        /// Insert statement.
        /// </summary>
        public const string Insert = "INSERT INTO credentials (id, tenant_id, user_id, name, access_key, secret_encrypted, secret_last4, expires_utc, last_used_utc, revoked_utc, active, is_protected, created_utc, last_update_utc) VALUES (@id, @tenant_id, @user_id, @name, @access_key, @secret_encrypted, @secret_last4, @expires_utc, @last_used_utc, @revoked_utc, @active, @is_protected, @created_utc, @last_update_utc)";

        /// <summary>
        /// Update-by-identifier statement.
        /// </summary>
        public const string Update = "UPDATE credentials SET tenant_id = @tenant_id, user_id = @user_id, name = @name, access_key = @access_key, secret_encrypted = @secret_encrypted, secret_last4 = @secret_last4, expires_utc = @expires_utc, last_used_utc = @last_used_utc, revoked_utc = @revoked_utc, active = @active, is_protected = @is_protected, created_utc = @created_utc, last_update_utc = @last_update_utc WHERE id = @id";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Map the current row.
        /// </summary>
        /// <param name="reader">Reader positioned on a row.</param>
        /// <returns>Model.</returns>
        public static Credential Map(DbDataReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);
            return new Credential
            {
                Id = Converters.String(reader, "id"),
                TenantId = Converters.String(reader, "tenant_id"),
                UserId = Converters.String(reader, "user_id"),
                Name = Converters.String(reader, "name"),
                AccessKey = Converters.String(reader, "access_key"),
                SecretEncrypted = Converters.String(reader, "secret_encrypted"),
                SecretLast4 = Converters.String(reader, "secret_last4"),
                ExpiresUtc = Converters.NullableUtc(reader, "expires_utc"),
                LastUsedUtc = Converters.NullableUtc(reader, "last_used_utc"),
                RevokedUtc = Converters.NullableUtc(reader, "revoked_utc"),
                Active = Converters.Bool(reader, "active"),
                IsProtected = Converters.Bool(reader, "is_protected"),
                CreatedUtc = Converters.Utc(reader, "created_utc"),
                LastUpdateUtc = Converters.Utc(reader, "last_update_utc")
            };
        }

        /// <summary>
        /// Parameters for every column.
        /// </summary>
        /// <param name="item">Model.</param>
        /// <returns>Parameters.</returns>
        public static SqlParameters Parameters(Credential item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return new SqlParameters()
                .Add("id", item.Id)
                .Add("tenant_id", item.TenantId)
                .Add("user_id", item.UserId)
                .Add("name", item.Name)
                .Add("access_key", item.AccessKey)
                .Add("secret_encrypted", item.SecretEncrypted)
                .Add("secret_last4", item.SecretLast4)
                .Add("expires_utc", item.ExpiresUtc)
                .Add("last_used_utc", item.LastUsedUtc)
                .Add("revoked_utc", item.RevokedUtc)
                .Add("active", item.Active)
                .Add("is_protected", item.IsProtected)
                .Add("created_utc", item.CreatedUtc)
                .Add("last_update_utc", item.LastUpdateUtc);
        }

        #endregion
    }
}
