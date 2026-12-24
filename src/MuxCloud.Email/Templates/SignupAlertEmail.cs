namespace MuxCloud.Email.Templates
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Tells an operator that an account was created. Template key signup_alert. Written in English only: operators are
    /// addresses in the settings file and have no locale.
    /// </summary>
    public sealed class SignupAlertEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Email address that signed up.
        /// </summary>
        public string Email { get; set; } = String.Empty;

        /// <summary>
        /// Name entered at signup, or empty.
        /// </summary>
        public string Name { get; set; } = String.Empty;

        /// <summary>
        /// IP the signup came from.
        /// </summary>
        public string SourceIp { get; set; } = String.Empty;

        /// <summary>
        /// Signup time, UTC.
        /// </summary>
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Whether the address still has to be verified.
        /// </summary>
        public bool PendingVerification { get; set; } = true;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "signup_alert"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            EmailDocument d = new EmailDocument { Locale = Locale, Subject = "Mux Cloud signup: " + SingleLine(Email), Preheader = "A new account was created.", Heading = "New signup" };
            d.Blocks.Add(new EmailFieldsBlock(new List<EmailField>
            {
                new EmailField("Email", SingleLine(Email)),
                new EmailField("Name", String.IsNullOrWhiteSpace(Name) ? "(none)" : SingleLine(Name)),
                new EmailField("Source IP", SingleLine(SourceIp)),
                new EmailField("Time", UtcStamp(CreatedUtc)),
                new EmailField("Status", PendingVerification ? "Waiting for email verification" : "Active")
            }));
            return d;
        }

        #endregion
    }
}
