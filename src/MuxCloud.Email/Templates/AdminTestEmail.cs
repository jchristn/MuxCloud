namespace MuxCloud.Email.Templates
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Administrative test message. Template key admin_test.
    /// </summary>
    public sealed class AdminTestEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Server node that sent the message.
        /// </summary>
        public string NodeId { get; set; } = String.Empty;

        /// <summary>
        /// Provider name.
        /// </summary>
        public string Provider { get; set; } = String.Empty;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "admin_test"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            EmailDocument d = NewDocument();
            d.Blocks.Add(new EmailParagraphBlock(Text("admin_test.body")));
            d.Blocks.Add(new EmailFieldsBlock(new List<EmailField>
            {
                new EmailField(Text("admin_test.field_node"), NodeId),
                new EmailField(Text("admin_test.field_provider"), Provider),
                new EmailField(Text("admin_test.field_sent"), DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + " UTC")
            }));
            return d;
        }

        #endregion
    }
}
