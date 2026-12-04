namespace MuxCloud.Core.Requests
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// POST /v3.0/api/tenants/{id}/transfer: make another member the owner.
    /// </summary>
    public class TenantTransferRequest
    {
        #region Public-Members

        /// <summary>
        /// The member who becomes owner.
        /// </summary>
        [JsonPropertyName("userId")]
        public string? UserId { get; set; } = null;

        #endregion
    }
}
