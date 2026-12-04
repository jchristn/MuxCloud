namespace MuxCloud.Server.Handlers
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using MuxCloud.Core.Responses;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Response of GET and PUT /v3.0/api/admin/settings.
    /// </summary>
    public class AdminSettingsResponse
    {
        #region Public-Members

        /// <summary>
        /// Saved settings with secrets replaced by "(set)" or "(not set)". A restart-mode field changed since the server
        /// started shows the saved value and has pendingRestart set in <see cref="Fields"/>.
        /// </summary>
        [JsonPropertyName("settings")]
        public MuxCloudSettings Settings { get; set; } = new MuxCloudSettings();

        /// <summary>
        /// Setting paths overridden by environment variables (read only).
        /// </summary>
        [JsonPropertyName("environmentOverrides")]
        public List<string> EnvironmentOverrides { get; set; } = new List<string>();

        /// <summary>
        /// Metadata for every field, in display order.
        /// </summary>
        [JsonPropertyName("fields")]
        public List<SettingsFieldInfo> Fields { get; set; } = new List<SettingsFieldInfo>();

        /// <summary>
        /// Paths of saved changes that take effect after a restart.
        /// </summary>
        [JsonPropertyName("pendingRestart")]
        public List<string> PendingRestart { get; set; } = new List<string>();

        /// <summary>
        /// Whether the settings file can be written. When false, PUT answers 409 SettingsNotWritable.
        /// </summary>
        [JsonPropertyName("writable")]
        public bool Writable { get; set; } = false;

        /// <summary>
        /// Whether POST /v3.0/api/admin/restart is available (the host can restart the server).
        /// </summary>
        [JsonPropertyName("restartAvailable")]
        public bool RestartAvailable { get; set; } = false;

        /// <summary>
        /// Paths changed by this update (PUT only; empty on GET).
        /// </summary>
        [JsonPropertyName("changed")]
        public List<string> Changed { get; set; } = new List<string>();

        #endregion
    }
}
