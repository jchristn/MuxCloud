namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// A user has sent as many invitations as they may in 7 days. Maps to 429 InvitationLimitReached with a Retry-After
    /// header.
    /// </summary>
    public class InvitationLimitException : MuxCloudException
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="limit">Invitations allowed in 7 days.</param>
        /// <param name="retryAfterSeconds">Seconds before the next invitation is allowed; values below 1 become 1.</param>
        public InvitationLimitException(int limit, int retryAfterSeconds) : base(ErrorCodes.InvitationLimitReached, "You can send " + limit + " invitations in 7 days. Try again later.")
        {
            RetryAfterSeconds = Math.Max(1, retryAfterSeconds);
        }

        #endregion
    }
}
