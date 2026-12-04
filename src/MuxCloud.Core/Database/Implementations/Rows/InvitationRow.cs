namespace MuxCloud.Core.Database.Implementations.Rows
{
    using System;
    using System.Data.Common;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Column mapping for the invitations table: column list, row mapper, parameters, and portable insert and update statements.
    /// Thread safety: stateless.
    /// </summary>
    public static class InvitationRow
    {
        #region Public-Members

        /// <summary>
        /// Table name.
        /// </summary>
        public const string Table = "invitations";

        /// <summary>
        /// Comma-separated column list.
        /// </summary>
        public const string Columns = "id, tenant_id, email, email_normalized, role, invited_by_user_id, status, expires_utc, accepted_utc, accepted_by_user_id, active, created_utc, last_update_utc";

        /// <summary>
        /// Insert statement.
        /// </summary>
        public const string Insert = "INSERT INTO invitations (id, tenant_id, email, email_normalized, role, invited_by_user_id, status, expires_utc, accepted_utc, accepted_by_user_id, active, created_utc, last_update_utc) VALUES (@id, @tenant_id, @email, @email_normalized, @role, @invited_by_user_id, @status, @expires_utc, @accepted_utc, @accepted_by_user_id, @active, @created_utc, @last_update_utc)";

        /// <summary>
        /// Update-by-identifier statement.
        /// </summary>
        public const string Update = "UPDATE invitations SET tenant_id = @tenant_id, email = @email, email_normalized = @email_normalized, role = @role, invited_by_user_id = @invited_by_user_id, status = @status, expires_utc = @expires_utc, accepted_utc = @accepted_utc, accepted_by_user_id = @accepted_by_user_id, active = @active, created_utc = @created_utc, last_update_utc = @last_update_utc WHERE id = @id";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Map the current row.
        /// </summary>
        /// <param name="reader">Reader positioned on a row.</param>
        /// <returns>Model.</returns>
        public static Invitation Map(DbDataReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);
            return new Invitation
            {
                Id = Converters.String(reader, "id"),
                TenantId = Converters.String(reader, "tenant_id"),
                Email = Converters.String(reader, "email"),
                EmailNormalized = Converters.String(reader, "email_normalized"),
                Role = Converters.String(reader, "role"),
                InvitedByUserId = Converters.String(reader, "invited_by_user_id"),
                Status = Converters.String(reader, "status"),
                ExpiresUtc = Converters.Utc(reader, "expires_utc"),
                AcceptedUtc = Converters.NullableUtc(reader, "accepted_utc"),
                AcceptedByUserId = Converters.String(reader, "accepted_by_user_id"),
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
        public static SqlParameters Parameters(Invitation item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return new SqlParameters()
                .Add("id", item.Id)
                .Add("tenant_id", item.TenantId)
                .Add("email", item.Email)
                .Add("email_normalized", item.EmailNormalized)
                .Add("role", item.Role)
                .Add("invited_by_user_id", item.InvitedByUserId)
                .Add("status", item.Status)
                .Add("expires_utc", item.ExpiresUtc)
                .Add("accepted_utc", item.AcceptedUtc)
                .Add("accepted_by_user_id", item.AcceptedByUserId)
                .Add("active", item.Active)
                .Add("created_utc", item.CreatedUtc)
                .Add("last_update_utc", item.LastUpdateUtc);
        }

        #endregion
    }
}
