namespace MuxCloud.Core.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Limits that keep self-service signup from being abused.
    /// </summary>
    public class SignupSettings
    {
        #region Public-Members

        /// <summary>
        /// Accounts that may be created per hour from one source IP address (an IPv6 /64 counts as one address), and per
        /// hour for one email address. Default 1, minimum 1, maximum 100000. Counted per server node, in memory.
        /// </summary>
        public int MaxPerAddressPerHour
        {
            get { return _MaxPerAddressPerHour; }
            set { _MaxPerAddressPerHour = Math.Clamp(value, 1, 100000); }
        }

        /// <summary>
        /// Minutes an account may stay unverified. After that its verification link stops working and the account is
        /// deleted. Applies only while <see cref="AuthSettings.RequireEmailVerification"/> is true. Default 60, minimum 5,
        /// maximum 43200.
        /// </summary>
        public int UnverifiedLifetimeMinutes
        {
            get { return _UnverifiedLifetimeMinutes; }
            set { _UnverifiedLifetimeMinutes = Math.Clamp(value, 5, 43200); }
        }

        /// <summary>
        /// Whether signup refuses disposable email providers and domains that cannot receive email. Default true. A failed
        /// DNS lookup never refuses a signup.
        /// </summary>
        public bool ScreenEmailDomains { get; set; } = true;

        /// <summary>
        /// Hours between downloads of the public lists of temporary email services. 0 uses only the list built into the
        /// server. Default 24. Minimum 0, maximum 720.
        /// </summary>
        public int EmailDomainListRefreshHours
        {
            get { return _EmailDomainListRefreshHours; }
            set { _EmailDomainListRefreshHours = Math.Clamp(value, 0, 720); }
        }

        /// <summary>
        /// Extra email domains refused at signup, including their subdomains. Default empty. Null stores an empty list.
        /// </summary>
        public List<string> BlockedEmailDomains
        {
            get { return _BlockedEmailDomains; }
            set { _BlockedEmailDomains = value ?? new List<string>(); }
        }

        /// <summary>
        /// Email domains always accepted at signup, including their subdomains, even when another rule refuses them.
        /// Default empty. Null stores an empty list.
        /// </summary>
        public List<string> AllowedEmailDomains
        {
            get { return _AllowedEmailDomains; }
            set { _AllowedEmailDomains = value ?? new List<string>(); }
        }

        /// <summary>
        /// Cloudflare Turnstile site key, which is public. Default empty. Signup requires a CAPTCHA while this and
        /// <see cref="CaptchaSecretKey"/> are both set. Null stores an empty string.
        /// </summary>
        public string CaptchaSiteKey
        {
            get { return _CaptchaSiteKey; }
            set { _CaptchaSiteKey = value?.Trim() ?? String.Empty; }
        }

        /// <summary>
        /// Cloudflare Turnstile secret key. Secret. Default empty. Null stores an empty string.
        /// </summary>
        public string CaptchaSecretKey
        {
            get { return _CaptchaSecretKey; }
            set { _CaptchaSecretKey = value?.Trim() ?? String.Empty; }
        }

        /// <summary>
        /// Whether signup requires a CAPTCHA: true when both keys are set.
        /// </summary>
        [JsonIgnore]
        public bool CaptchaEnabled
        {
            get { return _CaptchaSiteKey.Length > 0 && _CaptchaSecretKey.Length > 0; }
        }

        #endregion

        #region Private-Members

        private int _MaxPerAddressPerHour = 1;
        private int _UnverifiedLifetimeMinutes = 60;
        private int _EmailDomainListRefreshHours = 24;
        private List<string> _BlockedEmailDomains = new List<string>();
        private List<string> _AllowedEmailDomains = new List<string>();
        private string _CaptchaSiteKey = String.Empty;
        private string _CaptchaSecretKey = String.Empty;

        #endregion
    }
}
