namespace MuxCloud.Core.Database
{
    using System;

    /// <summary>
    /// One statement of a <see cref="SchemaMigration"/>, with an optional guard query. A guarded step is skipped when its
    /// guard returns a number above zero, which lets an engine without transactional DDL (Mysql) rerun a migration that
    /// stopped half way: the columns and indexes it already created are detected and skipped.
    /// Thread safety: immutable.
    /// </summary>
    public class MigrationStep
    {
        #region Public-Members

        /// <summary>
        /// Statement to run.
        /// </summary>
        public string Sql { get; }

        /// <summary>
        /// Query returning one number; the step is skipped when it is above zero. Null runs the step unconditionally.
        /// </summary>
        public string? SkipWhen { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="sql">Statement.</param>
        /// <param name="skipWhen">Guard query, or null.</param>
        /// <exception cref="ArgumentException">sql is blank.</exception>
        public MigrationStep(string sql, string? skipWhen = null)
        {
            if (String.IsNullOrWhiteSpace(sql)) throw new ArgumentException("A migration statement is required.", nameof(sql));
            Sql = sql;
            SkipWhen = String.IsNullOrWhiteSpace(skipWhen) ? null : skipWhen;
        }

        #endregion
    }
}
