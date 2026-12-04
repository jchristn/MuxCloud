namespace MuxCloud.Email.Templates
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Confirm an account deletion. Template key account_deleted.
    /// </summary>
    public sealed class AccountDeletedEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Recipient first name.
        /// </summary>
        public string FirstName { get; set; } = String.Empty;

        /// <summary>
        /// Support address.
        /// </summary>
        public string SupportAddress { get; set; } = String.Empty;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "account_deleted"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            EmailDocument d = NewDocument();
            d.Blocks.Add(new EmailParagraphBlock(Greeting(FirstName)));
            d.Blocks.Add(new EmailParagraphBlock(Text("account_deleted.body")));
            d.Blocks.Add(new EmailParagraphBlock(Text("account_deleted.support", "supportAddress", SupportAddress)));
            return d;
        }

        #endregion
    }
}
