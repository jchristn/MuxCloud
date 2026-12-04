namespace MuxCloud.Core.Models
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Counts over all of a caller's machines, independent of paging (GET /v3.0/api/machines/summary).
    /// </summary>
    public class MachineSummary
    {
        #region Public-Members

        /// <summary>
        /// Machines that are not revoked.
        /// </summary>
        [JsonPropertyName("total")]
        public long Total { get; set; } = 0;

        /// <summary>
        /// Machines that are not revoked and have a live tunnel.
        /// </summary>
        [JsonPropertyName("online")]
        public long Online { get; set; } = 0;

        /// <summary>
        /// Machines that are not revoked and have no live tunnel.
        /// </summary>
        [JsonPropertyName("offline")]
        public long Offline { get; set; } = 0;

        /// <summary>
        /// Revoked machines.
        /// </summary>
        [JsonPropertyName("revoked")]
        public long Revoked { get; set; } = 0;

        /// <summary>
        /// Runs in progress across online machines, as last reported.
        /// </summary>
        [JsonPropertyName("activeRuns")]
        public long ActiveRuns { get; set; } = 0;

        /// <summary>
        /// Tool calls awaiting approval across online machines, as last reported.
        /// </summary>
        [JsonPropertyName("awaitingApproval")]
        public long AwaitingApproval { get; set; } = 0;

        #endregion
    }
}
