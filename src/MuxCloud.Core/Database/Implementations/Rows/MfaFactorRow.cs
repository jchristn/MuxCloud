namespace MuxCloud.Core.Database.Implementations.Rows
{
    using System;
    using System.Data.Common;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Column mapping for the mfa_factors table: column list, row mapper, parameters, and portable insert and update statements.
    /// Thread safety: stateless.
    /// </summary>
    public static class MfaFactorRow
    {
        #region Public-Members

        /// <summary>
        /// Table name.
        /// </summary>
        public const string Table = "mfa_factors";

        /// <summary>
        /// Comma-separated column list.
        /// </summary>
        public const string Columns = "id, user_id, kind, secret_encrypted, confirmed_utc, last_used_step, active, created_utc, last_update_utc";

        /// <summary>
        /// Insert statement.
        /// </summary>
        public const string Insert = "INSERT INTO mfa_factors (id, user_id, kind, secret_encrypted, confirmed_utc, last_used_step, active, created_utc, last_update_utc) VALUES (@id, @user_id, @kind, @secret_encrypted, @confirmed_utc, @last_used_step, @active, @created_utc, @last_update_utc)";

        /// <summary>
        /// Update-by-identifier statement.
        /// </summary>
        public const string Update = "UPDATE mfa_factors SET user_id = @user_id, kind = @kind, secret_encrypted = @secret_encrypted, confirmed_utc = @confirmed_utc, last_used_step = @last_used_step, active = @active, created_utc = @created_utc, last_update_utc = @last_update_utc WHERE id = @id";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Map the current row.
        /// </summary>
        /// <param name="reader">Reader positioned on a row.</param>
        /// <returns>Model.</returns>
        public static MfaFactor Map(DbDataReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);
            return new MfaFactor
            {
                Id = Converters.String(reader, "id"),
                UserId = Converters.String(reader, "user_id"),
                Kind = Converters.String(reader, "kind"),
                SecretEncrypted = Converters.String(reader, "secret_encrypted"),
                ConfirmedUtc = Converters.NullableUtc(reader, "confirmed_utc"),
                LastUsedStep = Converters.Long(reader, "last_used_step"),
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
        public static SqlParameters Parameters(MfaFactor item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return new SqlParameters()
                .Add("id", item.Id)
                .Add("user_id", item.UserId)
                .Add("kind", item.Kind)
                .Add("secret_encrypted", item.SecretEncrypted)
                .Add("confirmed_utc", item.ConfirmedUtc)
                .Add("last_used_step", item.LastUsedStep)
                .Add("active", item.Active)
                .Add("created_utc", item.CreatedUtc)
                .Add("last_update_utc", item.LastUpdateUtc);
        }

        #endregion
    }
}
