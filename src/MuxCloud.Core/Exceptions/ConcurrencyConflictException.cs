namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// A guarded statement in a transaction affected fewer rows than it required, so the transaction was rolled back. The
    /// usual cause is a concurrent change to the same row (a compare-and-set lost its race) or a row that no longer exists.
    /// </summary>
    public class ConcurrencyConflictException : Exception
    {
        #region Public-Members

        /// <summary>
        /// Zero-based position of the guarded statement in the transaction.
        /// </summary>
        public int StatementIndex { get; }

        /// <summary>
        /// Rows the statement required. Minimum 0.
        /// </summary>
        public int RequiredRows { get; }

        /// <summary>
        /// Rows the statement affected.
        /// </summary>
        public int AffectedRows { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="statementIndex">Zero-based position of the guarded statement.</param>
        /// <param name="requiredRows">Rows required.</param>
        /// <param name="affectedRows">Rows affected.</param>
        public ConcurrencyConflictException(int statementIndex, int requiredRows, int affectedRows)
            : base("Statement " + statementIndex + " of the transaction affected " + affectedRows + " row(s) but required at least " + requiredRows + "; the transaction was rolled back.")
        {
            StatementIndex = statementIndex;
            RequiredRows = Math.Max(0, requiredRows);
            AffectedRows = affectedRows;
        }

        #endregion
    }
}
