namespace MuxCloud.Core.Responses
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// The 2.x error shape <c>{ "error", "message" }</c>. Used only for the 426 answer to <c>/v1.0</c> requests, so
    /// 2.x clients show a readable upgrade message (decision D27). Every other error uses <see cref="ErrorResponse"/>.
    /// </summary>
    public class LegacyErrorResponse
    {
        #region Public-Members

        /// <summary>
        /// Stable error code. Never null.
        /// </summary>
        [JsonPropertyName("error")]
        public string Error
        {
            get { return _Error; }
            set { _Error = value ?? String.Empty; }
        }

        /// <summary>
        /// Message. Never null.
        /// </summary>
        [JsonPropertyName("message")]
        public string Message
        {
            get { return _Message; }
            set { _Message = value ?? String.Empty; }
        }

        #endregion

        #region Private-Members

        private string _Error = String.Empty;
        private string _Message = String.Empty;

        #endregion
    }
}
