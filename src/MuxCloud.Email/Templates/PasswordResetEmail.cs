namespace MuxCloud.Email.Templates
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Send a password reset link. Template key password_reset.
    /// </summary>
    public sealed class PasswordResetEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Recipient first name.
        /// </summary>
        public string FirstName { get; set; } = String.Empty;

        /// <summary>
        /// Reset link.
        /// </summary>
        public string Link { get; set; } = String.Empty;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "password_reset"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            EmailDocument d = NewDocument();
            d.Blocks.Add(new EmailParagraphBlock(Greeting(FirstName)));
            d.Blocks.Add(new EmailParagraphBlock(Text("password_reset.intro")));
            d.Blocks.Add(Button("password_reset.button", Link));
            d.Blocks.Add(new EmailCalloutBlock(Text("password_reset.notice"), EmailCalloutToneEnum.Info));
            return d;
        }

        #endregion
    }
}
