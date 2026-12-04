namespace MuxCloud.Core.Responses
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A member of a tenant.
    /// </summary>
    public class MemberDto
    {
        #region Public-Members

        /// <summary>
        /// User identifier.
        /// </summary>
        [JsonPropertyName("userId")]
        public string UserId { get; set; } = String.Empty;

        /// <summary>
        /// Email.
        /// </summary>
        [JsonPropertyName("email")]
        public string Email { get; set; } = String.Empty;

        /// <summary>
        /// First name.
        /// </summary>
        [JsonPropertyName("firstName")]
        public string FirstName { get; set; } = String.Empty;

        /// <summary>
        /// Last name.
        /// </summary>
        [JsonPropertyName("lastName")]
        public string LastName { get; set; } = String.Empty;

        /// <summary>
        /// Role: owner, admin, member, or viewer.
        /// </summary>
        [JsonPropertyName("role")]
        public string Role { get; set; } = String.Empty;

        /// <summary>
        /// When they joined.
        /// </summary>
        [JsonPropertyName("joinedUtc")]
        public DateTime JoinedUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
