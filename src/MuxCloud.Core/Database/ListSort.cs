namespace MuxCloud.Core.Database
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Core.Database.Implementations;
    using MuxCloud.Core.Models;

    /// <summary>
    /// One resource's sort allow-list: the API field names a caller may pass as <c>sortBy</c>, the column each maps
    /// to, the default order, and the column <c>fromUtc</c> and <c>toUtc</c> filter on.
    /// Thread safety: immutable; safe to share.
    /// </summary>
    public class ListSort
    {
        #region Public-Members

        /// <summary>
        /// Allowed API sort fields, in documentation order. Never null.
        /// </summary>
        public IReadOnlyList<string> Fields
        {
            get { return _Order; }
        }

        /// <summary>
        /// Default sort field.
        /// </summary>
        public string DefaultField { get; }

        /// <summary>
        /// Default direction.
        /// </summary>
        public SortDirectionEnum DefaultDirection { get; }

        /// <summary>
        /// Column filtered by <see cref="ListQuery.FromUtc"/> and <see cref="ListQuery.ToUtc"/>.
        /// </summary>
        public string TimeColumn { get; }

        /// <summary>
        /// Column that breaks ties, id unless the query joins tables. Never null.
        /// </summary>
        public string IdColumn { get; }

        #endregion

        #region Private-Members

        private readonly Dictionary<string, string> _Columns;
        private readonly List<string> _Order;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="columns">API field name to SQL column (or expression). Must contain <paramref name="defaultField"/>.</param>
        /// <param name="defaultField">Default sort field.</param>
        /// <param name="defaultDirection">Default direction.</param>
        /// <param name="timeColumn">Column for the time range.</param>
        /// <exception cref="ArgumentNullException">columns, defaultField, or timeColumn is null.</exception>
        /// <exception cref="ArgumentException">defaultField is not one of the columns.</exception>
        public ListSort(IReadOnlyDictionary<string, string> columns, string defaultField, SortDirectionEnum defaultDirection, string timeColumn)
            : this(columns, defaultField, defaultDirection, timeColumn, "id")
        {
        }

        /// <summary>
        /// Instantiate with a qualified tie-break column, for queries that join tables.
        /// </summary>
        /// <param name="columns">API field name to SQL column (or expression). Must contain <paramref name="defaultField"/>.</param>
        /// <param name="defaultField">Default sort field.</param>
        /// <param name="defaultDirection">Default direction.</param>
        /// <param name="timeColumn">Column for the time range.</param>
        /// <param name="idColumn">Tie-break column, for example m.id.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">defaultField is not one of the columns.</exception>
        public ListSort(IReadOnlyDictionary<string, string> columns, string defaultField, SortDirectionEnum defaultDirection, string timeColumn, string idColumn)
        {
            ArgumentNullException.ThrowIfNull(idColumn);
            IdColumn = idColumn;
            ArgumentNullException.ThrowIfNull(columns);
            ArgumentNullException.ThrowIfNull(defaultField);
            ArgumentNullException.ThrowIfNull(timeColumn);
            _Columns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _Order = new List<string>();
            foreach (KeyValuePair<string, string> pair in columns)
            {
                _Columns[pair.Key] = pair.Value;
                _Order.Add(pair.Key);
            }

            if (!_Columns.ContainsKey(defaultField)) throw new ArgumentException("The default sort field " + defaultField + " is not in the allow-list.", nameof(defaultField));
            DefaultField = defaultField;
            DefaultDirection = defaultDirection;
            TimeColumn = timeColumn;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether a field is in the allow-list (case-insensitive).
        /// </summary>
        /// <param name="field">Field.</param>
        /// <returns>True when allowed.</returns>
        public bool Allows(string? field)
        {
            return !String.IsNullOrEmpty(field) && _Columns.ContainsKey(field);
        }

        /// <summary>
        /// The column for a field, or the default field's column when the field is null or not allowed.
        /// </summary>
        /// <param name="field">Field, or null.</param>
        /// <returns>Column or expression.</returns>
        public string Column(string? field)
        {
            return Allows(field) ? _Columns[field!] : _Columns[DefaultField];
        }

        /// <summary>
        /// The ORDER BY expression (without the keywords) for a query. Nulls sort last in both directions on every
        /// engine, and <c>id</c> breaks ties in the same direction so paging is stable.
        /// </summary>
        /// <param name="query">Query.</param>
        /// <returns>Expression.</returns>
        /// <exception cref="ArgumentNullException">query is null.</exception>
        public string OrderBy(ListQuery query)
        {
            ArgumentNullException.ThrowIfNull(query);
            string direction = Direction(query);
            string column = Column(query.SortBy);
            if (column == IdColumn) return IdColumn + " " + direction;
            return "CASE WHEN " + column + " IS NULL THEN 1 ELSE 0 END ASC, " + column + " " + direction + ", " + IdColumn + " " + direction;
        }

        /// <summary>
        /// The SQL direction keyword for a query.
        /// </summary>
        /// <param name="query">Query.</param>
        /// <returns>ASC or DESC.</returns>
        /// <exception cref="ArgumentNullException">query is null.</exception>
        public string Direction(ListQuery query)
        {
            ArgumentNullException.ThrowIfNull(query);
            return (query.SortDirection ?? DefaultDirection) == SortDirectionEnum.Ascending ? "ASC" : "DESC";
        }

        /// <summary>
        /// Add the query's time range to a WHERE builder.
        /// </summary>
        /// <param name="where">Builder.</param>
        /// <param name="query">Query.</param>
        /// <exception cref="ArgumentNullException">where or query is null.</exception>
        public void AddTimeRange(WhereBuilder where, ListQuery query)
        {
            ArgumentNullException.ThrowIfNull(where);
            ArgumentNullException.ThrowIfNull(query);
            if (query.FromUtc.HasValue) where.Add(TimeColumn + " >= @list_from", "list_from", query.FromUtc.Value);
            if (query.ToUtc.HasValue) where.Add(TimeColumn + " < @list_to", "list_to", query.ToUtc.Value);
        }

        #endregion
    }
}
