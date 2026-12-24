namespace MuxCloud.Email.Templates
{
    using System;
    using System.Globalization;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Tells an operator how many signups came in after the hourly alert limit was reached. Template key signup_summary.
    /// English only, like <see cref="SignupAlertEmail"/>.
    /// </summary>
    public sealed class SignupSummaryEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Signups without an alert of their own. Default 0.
        /// </summary>
        public int Count { get; set; } = 0;

        /// <summary>
        /// Start of the period, UTC.
        /// </summary>
        public DateTime SinceUtc { get; set; } = DateTime.UtcNow;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "signup_summary"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            string count = Count.ToString(CultureInfo.InvariantCulture);
            EmailDocument d = new EmailDocument { Locale = Locale, Subject = "Mux Cloud: " + count + " more signups", Preheader = "The hourly alert limit was reached.", Heading = "More signups than usual" };
            d.Blocks.Add(new EmailParagraphBlock(count + " more accounts were created since " + UtcStamp(SinceUtc) + ", after the hourly limit on signup alerts was reached. The daily digest lists them all."));
            return d;
        }

        #endregion
    }
}
