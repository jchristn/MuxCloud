namespace MuxCloud.Core.Models
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One invalid field in a request, listed in <c>ErrorResponse.errors</c>.
    /// </summary>
    public class FieldError
    {
        #region Public-Members

        /// <summary>
        /// Field name in its JSON or query-string spelling. Never null.
        /// </summary>
        [JsonPropertyName("field")]
        public string Field
        {
            get { return _Field; }
            set { _Field = value ?? String.Empty; }
        }

        /// <summary>
        /// Stable detail code clients may localize, for example Required or TooLong. Never null.
        /// </summary>
        [JsonPropertyName("code")]
        public string Code
        {
            get { return _Code; }
            set { _Code = value ?? String.Empty; }
        }

        /// <summary>
        /// English message. Never null.
        /// </summary>
        [JsonPropertyName("message")]
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? String.Empty; }
        }

        /// <summary>
        /// Interpolation values for the localized text, or null.
        /// </summary>
        [JsonPropertyName("args")]
        public IReadOnlyDictionary<string, string>? Args { get; set; } = null;

        #endregion

        #region Private-Members

        private string _Field = String.Empty;
        private string _Code = String.Empty;
        private string _Message = String.Empty;

        #endregion
    }
}
