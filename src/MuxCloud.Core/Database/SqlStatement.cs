namespace MuxCloud.Core.Database
{
    using System;

    /// <summary>
    /// One statement and its parameters, for transactional batches. A statement may carry a row guard: when it affects
    /// fewer rows than <see cref="RequireRows"/>, <see cref="DatabaseExecutor.ExecuteTransactionAsync"/> rolls the whole
    /// transaction back and throws <see cref="MuxCloud.Core.Exceptions.ConcurrencyConflictException"/>.
    /// Thread safety: immutable.
    /// </summary>
    public class SqlStatement
    {
        #region Public-Members

        /// <summary>
        /// SQL with @name parameters.
        /// </summary>
        public string Sql { get; }

        /// <summary>
        /// Parameters, or null.
        /// </summary>
        public SqlParameters? Parameters { get; }

        /// <summary>
        /// Minimum rows the statement must affect, or null for no guard. Minimum 0 when set.
        /// </summary>
        public int? RequireRows { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate an unguarded statement.
        /// </summary>
        /// <param name="sql">SQL.</param>
        /// <param name="parameters">Parameters, or null.</param>
        /// <exception cref="ArgumentException">sql is blank.</exception>
        public SqlStatement(string sql, SqlParameters? parameters)
            : this(sql, parameters, null)
        {
        }

        /// <summary>
        /// Instantiate, optionally guarded.
        /// </summary>
        /// <param name="sql">SQL.</param>
        /// <param name="parameters">Parameters, or null.</param>
        /// <param name="requireRows">Minimum rows affected, or null for no guard. Negative values become 0.</param>
        /// <exception cref="ArgumentException">sql is blank.</exception>
        public SqlStatement(string sql, SqlParameters? parameters, int? requireRows)
        {
            if (String.IsNullOrWhiteSpace(sql)) throw new ArgumentException("A SQL statement is required.", nameof(sql));
            Sql = sql;
            Parameters = parameters;
            RequireRows = requireRows.HasValue ? Math.Max(0, requireRows.Value) : null;
        }

        #endregion
    }
}
