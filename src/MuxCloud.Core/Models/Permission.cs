namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// A permission: one named operation, for example machines.read.
    /// </summary>
    public class Permission
    {
        #region Public-Members

        /// <summary>
        /// Permission identifier (prefix prm_).
        /// </summary>
        public string Id { get; set; } = IdGenerator.NewId(Constants.PermissionPrefix);

        /// <summary>
        /// Unique name, for example machines.read.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// What the permission allows.
        /// </summary>
        public string Description { get; set; } = String.Empty;

        /// <summary>
        /// Whether the permission is in force.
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
