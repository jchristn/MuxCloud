namespace MuxCloud.Core.Settings
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A problem with one setting in a settings update, keyed by the setting's path.
    /// </summary>
    public class SettingsFieldError
    {
        #region Public-Members

        /// <summary>
        /// Setting path, for example auth.accessTokenMinutes. Never null.
        /// </summary>
        [JsonPropertyName("field")]
        public string Field
        {
            get { return _Field; }
            set { _Field = value ?? String.Empty; }
        }

        /// <summary>
        /// Stable error code: UnknownSetting, InvalidType, OutOfRange, InvalidValue, Required, or EnvironmentOverridden.
        /// Never null.
        /// </summary>
        [JsonPropertyName("code")]
        public string Code
        {
            get { return _Code; }
            set { _Code = value ?? String.Empty; }
        }

        /// <summary>
        /// Human-readable message in English. Never null.
        /// </summary>
        [JsonPropertyName("message")]
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? String.Empty; }
        }

        #endregion

        #region Private-Members

        private string _Field = String.Empty;
        private string _Code = String.Empty;
        private string _Message = String.Empty;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate an empty error (for deserialization).
        /// </summary>
        public SettingsFieldError()
        {
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="field">Setting path.</param>
        /// <param name="code">Stable error code.</param>
        /// <param name="message">Message.</param>
        public SettingsFieldError(string field, string code, string message)
        {
            Field = field;
            Code = code;
            Message = message;
        }

        #endregion
    }
}
