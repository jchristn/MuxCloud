namespace MuxCloud.Core.Services
{
    using System;

    /// <summary>
    /// A cached active flag, held by <see cref="ActiveStatusCache"/>.
    /// </summary>
    public class StatusCacheEntry
    {
        #region Public-Members

        /// <summary>
        /// Whether the record exists and is active.
        /// </summary>
        public bool Active { get; set; } = false;

        /// <summary>
        /// When the entry stops being used, UTC.
        /// </summary>
        public DateTime ExpiresUtc { get; set; } = DateTime.UtcNow;

        #endregion
    }
}
