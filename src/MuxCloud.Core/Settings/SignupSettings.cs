namespace MuxCloud.Core.Settings
{
    using System;
    using System.Collections.Generic;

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

        #endregion

        #region Private-Members

        private int _MaxPerAddressPerHour = 1;
        private int _UnverifiedLifetimeMinutes = 60;
        private List<string> _BlockedEmailDomains = new List<string>();
        private List<string> _AllowedEmailDomains = new List<string>();

        #endregion
    }
}
