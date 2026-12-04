namespace MuxCloud.Core.Helpers
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// The 12 locales Mux Cloud speaks (the dashboard's locale registry, I18N.md) and the rules that map a BCP 47 tag or an
    /// Accept-Language header to one of them.
    /// Thread safety: stateless; safe to call concurrently.
    /// </summary>
    public static class SupportedLocales
    {
        #region Public-Members

        /// <summary>
        /// The default and fallback locale.
        /// </summary>
        public const string Default = "en";

        /// <summary>
        /// Longest stored locale code.
        /// </summary>
        public const int MaxLength = 16;

        /// <summary>
        /// Every supported locale code, in the dashboard's order.
        /// </summary>
        public static readonly IReadOnlyList<string> All = new List<string> { "en", "es", "pt", "fr", "it", "de", "zh", "ar", "ru", "ms", "hi", "ja" };

        #endregion

        #region Private-Members

        private static readonly Dictionary<string, string> _Aliases = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "zh-cn", "zh" },
            { "zh-hans", "zh" },
            { "zh-sg", "zh" },
            { "pt-br", "pt" },
            { "pt-pt", "pt" }
        };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Map a BCP 47 tag (for example pt-BR or de_DE) to a supported locale code.
        /// </summary>
        /// <param name="tag">Tag, or null.</param>
        /// <returns>Supported code, or null when the tag names no supported language.</returns>
        public static string? TryNormalize(string? tag)
        {
            if (String.IsNullOrWhiteSpace(tag)) return null;
            string lower = tag.Trim().ToLowerInvariant().Replace('_', '-');
            if (lower.Length > 64) return null;
            if (All.Contains(lower)) return lower;
            if (_Aliases.TryGetValue(lower, out string? alias)) return alias;
            int dash = lower.IndexOf('-');
            string language = dash > 0 ? lower.Substring(0, dash) : lower;
            return All.Contains(language) ? language : null;
        }

        /// <summary>
        /// Map a BCP 47 tag to a supported locale code, falling back to <see cref="Default"/>.
        /// </summary>
        /// <param name="tag">Tag, or null.</param>
        /// <returns>Supported code.</returns>
        public static string Normalize(string? tag)
        {
            return TryNormalize(tag) ?? Default;
        }

        /// <summary>
        /// Pick the supported locale an Accept-Language header prefers most, honoring q weights. Ranges with q=0, the
        /// wildcard, and unsupported languages are ignored.
        /// </summary>
        /// <param name="header">Header value, or null.</param>
        /// <returns>Supported code, or null when the header names no supported language.</returns>
        public static string? FromAcceptLanguage(string? header)
        {
            if (String.IsNullOrWhiteSpace(header)) return null;
            string? best = null;
            double bestWeight = 0;
            string[] ranges = header.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (int i = 0; i < ranges.Length && i < 32; i++)
            {
                string[] parts = ranges[i].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length == 0) continue;
                double weight = 1;
                for (int p = 1; p < parts.Length; p++)
                {
                    if (!parts[p].StartsWith("q=", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!Double.TryParse(parts[p].Substring(2), NumberStyles.Float, CultureInfo.InvariantCulture, out weight)) weight = 0;
                }

                string? code = TryNormalize(parts[0]);
                if (code == null || weight <= 0) continue;
                if (best == null || weight > bestWeight)
                {
                    best = code;
                    bestWeight = weight;
                }
            }

            return best;
        }

        /// <summary>
        /// Whether a locale is written right to left.
        /// </summary>
        /// <param name="code">Locale code.</param>
        /// <returns>True for Arabic.</returns>
        public static bool IsRightToLeft(string? code)
        {
            return Normalize(code) == "ar";
        }

        #endregion
    }
}
