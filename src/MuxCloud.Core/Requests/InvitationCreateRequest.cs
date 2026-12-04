namespace MuxCloud.Core.Requests
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// POST /v3.0/api/tenants/{id}/invitations: invite someone by email.
    /// </summary>
    public class InvitationCreateRequest
    {
        #region Public-Members

        /// <summary>
        /// Address.
        /// </summary>
        [JsonPropertyName("email")]
        public string? Email { get; set; } = null;

        /// <summary>
        /// admin, member, or viewer. Default member.
        /// </summary>
        [JsonPropertyName("role")]
        public string? Role { get; set; } = null;

        #endregion
    }
}
