namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Services.Interfaces;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Refuses signups from temporary email services, by domain and by mail server, and from domains that cannot receive
    /// email. Settings add and exempt domains.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class EmailDomainScreen
    {
        #region Private-Members

        private readonly MuxCloudSettings _Settings;
        private readonly IMailDomainResolver _Resolver;
        private readonly DisposableDomainList _Disposable;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings; the signup section is read on every check.</param>
        /// <param name="resolver">DNS lookup.</param>
        /// <param name="disposable">Temporary email services, or null for the embedded list.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public EmailDomainScreen(MuxCloudSettings settings, IMailDomainResolver resolver, DisposableDomainList? disposable = null)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(resolver);
            _Settings = settings;
            _Resolver = resolver;
            _Disposable = disposable ?? new DisposableDomainList();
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
            if (Matches(domain, signup.BlockedEmailDomains) || (screen && _Disposable.Contains(domain))) throw InvalidInputException.ForField("email", "DisposableEmail", "This email provider is not accepted. Use a permanent email address.");
            if (!screen) return;
            if (domain.Length == 0) throw InvalidInputException.ForField("email", "UndeliverableEmail", "The domain of this email address cannot receive email.");
            MailDomainLookup lookup = await _Resolver.ResolveAsync(domain, token).ConfigureAwait(false);
            if (lookup.Status == MailDomainStatusEnum.Undeliverable) throw InvalidInputException.ForField("email", "UndeliverableEmail", "The domain of this email address cannot receive email.");

            // Temporary email services change domains often but keep their mail servers.
            if (lookup.Exchanges.Any(e => _Disposable.Contains(e))) throw InvalidInputException.ForField("email", "DisposableEmail", "This email provider is not accepted. Use a permanent email address.");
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

        #endregion
    }
}
