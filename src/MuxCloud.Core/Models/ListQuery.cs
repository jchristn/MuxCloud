namespace MuxCloud.Core.Models
{
    using System;

    /// <summary>
    /// The list convention every list route accepts: paging (<c>pageNumber</c>, <c>pageSize</c>), sorting
    /// (<c>sortBy</c> from the resource's allow-list, <c>sortDir</c>), and a creation-time range (<c>fromUtc</c>
    /// inclusive, <c>toUtc</c> exclusive). Typed domain filters travel beside it in a per-resource filter.
    /// </summary>
    public class ListQuery : PageRequest
    {
        #region Public-Members

        /// <summary>
        /// Sort field from the resource's allow-list, or null for the resource's default order.
        /// </summary>
        public string? SortBy { get; set; } = null;

        /// <summary>
        /// Sort direction, or null for the resource's default direction.
        /// </summary>
        public SortDirectionEnum? SortDirection { get; set; } = null;

        /// <summary>
        /// Inclusive lower bound on the resource's time column, or null.
        /// </summary>
        public DateTime? FromUtc { get; set; } = null;

        /// <summary>
        /// Exclusive upper bound on the resource's time column, or null.
        /// </summary>
        public DateTime? ToUtc { get; set; } = null;

        #endregion
    }
}
