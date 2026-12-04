namespace MuxCloud.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using MuxCloud.Core.Enums;

    /// <summary>
    /// Metadata for one runtime setting, as returned by GET /v3.0/api/admin/settings/fields and in the fields list of
    /// GET /v3.0/api/admin/settings.
    /// </summary>
    public class SettingsFieldInfo
    {
        #region Public-Members

        /// <summary>
        /// camelCase path, for example auth.accessTokenMinutes. Never null.
        /// </summary>
        [JsonPropertyName("path")]
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? String.Empty; }
        }

        /// <summary>
        /// Top-level section, for example auth. Never null.
        /// </summary>
        [JsonPropertyName("section")]
        public string Section
        {
            get { return _Section; }
            set { _Section = value ?? String.Empty; }
        }

        /// <summary>
        /// Value type.
        /// </summary>
        [JsonPropertyName("type")]
        public SettingsFieldTypeEnum Type { get; set; } = SettingsFieldTypeEnum.String;

        /// <summary>
        /// When a saved change takes effect: live or restart.
        /// </summary>
        [JsonPropertyName("applyMode")]
        public SettingsApplyModeEnum ApplyMode { get; set; } = SettingsApplyModeEnum.Restart;

        /// <summary>
        /// Whether the value is secret (never returned; shown as "(set)" or "(not set)").
        /// </summary>
        [JsonPropertyName("secret")]
        public bool Secret { get; set; } = false;

        /// <summary>
        /// Smallest allowed integer, or null.
        /// </summary>
        [JsonPropertyName("minimum")]
        public long? Minimum { get; set; } = null;

        /// <summary>
        /// Largest allowed integer, or null.
        /// </summary>
        [JsonPropertyName("maximum")]
        public long? Maximum { get; set; } = null;

        /// <summary>
        /// Default value, or null for secrets.
        /// </summary>
        [JsonPropertyName("default")]
        public object? Default { get; set; } = null;

        /// <summary>
        /// Allowed values for enums; empty otherwise. Never null.
        /// </summary>
        [JsonPropertyName("allowedValues")]
        public List<string> AllowedValues
        {
            get { return _AllowedValues; }
            set { _AllowedValues = value ?? new List<string>(); }
        }

        /// <summary>
        /// Format of strings and string lists.
        /// </summary>
        [JsonPropertyName("format")]
        public SettingsTextFormatEnum Format { get; set; } = SettingsTextFormatEnum.Any;

        /// <summary>
        /// Environment variable that can override the field, or null.
        /// </summary>
        [JsonPropertyName("environmentVariable")]
        public string? EnvironmentVariable { get; set; } = null;

        /// <summary>
        /// Whether an environment variable currently sets the field (it is then read only).
        /// </summary>
        [JsonPropertyName("environmentOverridden")]
        public bool EnvironmentOverridden { get; set; } = false;

        /// <summary>
        /// Whether a saved change to this restart-mode field waits for a restart.
        /// </summary>
        [JsonPropertyName("pendingRestart")]
        public bool PendingRestart { get; set; } = false;

        /// <summary>
        /// Short English description. Clients show their own localized label keyed by <see cref="Path"/>. Never null.
        /// </summary>
        [JsonPropertyName("description")]
        public string Description
        {
            get { return _Description; }
            set { _Description = value ?? String.Empty; }
        }

        #endregion

        #region Private-Members

        private string _Path = String.Empty;
        private string _Section = String.Empty;
        private List<string> _AllowedValues = new List<string>();
        private string _Description = String.Empty;

        #endregion
    }
}
