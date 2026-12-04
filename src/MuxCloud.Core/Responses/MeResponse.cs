namespace MuxCloud.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Response of GET /v3.0/api/auth/me.
    /// </summary>
    public class MeResponse
    {
        #region Public-Members

        /// <summary>
        /// Current user.
        /// </summary>
        [JsonPropertyName("user")]
        public UserDto User { get; set; } = new UserDto();

        /// <summary>
        /// Current session.
        /// </summary>
        [JsonPropertyName("sessionId")]
        public string SessionId { get; set; } = String.Empty;

        /// <summary>
        /// Entitlements.
        /// </summary>
        [JsonPropertyName("entitlements")]
        public EffectiveEntitlements Entitlements { get; set; } = new EffectiveEntitlements();

        /// <summary>
        /// Tenant the session acts in, with the caller's role.
        /// </summary>
        [JsonPropertyName("tenant")]
        public TenantDto Tenant { get; set; } = new TenantDto();

        /// <summary>
        /// The caller's effective permissions in the tenant, sorted. Never null.
        /// </summary>
        [JsonPropertyName("permissions")]
        public List<string> Permissions { get; set; } = new List<string>();

        #endregion
    }
}
