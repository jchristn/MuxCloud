namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// A role: a named set of permission grants. The built-in roles are seeded and protected.
    /// </summary>
    public class Role
    {
        #region Public-Members

        /// <summary>
        /// Role identifier (prefix rol_).
        /// </summary>
        public string Id { get; set; } = IdGenerator.NewId(Constants.RolePrefix);

        /// <summary>
        /// Unique name, for example owner.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Display name.
        /// </summary>
        public string DisplayName { get; set; } = String.Empty;

        /// <summary>
        /// What the role is for.
        /// </summary>
        public string Description { get; set; } = String.Empty;

        /// <summary>
        /// Where the role applies: tenant (assigned through memberships) or system (operators, outside tenants). Default tenant.
        /// </summary>
        public string Scope { get; set; } = "tenant";

        /// <summary>
        /// Whether the role is one of the built-in roles.
        /// </summary>
        public bool IsBuiltIn { get; set; } = false;

        /// <summary>
        /// Whether the role is in force.
        /// </summary>
        public bool Active { get; set; } = true;

        /// <summary>
        /// Protected from change and deletion.
        /// </summary>
        public bool IsProtected { get; set; } = false;

        /// <summary>
        /// Creation time, UTC.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Last update time, UTC.
        /// </summary>
        public DateTime LastUpdateUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
