namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// The server is not configured for the feature, for example billing. Maps to 501 NotImplemented.
    /// </summary>
    public class FeatureNotConfiguredException : MuxCloudException
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">Message.</param>
        public FeatureNotConfiguredException(string message) : base(ErrorCodes.NotImplemented, message)
        {
        }

        #endregion
    }
}
