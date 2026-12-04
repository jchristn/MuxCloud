namespace MuxCloud.Core.Requests
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// PUT /v3.0/api/tenants/{id}/members/{userId}: change a member's role.
    /// </summary>
    public class MemberRoleRequest
    {
        #region Public-Members

        /// <summary>
        /// owner, admin, member, or viewer. Owner changes need an owner.
        /// </summary>
        [JsonPropertyName("role")]
        public string? Role { get; set; } = null;

        #endregion
    }
}
