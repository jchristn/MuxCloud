namespace MuxCloud.Core.Models
{
    using System;

    /// <summary>
    /// A feature key added after plans already exist, and the migration that introduced it. At startup the seeder adds the
    /// key to every plan that has not been edited since that migration was applied, so existing plans (including the
    /// production free plan) gain it once, and a plan an administrator edited later keeps the administrator's choice.
    /// Thread safety: immutable.
    /// </summary>
    public class FeatureKeyIntroduction
    {
        #region Public-Members

        /// <summary>
        /// Feature key, for example sync.enabled.
        /// </summary>
        public string Key { get; }

        /// <summary>
        /// Version of the migration released with the key. Minimum 1.
        /// </summary>
        public int MigrationVersion { get; }

        /// <summary>
        /// Limit granted to existing plans, or null for unlimited.
        /// </summary>
        public long? LimitValue { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="key">Feature key.</param>
        /// <param name="migrationVersion">Migration version, minimum 1.</param>
        /// <param name="limitValue">Limit, or null for unlimited.</param>
        /// <exception cref="ArgumentException">key is blank.</exception>
        /// <exception cref="ArgumentOutOfRangeException">migrationVersion is below 1.</exception>
        public FeatureKeyIntroduction(string key, int migrationVersion, long? limitValue)
        {
            if (String.IsNullOrWhiteSpace(key)) throw new ArgumentException("A feature key is required.", nameof(key));
            if (migrationVersion < 1) throw new ArgumentOutOfRangeException(nameof(migrationVersion), "Migration versions start at 1.");
            Key = key;
            MigrationVersion = migrationVersion;
            LimitValue = limitValue;
        }

        #endregion
    }
}
