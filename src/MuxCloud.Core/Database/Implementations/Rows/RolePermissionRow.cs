namespace MuxCloud.Core.Database.Implementations.Rows
{
    using System;
    using System.Data.Common;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Column mapping for the role_permissions table: column list, row mapper, parameters, and portable insert and update statements.
    /// Thread safety: stateless.
    /// </summary>
    public static class RolePermissionRow
    {
        #region Public-Members

        /// <summary>
        /// Table name.
        /// </summary>
        public const string Table = "role_permissions";

        /// <summary>
        /// Comma-separated column list.
        /// </summary>
        public const string Columns = "id, role_id, permission_id, effect, active, is_protected, created_utc, last_update_utc";

        /// <summary>
        /// Insert statement.
        /// </summary>
        public const string Insert = "INSERT INTO role_permissions (id, role_id, permission_id, effect, active, is_protected, created_utc, last_update_utc) VALUES (@id, @role_id, @permission_id, @effect, @active, @is_protected, @created_utc, @last_update_utc)";

        /// <summary>
        /// Update-by-identifier statement.
        /// </summary>
        public const string Update = "UPDATE role_permissions SET role_id = @role_id, permission_id = @permission_id, effect = @effect, active = @active, is_protected = @is_protected, created_utc = @created_utc, last_update_utc = @last_update_utc WHERE id = @id";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Map the current row.
        /// </summary>
        /// <param name="reader">Reader positioned on a row.</param>
        /// <returns>Model.</returns>
        public static RolePermission Map(DbDataReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);
            return new RolePermission
            {
                Id = Converters.String(reader, "id"),
                RoleId = Converters.String(reader, "role_id"),
                PermissionId = Converters.String(reader, "permission_id"),
                Effect = Converters.String(reader, "effect"),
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
        public static SqlParameters Parameters(RolePermission item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return new SqlParameters()
                .Add("id", item.Id)
                .Add("role_id", item.RoleId)
                .Add("permission_id", item.PermissionId)
                .Add("effect", item.Effect)
                .Add("active", item.Active)
                .Add("is_protected", item.IsProtected)
                .Add("created_utc", item.CreatedUtc)
                .Add("last_update_utc", item.LastUpdateUtc);
        }

        #endregion
    }
}
