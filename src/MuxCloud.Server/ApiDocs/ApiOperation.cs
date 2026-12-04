namespace MuxCloud.Server.ApiDocs
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Core.Database;

    /// <summary>
    /// What one REST operation takes and returns, for the OpenAPI document: the request body type, the success status
    /// and body type, whether the body is a page, the route's sort allow-list, and its extra query filters.
    /// Thread safety: immutable after construction.
    /// </summary>
    public class ApiOperation
    {
        #region Public-Members

        /// <summary>
        /// Request body type, or null for none.
        /// </summary>
        public Type? Body { get; set; } = null;

        /// <summary>
        /// Whether the body is a free-form JSON object (the settings update), rather than <see cref="Body"/>.
        /// </summary>
        public bool FreeFormBody { get; set; } = false;

        /// <summary>
        /// Success status code. Default 200; 201 for creates, 202 for accepted work, 204 for no content.
        /// </summary>
        public int Status
        {
            get { return _Status; }
            set { _Status = Math.Clamp(value, 200, 299); }
        }

        /// <summary>
        /// Success body type (the item type when <see cref="Page"/> is set), or null for none.
        /// </summary>
        public Type? Response { get; set; } = null;

        /// <summary>
        /// Whether the success body is an array of <see cref="Response"/>.
        /// </summary>
        public bool Array { get; set; } = false;

        /// <summary>
        /// Whether the success body is a page of <see cref="Response"/> and the route takes the list parameters.
        /// </summary>
        public bool Page { get; set; } = false;

        /// <summary>
        /// The list sort allow-list, for the sortBy enumeration, or null when the route is not a list.
        /// </summary>
        public ListSort? Sort { get; set; } = null;

        /// <summary>
        /// Whether the route reads fromUtc and toUtc without being a list (filtered deletes and summaries).
        /// </summary>
        public bool TimeRange { get; set; } = false;

        /// <summary>
        /// Extra query parameters. Never null.
        /// </summary>
        public List<ApiFilter> Filters
        {
            get { return _Filters; }
            set { _Filters = value ?? new List<ApiFilter>(); }
        }

        /// <summary>
        /// Another success answer the route can give (202 MfaRequired at sign in), or 0 for none.
        /// </summary>
        public int AlternateStatus { get; set; } = 0;

        /// <summary>
        /// Body of <see cref="AlternateStatus"/>, or null.
        /// </summary>
        public Type? AlternateResponse { get; set; } = null;

        #endregion

        #region Private-Members

        private int _Status = 200;
        private List<ApiFilter> _Filters = new List<ApiFilter>();

        #endregion
    }
}
