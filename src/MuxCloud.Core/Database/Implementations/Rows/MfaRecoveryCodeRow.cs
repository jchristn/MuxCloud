namespace MuxCloud.Core.Database.Implementations.Rows
{
    using System;
    using System.Data.Common;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Column mapping for the mfa_recovery_codes table: column list, row mapper, parameters, and portable insert and update statements.
    /// Thread safety: stateless.
    /// </summary>
    public static class MfaRecoveryCodeRow
    {
        #region Public-Members

        /// <summary>
        /// Table name.
        /// </summary>
        public const string Table = "mfa_recovery_codes";

        /// <summary>
        /// Comma-separated column list.
        /// </summary>
        public const string Columns = "id, user_id, code_hash, used_utc, active, created_utc, last_update_utc";

        /// <summary>
        /// Insert statement.
        /// </summary>
        public const string Insert = "INSERT INTO mfa_recovery_codes (id, user_id, code_hash, used_utc, active, created_utc, last_update_utc) VALUES (@id, @user_id, @code_hash, @used_utc, @active, @created_utc, @last_update_utc)";

        /// <summary>
        /// Update-by-identifier statement.
        /// </summary>
        public const string Update = "UPDATE mfa_recovery_codes SET user_id = @user_id, code_hash = @code_hash, used_utc = @used_utc, active = @active, created_utc = @created_utc, last_update_utc = @last_update_utc WHERE id = @id";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Map the current row.
        /// </summary>
        /// <param name="reader">Reader positioned on a row.</param>
        /// <returns>Model.</returns>
        public static MfaRecoveryCode Map(DbDataReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);
            return new MfaRecoveryCode
            {
                Id = Converters.String(reader, "id"),
                UserId = Converters.String(reader, "user_id"),
                CodeHash = Converters.String(reader, "code_hash"),
                UsedUtc = Converters.NullableUtc(reader, "used_utc"),
                Active = Converters.Bool(reader, "active"),
                CreatedUtc = Converters.Utc(reader, "created_utc"),
                LastUpdateUtc = Converters.Utc(reader, "last_update_utc")
            };
        }

        /// <summary>
        /// Parameters for every column.
        /// </summary>
        /// <param name="item">Model.</param>
        /// <returns>Parameters.</returns>
        public static SqlParameters Parameters(MfaRecoveryCode item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return new SqlParameters()
                .Add("id", item.Id)
                .Add("user_id", item.UserId)
                .Add("code_hash", item.CodeHash)
                .Add("used_utc", item.UsedUtc)
                .Add("active", item.Active)
                .Add("created_utc", item.CreatedUtc)
                .Add("last_update_utc", item.LastUpdateUtc);
        }

        #endregion
    }
}
