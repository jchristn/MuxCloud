namespace MuxCloud.Core.Services
{
    using System;
    using System.Net;
    using System.Net.Sockets;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Limits what requests that are not signed in can make the service do: accounts created per IP and per email address,
    /// and verification and password reset emails per recipient and across the service. Limits are fixed when the guard is
    /// created and counted in memory, per server node.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class AnonymousEmailGuard
    {
        #region Public-Members

        /// <summary>
        /// Called with a log line when a service-wide email limit is reached, or null.
        /// </summary>
        public Action<string>? Log { get; set; } = null;

        #endregion

        #region Private-Members

        private static readonly TimeSpan _Hour = TimeSpan.FromHours(1);
        private readonly AttemptLimiter _Signups;
        private readonly AttemptLimiter _Recipients;
        private readonly AttemptLimiter _Service;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <exception cref="ArgumentNullException">settings is null.</exception>
        public AnonymousEmailGuard(MuxCloudSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            _Signups = new AttemptLimiter(settings.Signup.MaxPerAddressPerHour, _Hour, _Hour);
            _Recipients = new AttemptLimiter(settings.Email.AnonymousPerRecipientPerHour, _Hour, _Hour);
            _Service = new AttemptLimiter(settings.Email.AnonymousPerHour, _Hour, _Hour);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Reserve one account creation for an IP and an email address.
        /// </summary>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="email">Email address.</param>
        /// <exception cref="RateLimitedException">429 when either has used its budget; nothing is reserved then.</exception>
        public void ReserveSignup(string? sourceIp, string? email)
        {
            string ip = IpKey(sourceIp);
            if (!_Signups.TryConsume(ip, out int retry)) throw new RateLimitedException(retry);
            if (!_Signups.TryConsume(EmailKey(email), out retry))
            {
                _Signups.Refund(ip);
                throw new RateLimitedException(retry);
            }
        }

        /// <summary>
        /// Give back a reservation whose account was not created.
        /// </summary>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="email">Email address.</param>
        public void ReleaseSignup(string? sourceIp, string? email)
        {
            _Signups.Refund(IpKey(sourceIp));
            _Signups.Refund(EmailKey(email));
        }

        /// <summary>
        /// Count one emailing request for an address. Call it before looking the address up, so that the answer is the same
        /// whether or not an account exists.
        /// </summary>
        /// <param name="email">Address asked for.</param>
        /// <exception cref="RateLimitedException">429 when the address has used its budget.</exception>
        public void RequireRecipient(string? email)
        {
            if (!_Recipients.TryConsume(EmailKey(email), out int retry)) throw new RateLimitedException(retry);
        }

        /// <summary>
        /// Reserve one email of a kind from the service-wide budget.
        /// </summary>
        /// <param name="purpose">Kind of email; each kind has its own budget.</param>
        /// <param name="retryAfterSeconds">Seconds until the budget is available again, or 0.</param>
        /// <returns>False when the budget is used up and the email must not be sent.</returns>
        public bool TryReserveSend(OneTimeTokenPurposeEnum purpose, out int retryAfterSeconds)
        {
            if (_Service.TryConsume(purpose.ToString(), out retryAfterSeconds)) return true;
            Log?.Invoke("anonymous " + purpose + " email limit of " + _Service.MaxAttempts + " per hour reached; more in " + retryAfterSeconds + " seconds");
            return false;
        }

        #endregion

        #region Private-Methods

        private static string EmailKey(string? email)
        {
            return "email:" + AccountInput.NormalizeEmail(email);
        }

        // One IPv6 customer usually holds a whole /64, so it counts as one address.
        private static string IpKey(string? sourceIp)
        {
            string text = (sourceIp ?? String.Empty).Trim();
            if (IPAddress.TryParse(text, out IPAddress? ip))
            {
                if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
                if (ip.AddressFamily == AddressFamily.InterNetworkV6) return "ip:" + Convert.ToHexString(ip.GetAddressBytes(), 0, 8) + "/64";
                text = ip.ToString();
            }

            return "ip:" + text;
        }

        #endregion
    }
}
