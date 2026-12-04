namespace MuxCloud.Core.Models
{
    using System;

    /// <summary>
    /// One permission of a role with its effect, as the authorization evaluator reads it.
    /// </summary>
    public class PermissionGrant
    {
        #region Public-Members

        /// <summary>
        /// Role name.
        /// </summary>
        public string Role { get; set; } = String.Empty;

        /// <summary>
        /// Permission name, for example machines.read.
        /// </summary>
        public string Permission { get; set; } = String.Empty;

        /// <summary>
        /// allow or deny. A deny beats every allow.
        /// </summary>
        public string Effect { get; set; } = "allow";

        #endregion
    }
}
