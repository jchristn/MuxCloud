namespace Test.Shared
{
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;

    /// <summary>
    /// A driver that applies only the migrations its dialect offers (see <see cref="TruncatedDialect"/>) and skips engine
    /// setup, for upgrade tests.
    /// </summary>
    public class PartialMigrationDriver : DatabaseDriverBase
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="dialect">Dialect.</param>
        public PartialMigrationDriver(SqlDialect dialect) : base(dialect)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override Task InitializeAsync(CancellationToken token = default)
        {
            return ApplyMigrationsAsync(token);
        }

        #endregion
    }
}
