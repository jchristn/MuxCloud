namespace MuxCloud.Core.Exceptions
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;

    /// <summary>
    /// The request body exceeds a limit. Maps to 413 BodyTooLarge.
    /// </summary>
    public class PayloadTooLargeException : MuxCloudException
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="maxBytes">Limit in bytes.</param>
        /// <param name="message">Message.</param>
        public PayloadTooLargeException(long maxBytes, string message) : base(ErrorCodes.BodyTooLarge, message)
        {
            Args = new Dictionary<string, string> { { "maxBytes", maxBytes.ToString(CultureInfo.InvariantCulture) } };
        }

        #endregion
    }
}
