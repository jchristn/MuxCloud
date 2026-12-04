namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// The caller is not authenticated, or the credential presented is wrong or no longer valid. Maps to 401.
    /// </summary>
    public class AuthenticationRequiredException : MuxCloudException
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate with <see cref="ErrorCodes.Unauthorized"/>.
        /// </summary>
        /// <param name="message">Message.</param>
        public AuthenticationRequiredException(string message = "Authentication is required.") : base(ErrorCodes.Unauthorized, message)
        {
        }

        /// <summary>
        /// Instantiate with a specific code, for example <see cref="ErrorCodes.InvalidCredentials"/> or
        /// <see cref="ErrorCodes.InvalidToken"/>.
        /// </summary>
        /// <param name="errorCode">Error code.</param>
        /// <param name="message">Message.</param>
        public AuthenticationRequiredException(string errorCode, string message) : base(errorCode, message)
        {
        }

        /// <summary>
        /// The email or password is incorrect.
        /// </summary>
        /// <returns>Exception.</returns>
        public static AuthenticationRequiredException InvalidCredentials()
        {
            return new AuthenticationRequiredException(ErrorCodes.InvalidCredentials, "The email or password is incorrect.");
        }

        /// <summary>
        /// A refresh token or session is invalid.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <returns>Exception.</returns>
        public static AuthenticationRequiredException InvalidToken(string message)
        {
            return new AuthenticationRequiredException(ErrorCodes.InvalidToken, message);
        }

        #endregion
    }
}
