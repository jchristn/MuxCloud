namespace MuxCloud.Core.Database.Implementations.Rows
{
    using System;
    using System.Data.Common;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Column mapping for the permissions table: column list, row mapper, parameters, and portable insert and update statements.
    /// Thread safety: stateless.
    /// </summary>
    public static class PermissionRow
    {
        #region Public-Members

        /// <summary>
        /// Table name.
        /// </summary>
        public const string Table = "permissions";

        /// <summary>
        /// Comma-separated column list.
        /// </summary>
        public const string Columns = "id, name, description, active, is_protected, created_utc, last_update_utc";

        /// <summary>
        /// Insert statement.
        /// </summary>
        public const string Insert = "INSERT INTO permissions (id, name, description, active, is_protected, created_utc, last_update_utc) VALUES (@id, @name, @description, @active, @is_protected, @created_utc, @last_update_utc)";

        /// <summary>
        /// Update-by-identifier statement.
        /// </summary>
        public const string Update = "UPDATE permissions SET name = @name, description = @description, active = @active, is_protected = @is_protected, created_utc = @created_utc, last_update_utc = @last_update_utc WHERE id = @id";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Map the current row.
        /// </summary>
        /// <param name="reader">Reader positioned on a row.</param>
        /// <returns>Model.</returns>
        public static Permission Map(DbDataReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);
            return new Permission
            {
                Id = Converters.String(reader, "id"),
                Name = Converters.String(reader, "name"),
                Description = Converters.String(reader, "description"),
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
        public static SqlParameters Parameters(Permission item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return new SqlParameters()
                .Add("id", item.Id)
                .Add("name", item.Name)
                .Add("description", item.Description)
                .Add("active", item.Active)
                .Add("is_protected", item.IsProtected)
                .Add("created_utc", item.CreatedUtc)
                .Add("last_update_utc", item.LastUpdateUtc);
        }

        #endregion
    }
}
