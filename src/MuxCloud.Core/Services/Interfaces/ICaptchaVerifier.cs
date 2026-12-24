namespace MuxCloud.Core.Services.Interfaces
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;

    /// <summary>
    /// Asks a CAPTCHA provider whether a token is valid.
    /// Thread safety: implementations are safe to call concurrently.
    /// </summary>
    public interface ICaptchaVerifier
    {
        /// <summary>
        /// Verify a token. Verifying uses the token up. Never throws for a provider failure.
        /// </summary>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="response">Token from the browser.</param>
        /// <param name="action">Form the token must have been issued for.</param>
        /// <param name="hostnames">Host names the token may have been issued on.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Status; <see cref="CaptchaStatusEnum.Unavailable"/> when the provider did not answer.</returns>
        Task<CaptchaStatusEnum> VerifyAsync(string secretKey, string response, string action, IReadOnlyCollection<string> hostnames, CancellationToken token = default);
    }
}
