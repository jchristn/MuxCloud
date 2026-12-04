namespace Test.Shared
{
    using System;
    using System.Collections.Generic;
    using System.Data.Common;
    using System.Linq;
    using MuxCloud.Core.Database;

    /// <summary>
    /// Wraps an engine's dialect and offers only the migrations up to a version, so a test can build a database as an
    /// older release left it and then upgrade it.
    /// </summary>
    public class TruncatedDialect : SqlDialect
    {
        #region Public-Members

        /// <inheritdoc />
        public override DatabaseTypeEnum Type
        {
            get { return _Inner.Type; }
        }

        /// <inheritdoc />
        public override bool SerializeWrites
        {
            get { return _Inner.SerializeWrites; }
        }

        /// <inheritdoc />
        public override bool TransactionalDdl
        {
            get { return _Inner.TransactionalDdl; }
        }

        #endregion

        #region Private-Members

        private readonly SqlDialect _Inner;
        private readonly int _MaxVersion;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="inner">Real dialect.</param>
        /// <param name="maxVersion">Highest migration version offered.</param>
        /// <exception cref="ArgumentNullException">inner is null.</exception>
        public TruncatedDialect(SqlDialect inner, int maxVersion)
        {
            ArgumentNullException.ThrowIfNull(inner);
            _Inner = inner;
            _MaxVersion = maxVersion;
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override DbConnection CreateConnection()
        {
            return _Inner.CreateConnection();
        }

        /// <inheritdoc />
        public override string Page(string orderedQuery)
        {
            return _Inner.Page(orderedQuery);
        }

        /// <inheritdoc />
        public override string TimeBucket(string column, string fromParameter, string secondsParameter)
        {
            return _Inner.TimeBucket(column, fromParameter, secondsParameter);
        }

        /// <inheritdoc />
        public override string CreateMigrationsTable()
        {
            return _Inner.CreateMigrationsTable();
        }

        /// <inheritdoc />
        public override IReadOnlyList<SchemaMigration> Migrations()
        {
            return _Inner.Migrations().Where(m => m.Version <= _MaxVersion).ToList();
        }

        /// <inheritdoc />
        public override IReadOnlyList<string> ConnectionPragmas()
        {
            return _Inner.ConnectionPragmas();
        }

        #endregion
    }
}
