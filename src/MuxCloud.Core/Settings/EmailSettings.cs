namespace MuxCloud.Core.Settings
{
    using System;
    using MuxCloud.Core.Enums;

    /// <summary>
    /// Email settings.
    /// </summary>
    public class EmailSettings
    {
        #region Public-Members

        /// <summary>
        /// Provider. Default <see cref="EmailProviderEnum.File"/>.
        /// </summary>
        public EmailProviderEnum Provider { get; set; } = EmailProviderEnum.File;

        /// <summary>
        /// Sender display name. Default Mux Cloud.
        /// </summary>
        public string FromName
        {
            get { return _FromName; }
            set { _FromName = String.IsNullOrWhiteSpace(value) ? "Mux Cloud" : value; }
        }

        /// <summary>
        /// Sender address. Default no-reply@usemux.ai.
        /// </summary>
        public string FromAddress
        {
            get { return _FromAddress; }
            set { _FromAddress = String.IsNullOrWhiteSpace(value) ? "no-reply@usemux.ai" : value.Trim(); }
        }

        /// <summary>
        /// Support address shown in every footer. Default hello@latticetech.ai.
        /// </summary>
        public string SupportAddress
        {
            get { return _SupportAddress; }
            set { _SupportAddress = String.IsNullOrWhiteSpace(value) ? "hello@latticetech.ai" : value.Trim(); }
        }

        /// <summary>
        /// Absolute logo URL used in messages.
        /// </summary>
        public string LogoUrl
        {
            get { return _LogoUrl; }
            set { _LogoUrl = String.IsNullOrWhiteSpace(value) ? "https://app.usemux.ai/logo-green-wordmark.png" : value.Trim(); }
        }

        /// <summary>
        /// Verification and password reset emails one address may be sent per hour by requests that are not signed in.
        /// Default 3, minimum 1, maximum 1000. Counted per server node, in memory.
        /// </summary>
        public int AnonymousPerRecipientPerHour
        {
            get { return _AnonymousPerRecipientPerHour; }
            set { _AnonymousPerRecipientPerHour = Math.Clamp(value, 1, 1000); }
        }

        /// <summary>
        /// Verification emails, and separately password reset emails, the whole service sends per hour for requests that are
        /// not signed in. The two are counted apart so that a flood of signups cannot stop password resets. Default 30,
        /// minimum 1, maximum 100000. Counted per server node, in memory.
        /// </summary>
        public int AnonymousPerHour
        {
            get { return _AnonymousPerHour; }
            set { _AnonymousPerHour = Math.Clamp(value, 1, 100000); }
        }

        /// <summary>
        /// File provider settings.
        /// </summary>
        public FileEmailSettings File
        {
            get { return _File; }
            set { _File = value ?? new FileEmailSettings(); }
        }

        /// <summary>
        /// Mailgun provider settings.
        /// </summary>
        public MailgunEmailSettings Mailgun
        {
            get { return _Mailgun; }
            set { _Mailgun = value ?? new MailgunEmailSettings(); }
        }

        #endregion

        #region Private-Members

        private string _FromName = "Mux Cloud";
        private string _FromAddress = "no-reply@usemux.ai";
        private string _SupportAddress = "hello@latticetech.ai";
        private string _LogoUrl = "https://app.usemux.ai/logo-green-wordmark.png";
        private int _AnonymousPerRecipientPerHour = 3;
        private int _AnonymousPerHour = 30;
        private FileEmailSettings _File = new FileEmailSettings();
        private MailgunEmailSettings _Mailgun = new MailgunEmailSettings();

        #endregion
    }
}
