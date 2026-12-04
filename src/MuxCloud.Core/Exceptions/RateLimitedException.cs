namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// Too many attempts. Maps to 429 TooManyAttempts with a Retry-After header.
    /// </summary>
    public class RateLimitedException : MuxCloudException
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="retryAfterSeconds">Seconds before retrying; values below 1 become 1.</param>
        public RateLimitedException(int retryAfterSeconds) : base(ErrorCodes.TooManyAttempts, "Too many attempts. Try again in " + Math.Max(1, retryAfterSeconds) + " seconds.")
        {
            RetryAfterSeconds = Math.Max(1, retryAfterSeconds);
        }

        #endregion
    }
}
