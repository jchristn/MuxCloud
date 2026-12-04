namespace MuxCloud.Core.Database
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One versioned schema change, applied once and recorded in schema_migrations.
    /// Thread safety: immutable.
    /// </summary>
    public class SchemaMigration
    {
        #region Public-Members

        /// <summary>
        /// Version, starting at 1 and increasing by one.
        /// </summary>
        public int Version { get; }

        /// <summary>
        /// What the migration does.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Steps, run in order inside one transaction where the engine supports transactional DDL.
        /// </summary>
        public IReadOnlyList<MigrationStep> Steps { get; }

        /// <summary>
        /// The SQL of every step, in order.
        /// </summary>
        public IReadOnlyList<string> Statements
        {
            get
            {
                List<string> statements = new List<string>();
                foreach (MigrationStep step in Steps) statements.Add(step.Sql);
                return statements;
            }
        }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate from unguarded statements.
        /// </summary>
        /// <param name="version">Version, minimum 1.</param>
        /// <param name="description">Description.</param>
        /// <param name="statements">Statements.</param>
        /// <exception cref="ArgumentOutOfRangeException">version is below 1.</exception>
        /// <exception cref="ArgumentNullException">statements is null.</exception>
        public SchemaMigration(int version, string description, IReadOnlyList<string> statements)
            : this(version, description, ToSteps(statements))
        {
        }

        /// <summary>
        /// Instantiate from steps, some of which may be guarded.
        /// </summary>
        /// <param name="version">Version, minimum 1.</param>
        /// <param name="description">Description.</param>
        /// <param name="steps">Steps.</param>
        /// <exception cref="ArgumentOutOfRangeException">version is below 1.</exception>
        /// <exception cref="ArgumentNullException">steps is null.</exception>
        public SchemaMigration(int version, string description, IReadOnlyList<MigrationStep> steps)
        {
            if (version < 1) throw new ArgumentOutOfRangeException(nameof(version), "Migration versions start at 1.");
            ArgumentNullException.ThrowIfNull(steps);
            Version = version;
            Description = description ?? String.Empty;
            Steps = steps;
        }

        #endregion

        #region Private-Methods

        private static IReadOnlyList<MigrationStep> ToSteps(IReadOnlyList<string> statements)
        {
            ArgumentNullException.ThrowIfNull(statements);
            List<MigrationStep> steps = new List<MigrationStep>();
            foreach (string sql in statements) steps.Add(new MigrationStep(sql));
            return steps;
        }

        #endregion
    }
}
