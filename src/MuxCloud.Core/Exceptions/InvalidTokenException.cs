namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// A one-time token (email verification, password reset) is missing, unknown, used, expired, or for another
    /// purpose. Maps to 400 InvalidToken. Session and refresh token failures use
    /// <see cref="AuthenticationRequiredException"/> instead.
    /// </summary>
    public class InvalidTokenException : MuxCloudException
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="message">Message.</param>
        public InvalidTokenException(string message) : base(ErrorCodes.InvalidToken, message)
        {
            Field = "token";
        }

        #endregion
    }
}
