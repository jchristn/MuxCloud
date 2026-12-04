namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Seeds the built-in permissions, roles, and grants (<see cref="BuiltInRoles"/>) as protected rows. Adds what is
    /// missing and leaves every existing row, including grants an operator added, as it is. Idempotent.
    /// Thread safety: stateless.
    /// </summary>
    public static class RbacSeeder
    {
        #region Public-Methods

        /// <summary>
        /// Seed missing permissions, roles, and grants.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="log">Receives one line per role seeded, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Rows added.</returns>
        /// <exception cref="ArgumentNullException">db is null.</exception>
        public static async Task<int> SeedAsync(DatabaseDriverBase db, Action<string>? log, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(db);
            int added = 0;
            Dictionary<string, Permission> permissions = (await db.Roles.ListPermissionsAsync(token).ConfigureAwait(false)).ToDictionary(p => p.Name, StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in Permissions.Descriptions)
            {
                if (permissions.ContainsKey(pair.Key)) continue;
                permissions[pair.Key] = await db.Roles.CreatePermissionAsync(new Permission { Name = pair.Key, Description = pair.Value, IsProtected = true }, token).ConfigureAwait(false);
                added++;
            }

            HashSet<string> granted = new HashSet<string>((await db.Roles.ListGrantsAsync(token).ConfigureAwait(false)).Select(g => g.Role + "|" + g.Permission), StringComparer.Ordinal);
            foreach (BuiltInRole definition in BuiltInRoles.All)
            {
                Role? role = await db.Roles.ReadRoleByNameAsync(definition.Name, token).ConfigureAwait(false);
                if (role == null)
                {
                    role = await db.Roles.CreateRoleAsync(new Role { Name = definition.Name, DisplayName = definition.DisplayName, Description = definition.Description, Scope = definition.Scope, IsBuiltIn = true, IsProtected = true }, token).ConfigureAwait(false);
                    added++;
                    log?.Invoke("seeded role " + role.Name);
                }

                foreach (string name in definition.Allow)
                {
                    Permission permission = permissions[name];
                    if (granted.Contains(role.Name + "|" + name) || await db.Roles.ReadGrantAsync(role.Id, permission.Id, token).ConfigureAwait(false) != null) continue;
                    await db.Roles.CreateGrantAsync(new RolePermission { RoleId = role.Id, PermissionId = permission.Id, Effect = "allow", IsProtected = true }, token).ConfigureAwait(false);
                    added++;
                }
            }

            return added;
        }

        #endregion
    }
}
