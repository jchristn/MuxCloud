namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// 400 body of PUT /v3.0/api/admin/settings: the standard error body plus per-field errors. When the shared error
    /// contract gains its own per-field errors list, this becomes that contract.
    /// </summary>
    public class SettingsErrorResponse
    {
        #region Public-Members

        /// <summary>
        /// Stable error code, ValidationFailed.
        /// </summary>
        [JsonPropertyName("error")]
        public string Error { get; set; } = "ValidationFailed";

        /// <summary>
        /// Human-readable message.
        /// </summary>
        [JsonPropertyName("message")]
        public string Message { get; set; } = String.Empty;

        /// <summary>
        /// Per-field errors, keyed by setting path. Never null.
        /// </summary>
        [JsonPropertyName("errors")]
        public List<SettingsFieldError> Errors
        {
            get { return _Errors; }
            set { _Errors = value ?? new List<SettingsFieldError>(); }
        }

        #endregion

        #region Private-Members

        private List<SettingsFieldError> _Errors = new List<SettingsFieldError>();

        #endregion
    }
}
