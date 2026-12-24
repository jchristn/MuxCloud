namespace MuxCloud.Core.Settings
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Email notifications to the people who operate the service.
    /// </summary>
    public class NotificationSettings
    {
        #region Public-Members

        /// <summary>
        /// Addresses that receive signup alerts and the daily digest. Default empty, which turns both off. Null stores an
        /// empty list.
        /// </summary>
        public List<string> Recipients
        {
            get { return _Recipients; }
            set { _Recipients = value ?? new List<string>(); }
        }

        /// <summary>
        /// Signup alerts sent per hour. Further signups in the hour are reported in one summary email. Default 10, minimum
        /// 0 (no signup alerts or summaries), maximum 1000.
        /// </summary>
        public int SignupAlertsPerHour
        {
            get { return _SignupAlertsPerHour; }
            set { _SignupAlertsPerHour = Math.Clamp(value, 0, 1000); }
        }

        /// <summary>
        /// Whether the daily digest of signups, verifications, expired signups, and email sent goes out. Default true.
        /// </summary>
        public bool DailyDigest { get; set; } = true;

        /// <summary>
        /// Hour of the day, UTC, at which the digest is sent; it covers the 24 hours before. Default 17 (7:00 in Hawaii),
        /// minimum 0, maximum 23.
        /// </summary>
        public int DigestHourUtc
        {
            get { return _DigestHourUtc; }
            set { _DigestHourUtc = Math.Clamp(value, 0, 23); }
        }

        #endregion

        #region Private-Members

        private List<string> _Recipients = new List<string>();
        private int _SignupAlertsPerHour = 10;
        private int _DigestHourUtc = 17;

        #endregion
    }
}
