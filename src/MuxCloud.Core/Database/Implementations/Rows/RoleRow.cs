namespace MuxCloud.Core.Database.Implementations.Rows
{
    using System;
    using System.Data.Common;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Column mapping for the roles table: column list, row mapper, parameters, and portable insert and update statements.
    /// Thread safety: stateless.
    /// </summary>
    public static class RoleRow
    {
        #region Public-Members

        /// <summary>
        /// Table name.
        /// </summary>
        public const string Table = "roles";

        /// <summary>
        /// Comma-separated column list.
        /// </summary>
        public const string Columns = "id, name, display_name, description, scope, is_builtin, active, is_protected, created_utc, last_update_utc";

        /// <summary>
        /// Insert statement.
        /// </summary>
        public const string Insert = "INSERT INTO roles (id, name, display_name, description, scope, is_builtin, active, is_protected, created_utc, last_update_utc) VALUES (@id, @name, @display_name, @description, @scope, @is_builtin, @active, @is_protected, @created_utc, @last_update_utc)";

        /// <summary>
        /// Update-by-identifier statement.
        /// </summary>
        public const string Update = "UPDATE roles SET name = @name, display_name = @display_name, description = @description, scope = @scope, is_builtin = @is_builtin, active = @active, is_protected = @is_protected, created_utc = @created_utc, last_update_utc = @last_update_utc WHERE id = @id";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Map the current row.
        /// </summary>
        /// <param name="reader">Reader positioned on a row.</param>
        /// <returns>Model.</returns>
        public static Role Map(DbDataReader reader)
        {
            ArgumentNullException.ThrowIfNull(reader);
            return new Role
            {
                Id = Converters.String(reader, "id"),
                Name = Converters.String(reader, "name"),
                DisplayName = Converters.String(reader, "display_name"),
                Description = Converters.String(reader, "description"),
                Scope = Converters.String(reader, "scope"),
                IsBuiltIn = Converters.Bool(reader, "is_builtin"),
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
        public static SqlParameters Parameters(Role item)
        {
            ArgumentNullException.ThrowIfNull(item);
            return new SqlParameters()
                .Add("id", item.Id)
                .Add("name", item.Name)
                .Add("display_name", item.DisplayName)
                .Add("description", item.Description)
                .Add("scope", item.Scope)
                .Add("is_builtin", item.IsBuiltIn)
                .Add("active", item.Active)
                .Add("is_protected", item.IsProtected)
                .Add("created_utc", item.CreatedUtc)
                .Add("last_update_utc", item.LastUpdateUtc);
        }

        #endregion
    }
}
