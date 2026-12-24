namespace MuxCloud.Email.Templates
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Confirm an email address after signup. Template key verify_email.
    /// </summary>
    public sealed class VerifyEmailEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Recipient first name.
        /// </summary>
        public string FirstName { get; set; } = String.Empty;

        /// <summary>
        /// Verification link.
        /// </summary>
        public string Link { get; set; } = String.Empty;

        /// <summary>
        /// Minutes after signup at which an unverified account is deleted. Default 60.
        /// </summary>
        public int LifetimeMinutes { get; set; } = 60;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "verify_email"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            EmailDocument d = NewDocument();
            d.Blocks.Add(new EmailParagraphBlock(Greeting(FirstName)));
            d.Blocks.Add(new EmailParagraphBlock(Text("verify_email.intro")));
            d.Blocks.Add(Button("verify_email.button", Link));
            d.Blocks.Add(new EmailParagraphBlock(Text("verify_email.expiry", "minutes", LifetimeMinutes.ToString(CultureInfo.InvariantCulture))));
            return d;
        }

        #endregion
    }
}
