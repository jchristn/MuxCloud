namespace MuxCloud.Email.Templates
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Welcome a verified user and explain how to connect a machine. Template key welcome.
    /// </summary>
    public sealed class WelcomeEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Recipient first name.
        /// </summary>
        public string FirstName { get; set; } = String.Empty;

        /// <summary>
        /// Dashboard URL.
        /// </summary>
        public string DashboardUrl { get; set; } = String.Empty;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "welcome"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            EmailDocument d = NewDocument();
            d.Blocks.Add(new EmailParagraphBlock(Greeting(FirstName)));
            d.Blocks.Add(new EmailParagraphBlock(Text("welcome.intro")));
            d.Blocks.Add(new EmailListBlock(new List<string>
            {
                Text("welcome.step_terminal", "command", "mux cloud login"),
                Text("welcome.step_desktop"),
                Text("welcome.step_dashboard")
            }, true));
            d.Blocks.Add(new EmailParagraphBlock(Text("welcome.outro")));
            EmailButtonBlock open = Button("welcome.button", DashboardUrl);
            open.ShowFallbackLink = false;
            d.Blocks.Add(open);
            return d;
        }

        #endregion
    }
}
