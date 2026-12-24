namespace Test.Shared
{
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Services.Interfaces;

    /// <summary>
    /// CAPTCHA verifier that answers without a network.
    /// </summary>
    public class FakeCaptchaVerifier : ICaptchaVerifier
    {
        #region Public-Members

        /// <summary>
        /// Answer for every token. Default Accepted.
        /// </summary>
        public CaptchaStatusEnum Status { get; set; } = CaptchaStatusEnum.Accepted;

        /// <summary>
        /// Verifications requested.
        /// </summary>
        public int Calls { get; private set; } = 0;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public Task<CaptchaStatusEnum> VerifyAsync(string secretKey, string response, string action, IReadOnlyCollection<string> hostnames, CancellationToken token = default)
        {
            Calls++;
            return Task.FromResult(Status);
        }

        #endregion
    }
}
