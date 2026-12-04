namespace MuxCloud.Email.Templates
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Tell a user their password changed. Template key password_changed.
    /// </summary>
    public sealed class PasswordChangedEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Recipient first name.
        /// </summary>
        public string FirstName { get; set; } = String.Empty;

        /// <summary>
        /// When the change happened, UTC.
        /// </summary>
        public DateTime ChangedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Support address.
        /// </summary>
        public string SupportAddress { get; set; } = String.Empty;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "password_changed"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            EmailDocument d = NewDocument();
            d.Blocks.Add(new EmailParagraphBlock(Greeting(FirstName)));
            d.Blocks.Add(new EmailParagraphBlock(Text("password_changed.body", "when", UtcStamp(ChangedUtc))));
            d.Blocks.Add(new EmailCalloutBlock(Text("password_changed.warning", "supportAddress", SupportAddress), EmailCalloutToneEnum.Warning));
            return d;
        }

        #endregion
    }
}
