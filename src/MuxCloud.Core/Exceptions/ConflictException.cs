namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// The request conflicts with current state, for example a duplicate or a protected record. Maps to 409.
    /// </summary>
    public class ConflictException : MuxCloudException
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate with <see cref="ErrorCodes.Conflict"/>.
        /// </summary>
        /// <param name="message">Message.</param>
        public ConflictException(string message) : base(ErrorCodes.Conflict, message)
        {
        }

        /// <summary>
        /// Instantiate with a specific code, for example <see cref="ErrorCodes.EmailInUse"/>.
        /// </summary>
        /// <param name="errorCode">Error code.</param>
        /// <param name="message">Message.</param>
        public ConflictException(string errorCode, string message) : base(errorCode, message)
        {
        }

        #endregion
    }
}
