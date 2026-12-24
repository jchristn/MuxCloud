namespace MuxCloud.Core.Responses
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// An invitation to a tenant.
    /// </summary>
    public class InvitationDto
    {
        #region Public-Members

        /// <summary>
        /// Invitation identifier.
        /// </summary>
        [JsonPropertyName("id")]
        public string Id { get; set; } = String.Empty;

        /// <summary>
        /// Tenant.
        /// </summary>
        [JsonPropertyName("tenantId")]
        public string TenantId { get; set; } = String.Empty;

        /// <summary>
        /// Tenant name.
        /// </summary>
        [JsonPropertyName("tenantName")]
        public string TenantName { get; set; } = String.Empty;

        /// <summary>
        /// Address invited.
        /// </summary>
        [JsonPropertyName("email")]
        public string Email { get; set; } = String.Empty;

        /// <summary>
        /// Role offered: admin, member, or viewer.
        /// </summary>
        [JsonPropertyName("role")]
        public string Role { get; set; } = String.Empty;

        /// <summary>
        /// pending, accepted, declined, or revoked.
        /// </summary>
        [JsonPropertyName("status")]
        public string Status { get; set; } = String.Empty;

        /// <summary>
        /// Who invited.
        /// </summary>
        [JsonPropertyName("invitedByUserId")]
        public string InvitedByUserId { get; set; } = String.Empty;

        /// <summary>
        /// Email of who invited. Filled only for the inviting tenant (null in the invited user's inbox), and null when that
        /// user no longer exists.
        /// </summary>
        [JsonPropertyName("invitedByEmail")]
        public string? InvitedByEmail { get; set; } = null;

        /// <summary>
        /// When a pending invitation expires.
        /// </summary>
        [JsonPropertyName("expiresUtc")]
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When it was accepted, or null.
        /// </summary>
        [JsonPropertyName("acceptedUtc")]
        public DateTime? AcceptedUtc { get; set; } = null;

        /// <summary>
        /// When it was sent.
        /// </summary>
        [JsonPropertyName("createdUtc")]
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
