namespace MuxCloud.Server.Http
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using WatsonWebserver.Core;

    /// <summary>
    /// Reads the list convention (<c>pageNumber</c>, <c>pageSize</c>, <c>sortBy</c>, <c>sortDir</c>, <c>fromUtc</c>,
    /// <c>toUtc</c>) and typed filter values from the query string. Invalid values answer 400 with the field named;
    /// <c>pageSize</c> is clamped to 1 through 1000 rather than rejected.
    /// Thread safety: stateless.
    /// </summary>
    public static class ListQueryParser
    {
        #region Public-Methods

        /// <summary>
        /// Parse the list convention for a resource.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="sort">The resource's sort allow-list.</param>
        /// <returns>Query.</returns>
        /// <exception cref="ArgumentNullException">ctx or sort is null.</exception>
        /// <exception cref="InvalidInputException">A value is malformed, sortBy is not allowed, or toUtc is not after fromUtc.</exception>
        public static ListQuery Parse(HttpContextBase ctx, ListSort sort)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            ArgumentNullException.ThrowIfNull(sort);
            ListQuery query = new ListQuery();
            int? number = Int(ctx, "pageNumber");
            if (number.HasValue) query.PageNumber = number.Value;
            int? size = Int(ctx, "pageSize");
            if (size.HasValue) query.PageSize = size.Value;
            string? sortBy = Api.Query(ctx, "sortBy");
            if (sortBy != null)
            {
                if (!sort.Allows(sortBy))
                {
                    throw InvalidInputException.ForField("sortBy", "UnsupportedSort", "sortBy must be one of " + String.Join(", ", sort.Fields) + ".", new Dictionary<string, string> { { "allowed", String.Join(",", sort.Fields) } });
                }

                query.SortBy = sortBy;
            }

            string? direction = Api.Query(ctx, "sortDir");
            if (direction != null)
            {
                if (direction.Equals("asc", StringComparison.OrdinalIgnoreCase)) query.SortDirection = SortDirectionEnum.Ascending;
                else if (direction.Equals("desc", StringComparison.OrdinalIgnoreCase)) query.SortDirection = SortDirectionEnum.Descending;
                else throw InvalidInputException.ForField("sortDir", "Invalid", "sortDir must be asc or desc.");
            }

            query.FromUtc = Api.QueryUtc(ctx, "fromUtc");
            query.ToUtc = Api.QueryUtc(ctx, "toUtc");
            if (query.FromUtc.HasValue && query.ToUtc.HasValue && query.ToUtc.Value <= query.FromUtc.Value)
            {
                throw InvalidInputException.ForField("toUtc", "Invalid", "toUtc must be after fromUtc.");
            }

            return query;
        }

        /// <summary>
        /// An integer query value.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="name">Name.</param>
        /// <returns>Value, or null when absent.</returns>
        /// <exception cref="InvalidInputException">Present but not an integer.</exception>
        public static int? Int(HttpContextBase ctx, string name)
        {
            string? value = Api.Query(ctx, name);
            if (value == null) return null;
            if (!Int32.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)) throw InvalidInputException.ForField(name, "Invalid", name + " must be an integer.");
            return parsed;
        }

        /// <summary>
        /// A number query value.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="name">Name.</param>
        /// <returns>Value, or null when absent.</returns>
        /// <exception cref="InvalidInputException">Present but not a finite number.</exception>
        public static double? Double(HttpContextBase ctx, string name)
        {
            string? value = Api.Query(ctx, name);
            if (value == null) return null;
            if (!System.Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) || !System.Double.IsFinite(parsed)) throw InvalidInputException.ForField(name, "Invalid", name + " must be a number.");
            return parsed;
        }

        /// <summary>
        /// A boolean query value.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="name">Name.</param>
        /// <returns>Value, or null when absent.</returns>
        /// <exception cref="InvalidInputException">Present but not true or false.</exception>
        public static bool? Bool(HttpContextBase ctx, string name)
        {
            string? value = Api.Query(ctx, name);
            if (value == null) return null;
            if (!Boolean.TryParse(value, out bool parsed)) throw InvalidInputException.ForField(name, "Invalid", name + " must be true or false.");
            return parsed;
        }

        #endregion
    }
}
