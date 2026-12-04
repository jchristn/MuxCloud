namespace MuxCloud.Core.Models
{
    using System;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// One grant in a role: a permission with an effect, allow or deny. A deny beats every allow.
    /// </summary>
    public class RolePermission
    {
        #region Public-Members

        /// <summary>
        /// Grant identifier (prefix rpm_).
        /// </summary>
        public string Id { get; set; } = IdGenerator.NewId(Constants.RolePermissionPrefix);

        /// <summary>
        /// Role.
        /// </summary>
        public string RoleId { get; set; } = String.Empty;

        /// <summary>
        /// Permission.
        /// </summary>
        public string PermissionId { get; set; } = String.Empty;

        /// <summary>
        /// allow or deny. Default allow.
        /// </summary>
        public string Effect { get; set; } = "allow";

        /// <summary>
        /// Whether the grant is in force.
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
