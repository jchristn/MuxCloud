namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Requires a valid CAPTCHA token at signup while both CAPTCHA keys are set.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class SignupCaptcha
    {
        #region Public-Members

        /// <summary>
        /// Name of the signup form, which the dashboard gives the widget and the provider returns.
        /// </summary>
        public const string Action = "signup";

        /// <summary>
        /// Receives a line when the provider cannot be reached or refuses the secret key. Null discards it.
        /// </summary>
        public Action<string>? Log { get; set; } = null;

        #endregion

        #region Private-Members

        private const int _MaxTokenLength = 2048;
        private readonly MuxCloudSettings _Settings;
        private readonly ICaptchaVerifier _Verifier;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings; the keys are read on every check.</param>
        /// <param name="verifier">CAPTCHA provider.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public SignupCaptcha(MuxCloudSettings settings, ICaptchaVerifier verifier)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(verifier);
            _Settings = settings;
            _Verifier = verifier;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Refuse a signup without a valid token. Does nothing while the CAPTCHA is off. A provider outage lets the signup
        /// through, because the other signup limits still apply; a refused secret key does not.
        /// </summary>
        /// <param name="response">Token from the browser, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="InvalidInputException">400 with detail code CaptchaRequired or CaptchaFailed on the captchaToken field.</exception>
        public async Task RequireAsync(string? response, CancellationToken token = default)
        {
            SignupSettings signup = _Settings.Signup;
            if (!signup.CaptchaEnabled) return;
            if (String.IsNullOrWhiteSpace(response)) throw InvalidInputException.ForField("captchaToken", "CaptchaRequired", "Complete the security check. If your app does not show one, create the account at " + _Settings.Server.PublicUrl.TrimEnd('/') + "/signup and then sign in here.");
            CaptchaStatusEnum status = response.Length > _MaxTokenLength ? CaptchaStatusEnum.Rejected : await _Verifier.VerifyAsync(signup.CaptchaSecretKey, response, Action, Hostnames(), token).ConfigureAwait(false);
            if (status == CaptchaStatusEnum.Accepted) return;
            if (status == CaptchaStatusEnum.Unavailable)
            {
                Log?.Invoke("signup captcha: the provider did not answer; the signup was allowed without the check");
                return;
            }

            if (status == CaptchaStatusEnum.InvalidSecret) Log?.Invoke("signup captcha: the provider refused Signup.CaptchaSecretKey; every signup is refused until it is corrected");
            throw InvalidInputException.ForField("captchaToken", "CaptchaFailed", "The security check failed or expired. Try it again.");
        }

        #endregion

        #region Private-Methods

        private List<string> Hostnames()
        {
            List<string> hosts = new List<string>();
            foreach (string origin in new List<string>(_Settings.Server.AdditionalOrigins) { _Settings.Server.PublicUrl })
            {
                if (Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri)) hosts.Add(uri.Host);
            }

            return hosts;
        }

        #endregion
    }
}
