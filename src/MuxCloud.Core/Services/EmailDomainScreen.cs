namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Refuses signups from temporary email services, by domain and by mail server, and from domains that cannot receive
    /// email. The list is merged from public lists by scripts/update-disposable-domains.sh and embedded at build time;
    /// settings add and exempt domains.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class EmailDomainScreen
    {
        #region Private-Members

        private const string _ResourceName = "MuxCloud.Core.Resources.disposable-email-domains.txt";
        private static readonly Lazy<HashSet<string>> _Disposable = new Lazy<HashSet<string>>(Load);
        private readonly MuxCloudSettings _Settings;
        private readonly IMailDomainResolver _Resolver;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings; the signup section is read on every check.</param>
        /// <param name="resolver">DNS lookup.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public EmailDomainScreen(MuxCloudSettings settings, IMailDomainResolver resolver)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(resolver);
            _Settings = settings;
            _Resolver = resolver;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Refuse an address whose domain is blocked, disposable, or cannot receive email.
        /// </summary>
        /// <param name="email">Valid email address.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">email is null.</exception>
        /// <exception cref="InvalidInputException">400 with detail code DisposableEmail or UndeliverableEmail on the email field.</exception>
        public async Task RequireAcceptableAsync(string email, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(email);
            string domain = DomainOf(email);
            SignupSettings signup = _Settings.Signup;
            if (Matches(domain, signup.AllowedEmailDomains)) return;
            bool screen = signup.ScreenEmailDomains;
            if (Matches(domain, signup.BlockedEmailDomains) || (screen && IsDisposable(domain))) throw InvalidInputException.ForField("email", "DisposableEmail", "This email provider is not accepted. Use a permanent email address.");
            if (!screen) return;
            if (domain.Length == 0) throw InvalidInputException.ForField("email", "UndeliverableEmail", "The domain of this email address cannot receive email.");
            MailDomainLookup lookup = await _Resolver.ResolveAsync(domain, token).ConfigureAwait(false);
            if (lookup.Status == MailDomainStatusEnum.Undeliverable) throw InvalidInputException.ForField("email", "UndeliverableEmail", "The domain of this email address cannot receive email.");

            // Temporary email services change domains often but keep their mail servers.
            if (lookup.Exchanges.Any(e => IsDisposable(e))) throw InvalidInputException.ForField("email", "DisposableEmail", "This email provider is not accepted. Use a permanent email address.");
        }

        /// <summary>
        /// Whether a domain or mail server, or a parent of it, is on the embedded list of disposable email providers.
        /// </summary>
        /// <param name="domain">Lower-case domain.</param>
        /// <returns>True when listed.</returns>
        public static bool IsDisposable(string? domain)
        {
            return Suffixes(domain).Any(s => _Disposable.Value.Contains(s));
        }

        #endregion

        #region Private-Methods

        private static string DomainOf(string email)
        {
            string domain = email.Substring(email.LastIndexOf('@') + 1).Trim().TrimEnd('.').ToLowerInvariant();
            try
            {
                return new IdnMapping().GetAscii(domain);
            }
            catch (ArgumentException)
            {
                return String.Empty;
            }
        }

        private static bool Matches(string domain, List<string> list)
        {
            if (list.Count == 0) return false;
            HashSet<string> entries = new HashSet<string>(list.Select(d => d.Trim().Trim('.')), StringComparer.OrdinalIgnoreCase);
            return Suffixes(domain).Any(s => entries.Contains(s));
        }

        private static IEnumerable<string> Suffixes(string? domain)
        {
            string rest = domain ?? String.Empty;
            while (rest.Length > 0)
            {
                yield return rest;
                int dot = rest.IndexOf('.', StringComparison.Ordinal);
                rest = dot < 0 ? String.Empty : rest.Substring(dot + 1);
            }
        }

        private static HashSet<string> Load()
        {
            HashSet<string> domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(_ResourceName) ?? throw new InvalidOperationException("The embedded resource " + _ResourceName + " is missing."))
            using (StreamReader reader = new StreamReader(stream))
            {
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length > 0) domains.Add(line);
                }
            }

            return domains;
        }

        #endregion
    }
}
