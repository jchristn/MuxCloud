namespace MuxCloud.Core.Services
{
    using System;
    using MuxCloud.Core.Exceptions;

    /// <summary>
    /// Per-IP request budget for the authentication routes (sign in, sign up, refresh, sign out, machine enrollment, and
    /// machine sign-out). Each route has its own budget per source IP; past it the IP gets 429 TooManyAttempts with
    /// Retry-After until the lockout ends. In memory, per server node.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class AuthRateLimiter
    {
        #region Private-Members

        private readonly AttemptLimiter _Limiter;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="requestsPerWindow">Requests allowed per IP and route within the window. Minimum 1.</param>
        /// <param name="window">Window, also the lockout once exceeded.</param>
        public AuthRateLimiter(int requestsPerWindow, TimeSpan window)
        {
            _Limiter = new AttemptLimiter(requestsPerWindow, window, window);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Consume one request from an IP's budget for a route.
        /// </summary>
        /// <param name="route">Route name, for example login.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <exception cref="RateLimitedException">429 TooManyAttempts when the budget is spent.</exception>
        public void Require(string route, string? sourceIp)
        {
            if (!_Limiter.TryConsume(route + "|ip:" + (sourceIp ?? String.Empty), out int retry)) throw new RateLimitedException(retry);
        }

        #endregion
    }
}
