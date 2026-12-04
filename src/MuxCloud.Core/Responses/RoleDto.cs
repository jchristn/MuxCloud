namespace MuxCloud.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A built-in role.
    /// </summary>
    public class RoleDto
    {
        #region Public-Members

        /// <summary>
        /// Name: owner, admin, member, viewer, or system.
        /// </summary>
        [JsonPropertyName("name")]
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// Display name.
        /// </summary>
        [JsonPropertyName("displayName")]
        public string DisplayName { get; set; } = String.Empty;

        /// <summary>
        /// Description.
        /// </summary>
        [JsonPropertyName("description")]
        public string Description { get; set; } = String.Empty;

        /// <summary>
        /// tenant, or system for the operator role outside tenants.
        /// </summary>
        [JsonPropertyName("scope")]
        public string Scope { get; set; } = String.Empty;

        /// <summary>
        /// Permissions allowed, sorted. Never null.
        /// </summary>
        [JsonPropertyName("permissions")]
        public List<string> Permissions { get; set; } = new List<string>();

        #endregion
    }
}
