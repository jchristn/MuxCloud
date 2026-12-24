namespace MuxCloud.Core.Services
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net.Http;
    using System.Reflection;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Domains of temporary email services. Starts with the list embedded at build time and, when refreshed, uses a merge of
    /// two public lists instead, kept in a file so that a restart does not need the internet. Our own additions and exceptions
    /// apply to both, and major mail providers are never listed, whatever a download contains.
    /// Thread safety: safe to read while one caller refreshes.
    /// </summary>
    public class DisposableDomainList
    {
        #region Public-Members

        /// <summary>
        /// Community list, CC0 1.0.
        /// </summary>
        public const string CommunityUrl = "https://raw.githubusercontent.com/disposable-email-domains/disposable-email-domains/main/disposable_email_blocklist.conf";

        /// <summary>
        /// Aggregated list, MIT License.
        /// </summary>
        public const string AggregateUrl = "https://raw.githubusercontent.com/disposable/disposable-email-domains/master/domains.txt";

        /// <summary>
        /// Fewest domains accepted from <see cref="CommunityUrl"/>. A shorter download is refused as damaged.
        /// </summary>
        public const int CommunityMinimum = 10000;

        /// <summary>
        /// Fewest domains accepted from <see cref="AggregateUrl"/>. A shorter download is refused as damaged.
        /// </summary>
        public const int AggregateMinimum = 60000;

        /// <summary>
        /// Number of domains in use.
        /// </summary>
        public int Count
        {
            get { return _Domains.Count; }
        }

        #endregion

        #region Private-Members

        private const int _MaxDownloadBytes = 20 * 1024 * 1024;
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan _Retry = TimeSpan.FromHours(1);
        private static readonly Regex _Domain = new Regex(@"^[a-z0-9-]+(\.[a-z0-9-]+)+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex _School = new Regex(@"\.(edu|gov|mil)$|\.(ac|gov)\.[a-z]{2}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Lazy<HashSet<string>> _Included = new Lazy<HashSet<string>>(() => Resource("disposable-domains-include.txt"));
        private static readonly Lazy<HashSet<string>> _Excluded = new Lazy<HashSet<string>>(() => Resource("disposable-domains-exclude.txt"));
        private static readonly Lazy<HashSet<string>> _Protected = new Lazy<HashSet<string>>(() => Resource("disposable-domains-protected.txt"));
        private static readonly Lazy<HashSet<string>> _ProtectedParents = new Lazy<HashSet<string>>(() => new HashSet<string>(_Protected.Value.SelectMany(d => Suffixes(d).Skip(1)), StringComparer.Ordinal));
        private static readonly Lazy<HashSet<string>> _Embedded = new Lazy<HashSet<string>>(() => Build(Resource("disposable-email-domains.txt")));
        private readonly HttpMessageHandler? _Handler;
        private readonly string? _File;
        private volatile HashSet<string> _Domains;
        private DateTime _RefreshedUtc = DateTime.MinValue;
        private DateTime _NextAttemptUtc = DateTime.MinValue;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate with the last downloaded copy, or with the embedded list when there is none.
        /// </summary>
        /// <param name="file">File that keeps the downloaded copy, or null to keep it in memory only.</param>
        /// <param name="handler">HTTP handler, or null for the default. Not disposed.</param>
        public DisposableDomainList(string? file = null, HttpMessageHandler? handler = null)
        {
            _File = file;
            _Handler = handler;
            _Domains = _Embedded.Value;
            if (_File == null || !File.Exists(_File)) return;
            try
            {
                HashSet<string> saved = Parse(File.ReadAllText(_File));
                if (saved.Count < AggregateMinimum) return;
                _Domains = Build(saved);
                _RefreshedUtc = File.GetLastWriteTimeUtc(_File);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The embedded list stays in use, and the next refresh writes the file again.
            }
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether a domain or mail server, or a parent of it, is on the list.
        /// </summary>
        /// <param name="domain">Lower-case name, or null.</param>
        /// <returns>True when listed.</returns>
        public bool Contains(string? domain)
        {
            HashSet<string> domains = _Domains;
            return Suffixes(domain).Any(s => domains.Contains(s));
        }

        /// <summary>
        /// Download the public lists when the copy in use is older than the interval. The list in use changes only after both
        /// downloads pass their checks. A failed attempt is not repeated for an hour.
        /// </summary>
        /// <param name="intervalHours">Hours between downloads; 0 or less never downloads.</param>
        /// <param name="nowUtc">Current time, UTC.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when a new copy is in use.</returns>
        /// <exception cref="HttpRequestException">A list could not be downloaded.</exception>
        /// <exception cref="TimeoutException">A list took too long to download.</exception>
        /// <exception cref="InvalidDataException">A download is too short to be the whole list.</exception>
        /// <exception cref="IOException">The new list is in use, but its file could not be written.</exception>
        /// <exception cref="UnauthorizedAccessException">The new list is in use, but its file could not be written.</exception>
        public async Task<bool> RefreshIfDueAsync(int intervalHours, DateTime nowUtc, CancellationToken token = default)
        {
            if (intervalHours <= 0 || nowUtc < _NextAttemptUtc || nowUtc - _RefreshedUtc < TimeSpan.FromHours(intervalHours)) return false;
            _NextAttemptUtc = nowUtc + _Retry;
            HashSet<string> merged;
            using (HttpClient http = new HttpClient(_Handler ?? new SocketsHttpHandler(), _Handler == null) { Timeout = _Timeout, MaxResponseContentBufferSize = _MaxDownloadBytes })
            {
                HashSet<string> community = await DownloadAsync(http, CommunityUrl, CommunityMinimum, token).ConfigureAwait(false);
                merged = await DownloadAsync(http, AggregateUrl, AggregateMinimum, token).ConfigureAwait(false);

                // Accredited schools and governments use these endings, and the larger list contains some of them.
                merged.RemoveWhere(d => _School.IsMatch(d));
                merged.UnionWith(community);
            }

            _Domains = Build(merged);
            _RefreshedUtc = nowUtc;
            if (_File != null) await SaveAsync(_File, merged, token).ConfigureAwait(false);
            return true;
        }

        #endregion

        #region Private-Methods

        private static async Task<HashSet<string>> DownloadAsync(HttpClient http, string url, int minimum, CancellationToken token)
        {
            try
            {
                HashSet<string> domains = Parse(await http.GetStringAsync(url, token).ConfigureAwait(false));
                if (domains.Count < minimum) throw new InvalidDataException("Only " + domains.Count + " domains came from " + url + "; the list in use was kept.");
                return domains;
            }
            catch (OperationCanceledException e) when (!token.IsCancellationRequested)
            {
                throw new TimeoutException("Downloading " + url + " took too long; the list in use was kept.", e);
            }
        }

        private static async Task SaveAsync(string file, HashSet<string> domains, CancellationToken token)
        {
            string? directory = Path.GetDirectoryName(Path.GetFullPath(file));
            if (directory != null) Directory.CreateDirectory(directory);
            string temporary = file + ".tmp";
            await File.WriteAllLinesAsync(temporary, domains.OrderBy(d => d, StringComparer.Ordinal), token).ConfigureAwait(false);
            File.Move(temporary, file, true);
        }

        private static HashSet<string> Build(HashSet<string> listed)
        {
            HashSet<string> domains = new HashSet<string>(listed, StringComparer.Ordinal);
            domains.ExceptWith(_Excluded.Value);
            domains.UnionWith(_Included.Value);
            domains.RemoveWhere(d => _ProtectedParents.Value.Contains(d) || Suffixes(d).Any(s => _Protected.Value.Contains(s)));
            return domains;
        }

        private static HashSet<string> Parse(string text)
        {
            return new HashSet<string>(text.Split('\n').Select(line => line.Trim().ToLowerInvariant()).Where(line => _Domain.IsMatch(line)), StringComparer.Ordinal);
        }

        private static HashSet<string> Resource(string name)
        {
            string resource = "MuxCloud.Core.Resources." + name;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource) ?? throw new InvalidOperationException("The embedded resource " + resource + " is missing."))
            using (StreamReader reader = new StreamReader(stream))
            {
                return Parse(reader.ReadToEnd());
            }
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
