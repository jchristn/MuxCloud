namespace MuxCloud.Email.Templates
{
    using System;
    using MuxCloud.Email.Blocks;

    /// <summary>
    /// Invite someone to a tenant. Template key tenant_invitation.
    /// </summary>
    public sealed class TenantInvitationEmail : EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Tenant name.
        /// </summary>
        public string TenantName { get; set; } = String.Empty;

        /// <summary>
        /// Who sent the invitation (name or email).
        /// </summary>
        public string InvitedBy { get; set; } = String.Empty;

        /// <summary>
        /// Role offered.
        /// </summary>
        public string Role { get; set; } = String.Empty;

        /// <summary>
        /// Invitations page of the web app.
        /// </summary>
        public string Link { get; set; } = String.Empty;

        /// <summary>
        /// Days until the invitation expires.
        /// </summary>
        public int ExpiresDays { get; set; } = 7;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override string Key
        {
            get { return "tenant_invitation"; }
        }

        /// <inheritdoc />
        public override EmailDocument Compose()
        {
            EmailDocument d = new EmailDocument { Subject = InvitedBy + " invited you to " + TenantName + " on Mux Cloud", Preheader = "Join as " + Role + ".", Heading = "You are invited to " + TenantName };
            d.Blocks.Add(new EmailParagraphBlock(InvitedBy + " invited you to join " + TenantName + " on Mux Cloud as " + Role + ". Sign in or create an account with this email address, then accept the invitation."));
            d.Blocks.Add(new EmailButtonBlock("Review the invitation", Link));
            d.Blocks.Add(new EmailParagraphBlock("The invitation expires in " + ExpiresDays + " days. If you did not expect it, you can ignore this email."));
            return d;
        }

        #endregion
    }
}
