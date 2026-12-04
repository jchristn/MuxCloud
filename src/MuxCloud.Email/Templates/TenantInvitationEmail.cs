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
            EmailDocument d = NewDocument("invitedBy", InvitedBy, "tenantName", TenantName, "role", Role);
            d.Blocks.Add(new EmailParagraphBlock(Text("tenant_invitation.body", "invitedBy", InvitedBy, "tenantName", TenantName, "role", Role)));
            d.Blocks.Add(Button("tenant_invitation.button", Link));
            d.Blocks.Add(new EmailParagraphBlock(Text("tenant_invitation.expiry", "days", ExpiresDays.ToString(System.Globalization.CultureInfo.InvariantCulture))));
            return d;
        }

        #endregion
    }
}
