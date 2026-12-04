namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// The account's plan does not include a feature, or a limit is reached. Maps to 402 EntitlementExceeded.
    /// </summary>
    public class EntitlementExceededException : MuxCloudException
    {
        #region Public-Members

        /// <summary>
        /// Feature key, for example machines. Never null.
        /// </summary>
        public string FeatureKey { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="featureKey">Feature key.</param>
        /// <param name="message">Message.</param>
        public EntitlementExceededException(string featureKey, string message) : base(ErrorCodes.EntitlementExceeded, message)
        {
            FeatureKey = featureKey ?? String.Empty;
        }

        #endregion
    }
}
