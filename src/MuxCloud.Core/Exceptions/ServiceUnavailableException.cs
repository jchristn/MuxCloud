namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// A dependency the request needs is not available right now, for example an offline machine. Maps to 503.
    /// </summary>
    public class ServiceUnavailableException : MuxCloudException
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="errorCode">Error code, for example <see cref="ErrorCodes.MachineOffline"/>.</param>
        /// <param name="message">Message.</param>
        public ServiceUnavailableException(string errorCode, string message) : base(errorCode, message)
        {
        }

        #endregion
    }
}
