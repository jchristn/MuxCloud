namespace MuxCloud.Core.Database
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Core.Models;

    /// <summary>
    /// The sort allow-list of every list route. REST_API.md documents the same fields per route.
    /// Thread safety: immutable; safe to share.
    /// </summary>
    public static class ListSorts
    {
        #region Public-Members

        /// <summary>
        /// Placeholder column for the machine <c>online</c> sort; machine queries replace it with an expression over the
        /// live connection set.
        /// </summary>
        public const string OnlineExpression = "{online}";

        /// <summary>
        /// Machines (user and admin lists). Default: online first, then most recently seen.
        /// </summary>
        public static readonly ListSort Machines = new ListSort(new Dictionary<string, string>
        {
            { "online", OnlineExpression },
            { "name", "LOWER(name)" },
            { "hostname", "LOWER(hostname)" },
            { "lastSeenUtc", "last_seen_utc" },
            { "createdUtc", "created_utc" }
        }, "online", SortDirectionEnum.Descending, "created_utc");

        /// <summary>
        /// Users (admin list). Default: newest first.
        /// </summary>
        public static readonly ListSort Users = new ListSort(new Dictionary<string, string>
        {
            { "createdUtc", "created_utc" },
            { "email", "email_normalized" },
            { "lastLoginUtc", "last_login_utc" }
        }, "createdUtc", SortDirectionEnum.Descending, "created_utc");

        /// <summary>
        /// Push devices. Default: newest first.
        /// </summary>
        public static readonly ListSort Devices = new ListSort(new Dictionary<string, string>
        {
            { "createdUtc", "created_utc" },
            { "name", "LOWER(name)" },
            { "platform", "platform" }
        }, "createdUtc", SortDirectionEnum.Descending, "created_utc");

        /// <summary>
        /// Plans. Default: cheapest first.
        /// </summary>
        public static readonly ListSort Plans = new ListSort(new Dictionary<string, string>
        {
            { "priceCents", "price_cents" },
            { "code", "code" },
            { "name", "LOWER(name)" },
            { "createdUtc", "created_utc" }
        }, "priceCents", SortDirectionEnum.Ascending, "created_utc");

        /// <summary>
        /// Entitlement overrides. Default: oldest first.
        /// </summary>
        public static readonly ListSort Overrides = new ListSort(new Dictionary<string, string>
        {
            { "createdUtc", "created_utc" },
            { "featureKey", "feature_key" },
            { "expiresUtc", "expires_utc" }
        }, "createdUtc", SortDirectionEnum.Ascending, "created_utc");

        /// <summary>
        /// Account sessions. Default: newest first.
        /// </summary>
        public static readonly ListSort Sessions = new ListSort(new Dictionary<string, string>
        {
            { "createdUtc", "created_utc" },
            { "lastUsedUtc", "last_used_utc" }
        }, "createdUtc", SortDirectionEnum.Descending, "created_utc");

        /// <summary>
        /// Machine connection history. Default: most recent first.
        /// </summary>
        public static readonly ListSort Connections = new ListSort(new Dictionary<string, string>
        {
            { "connectedUtc", "connected_utc" },
            { "disconnectedUtc", "disconnected_utc" }
        }, "connectedUtc", SortDirectionEnum.Descending, "connected_utc");

        /// <summary>
        /// Audit records. Default: newest first.
        /// </summary>
        public static readonly ListSort Audit = new ListSort(new Dictionary<string, string>
        {
            { "createdUtc", "created_utc" },
            { "eventType", "event_type" },
            { "result", "result" },
            { "sourceIp", "source_ip" }
        }, "createdUtc", SortDirectionEnum.Descending, "created_utc");

        /// <summary>
        /// Request history. Default: newest first.
        /// </summary>
        public static readonly ListSort RequestHistory = new ListSort(new Dictionary<string, string>
        {
            { "createdUtc", "created_utc" },
            { "durationMs", "duration_ms" },
            { "statusCode", "status_code" },
            { "path", "path" }
        }, "createdUtc", SortDirectionEnum.Descending, "created_utc");

        #endregion
    }
}
