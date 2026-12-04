namespace MuxCloud.Core.Exceptions
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The client is older than the server accepts. Maps to 426 ClientUpgradeRequired.
    /// </summary>
    public class ClientUpgradeRequiredException : MuxCloudException
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="client">Client kind, for example mobile.</param>
        /// <param name="minimumVersion">Lowest accepted version.</param>
        /// <param name="message">Message.</param>
        public ClientUpgradeRequiredException(string client, string minimumVersion, string message) : base(ErrorCodes.ClientUpgradeRequired, message)
        {
            Args = new Dictionary<string, string> { { "client", client ?? String.Empty }, { "minimumVersion", minimumVersion ?? String.Empty } };
        }

        #endregion
    }
}
