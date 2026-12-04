namespace MuxCloud.Email.Localization
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using System.Text.RegularExpressions;
    using MuxCloud.Core.Helpers;

    /// <summary>
    /// The email string catalogs, one per supported locale (<see cref="SupportedLocales.All"/>), with {name} placeholders.
    /// English is the source; a key missing from a locale falls back to English.
    /// Thread safety: immutable; safe to call concurrently.
    /// </summary>
    public static class EmailStrings
    {
        #region Private-Members

        private static readonly Regex _Placeholder = new Regex(@"\{([A-Za-z][A-Za-z0-9]*)\}", RegexOptions.CultureInvariant);

        private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> _Catalogs = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            { "en", EmailCatalogEn.Strings },
            { "es", EmailCatalogEs.Strings },
            { "pt", EmailCatalogPt.Strings },
            { "fr", EmailCatalogFr.Strings },
            { "it", EmailCatalogIt.Strings },
            { "de", EmailCatalogDe.Strings },
            { "zh", EmailCatalogZh.Strings },
            { "ar", EmailCatalogAr.Strings },
            { "ru", EmailCatalogRu.Strings },
            { "ms", EmailCatalogMs.Strings },
            { "hi", EmailCatalogHi.Strings },
            { "ja", EmailCatalogJa.Strings }
        };

        #endregion

        #region Public-Methods

        /// <summary>
        /// The locales that have a catalog.
        /// </summary>
        /// <returns>Locale codes.</returns>
        public static IReadOnlyCollection<string> Locales()
        {
            return _Catalogs.Keys;
        }

        /// <summary>
        /// One locale's catalog.
        /// </summary>
        /// <param name="locale">Locale code or tag; unsupported values return the English catalog.</param>
        /// <returns>Strings by key.</returns>
        public static IReadOnlyDictionary<string, string> Catalog(string? locale)
        {
            return _Catalogs.TryGetValue(SupportedLocales.Normalize(locale), out IReadOnlyDictionary<string, string>? catalog) ? catalog : EmailCatalogEn.Strings;
        }

        /// <summary>
        /// The placeholder names a string uses, in order of appearance (repeats included).
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Names.</returns>
        public static List<string> Placeholders(string? text)
        {
            List<string> names = new List<string>();
            if (String.IsNullOrEmpty(text)) return names;
            foreach (Match match in _Placeholder.Matches(text)) names.Add(match.Groups[1].Value);
            return names;
        }

        /// <summary>
        /// Look up a string and fill its placeholders.
        /// </summary>
        /// <param name="locale">Locale code or tag.</param>
        /// <param name="key">Key, for example verify_email.subject.</param>
        /// <param name="values">Placeholder names and values, alternating: name, value, name, value. Null values render empty.</param>
        /// <returns>Text.</returns>
        /// <exception cref="KeyNotFoundException">The key is not in the English catalog.</exception>
        /// <exception cref="ArgumentException">values has an odd length, or a placeholder in the string has no value.</exception>
        public static string Format(string? locale, string key, params string?[] values)
        {
            ArgumentNullException.ThrowIfNull(key);
            if (values != null && values.Length % 2 != 0) throw new ArgumentException("Placeholder values come in name and value pairs.", nameof(values));
            if (!Catalog(locale).TryGetValue(key, out string? text) && !EmailCatalogEn.Strings.TryGetValue(key, out text))
                throw new KeyNotFoundException("No email string has the key " + key + ".");

            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (values != null)
            {
                for (int i = 0; i < values.Length; i += 2) map[values[i] ?? String.Empty] = values[i + 1] ?? String.Empty;
            }

            StringBuilder sb = new StringBuilder();
            int last = 0;
            foreach (Match match in _Placeholder.Matches(text))
            {
                string name = match.Groups[1].Value;
                if (!map.TryGetValue(name, out string? value)) throw new ArgumentException("The email string " + key + " needs a value for {" + name + "}.", nameof(values));
                sb.Append(text, last, match.Index - last).Append(value);
                last = match.Index + match.Length;
            }

            sb.Append(text, last, text.Length - last);
            return sb.ToString();
        }

        #endregion
    }
}
