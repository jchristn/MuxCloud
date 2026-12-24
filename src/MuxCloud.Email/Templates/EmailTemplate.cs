namespace MuxCloud.Email.Templates
{
    using System;
    using MuxCloud.Core.Helpers;
    using MuxCloud.Email.Blocks;
    using MuxCloud.Email.Localization;

    /// <summary>
    /// One message type. A template composes an <see cref="EmailDocument"/> in its <see cref="Locale"/>; the layout renders
    /// it. Every visible string comes from <see cref="EmailStrings"/> under the template's key.
    /// </summary>
    public abstract class EmailTemplate
    {
        #region Public-Members

        /// <summary>
        /// Stable template key, for example verify_email. Also the prefix of the template's catalog keys.
        /// </summary>
        public abstract string Key { get; }

        /// <summary>
        /// Locale to write the message in. Default en; unsupported values store en, regional tags store their language.
        /// </summary>
        public string Locale
        {
            get { return _Locale; }
            set { _Locale = SupportedLocales.Normalize(value); }
        }

        #endregion

        #region Private-Members

        private string _Locale = SupportedLocales.Default;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Compose the message.
        /// </summary>
        /// <returns>Document.</returns>
        public abstract EmailDocument Compose();

        #endregion

        #region Private-Methods

        /// <summary>
        /// A localized string of this template's locale.
        /// </summary>
        /// <param name="key">Full catalog key.</param>
        /// <param name="values">Placeholder names and values, alternating.</param>
        /// <returns>Text.</returns>
        protected string Text(string key, params string?[] values)
        {
            return EmailStrings.Format(Locale, key, values);
        }

        /// <summary>
        /// A document with the subject, preheader, and heading of this template's key (key.subject, key.preheader, key.heading).
        /// </summary>
        /// <param name="values">Placeholder names and values used by any of the three, alternating.</param>
        /// <returns>Document.</returns>
        protected EmailDocument NewDocument(params string?[] values)
        {
            return new EmailDocument
            {
                Locale = Locale,
                Subject = Text(Key + ".subject", values),
                Preheader = Text(Key + ".preheader", values),
                Heading = Text(Key + ".heading", values)
            };
        }

        /// <summary>
        /// A button with the localized fallback-link line.
        /// </summary>
        /// <param name="labelKey">Catalog key of the label.</param>
        /// <param name="url">Target URL.</param>
        /// <returns>Block.</returns>
        protected EmailButtonBlock Button(string labelKey, string? url)
        {
            return new EmailButtonBlock(Text(labelKey), url) { FallbackText = Text("layout.button_fallback") };
        }

        /// <summary>
        /// Greeting line for a first name, or a neutral one.
        /// </summary>
        /// <param name="firstName">First name.</param>
        /// <returns>Greeting.</returns>
        protected string Greeting(string? firstName)
        {
            return String.IsNullOrWhiteSpace(firstName) ? Text("common.greeting_anonymous") : Text("common.greeting", "firstName", firstName.Trim());
        }

        /// <summary>
        /// User-entered text as one line: control characters become spaces, so it is safe in a subject.
        /// </summary>
        /// <param name="value">Text, or null.</param>
        /// <returns>Text without control characters.</returns>
        protected static string SingleLine(string? value)
        {
            if (String.IsNullOrEmpty(value)) return String.Empty;
            return new string(Array.ConvertAll(value.ToCharArray(), c => Char.IsControl(c) ? ' ' : c)).Trim();
        }

        /// <summary>
        /// A UTC time as yyyy-MM-dd HH:mm UTC, the same in every locale.
        /// </summary>
        /// <param name="utc">Time, UTC.</param>
        /// <returns>Text.</returns>
        protected static string UtcStamp(DateTime utc)
        {
            return utc.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) + " UTC";
        }

        #endregion
    }
}
