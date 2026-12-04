namespace MuxCloud.Server.Http
{
    using System;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Settings;

    /// <summary>
    /// Identifies the calling client from <c>X-Mux-Client</c> (<c>web/&lt;version&gt;</c> or <c>mobile/&lt;version&gt;</c>)
    /// and retires clients older than the configured minimums with 426 ClientUpgradeRequired. A missing or malformed
    /// header counts as an unidentified 2.0.0 client. Minimums are read from settings on every check, so a settings
    /// reload applies immediately.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class ClientVersionPolicy
    {
        #region Public-Members

        /// <summary>
        /// Request header naming the client and its version.
        /// </summary>
        public const string Header = "X-Mux-Client";

        /// <summary>
        /// Client kind of the web dashboard.
        /// </summary>
        public const string Web = "web";

        /// <summary>
        /// Client kind of the mobile app.
        /// </summary>
        public const string Mobile = "mobile";

        /// <summary>
        /// Client kind of a request without a recognized header.
        /// </summary>
        public const string Unidentified = "unidentified";

        /// <summary>
        /// Version assumed when the header is absent or malformed.
        /// </summary>
        public const string AssumedVersion = "2.0.0";

        #endregion

        #region Private-Members

        private readonly MuxCloudSettings _Settings;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="settings">Settings; <see cref="MuxCloudSettings.Clients"/> holds the minimums.</param>
        /// <exception cref="ArgumentNullException">settings is null.</exception>
        public ClientVersionPolicy(MuxCloudSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            _Settings = settings;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Set <see cref="RequestContext.ClientKind"/> and <see cref="RequestContext.ClientVersion"/> from the header.
        /// </summary>
        /// <param name="header">X-Mux-Client value, or null.</param>
        /// <param name="rc">Request context.</param>
        /// <exception cref="ArgumentNullException">rc is null.</exception>
        public static void Identify(string? header, RequestContext rc)
        {
            ArgumentNullException.ThrowIfNull(rc);
            rc.ClientKind = Unidentified;
            rc.ClientVersion = AssumedVersion;
            if (String.IsNullOrWhiteSpace(header)) return;
            string first = header.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            int slash = first.IndexOf('/', StringComparison.Ordinal);
            if (slash <= 0 || slash == first.Length - 1) return;
            string version = first.Substring(slash + 1);
            if (ParseVersion(version) == null) return;
            string kind = first.Substring(0, slash).ToLowerInvariant();
            rc.ClientKind = kind == Web || kind == Mobile ? kind : Unidentified;
            rc.ClientVersion = version;
        }

        /// <summary>
        /// Whether a path is subject to the version check: the REST API, except health and the machine routes (enroll
        /// and sign-out), which machines call without the header. WebSockets are not checked because browsers cannot set
        /// request headers on them; a retired client is stopped by its REST calls.
        /// </summary>
        /// <param name="path">Request path without the query.</param>
        /// <returns>True when checked.</returns>
        public static bool AppliesTo(string path)
        {
            if (String.IsNullOrEmpty(path)) return false;
            if (!path.StartsWith("/v3.0/api/", StringComparison.OrdinalIgnoreCase)) return false;
            string rest = path.Substring("/v3.0/api/".Length).TrimEnd('/');
            return !rest.Equals("health", StringComparison.OrdinalIgnoreCase)
                && !rest.Equals("machines/enroll", StringComparison.OrdinalIgnoreCase)
                && !rest.Equals("machines/sign-out", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// The 426 failure for a client below its minimum, or null when the client is accepted.
        /// </summary>
        /// <param name="rc">Request context with the client identified.</param>
        /// <returns>Exception to send, or null.</returns>
        /// <exception cref="ArgumentNullException">rc is null.</exception>
        public ClientUpgradeRequiredException? Check(RequestContext rc)
        {
            ArgumentNullException.ThrowIfNull(rc);
            ClientSettings clients = _Settings.Clients;
            string minimum = rc.ClientKind == Web ? clients.MinimumWebVersion : rc.ClientKind == Mobile ? clients.MinimumMobileVersion : clients.MinimumUnidentifiedVersion;
            Version? required = ParseVersion(minimum);
            Version? actual = ParseVersion(rc.ClientVersion) ?? ParseVersion(AssumedVersion);
            if (required == null || actual == null || actual >= required) return null;
            string message = rc.ClientKind == Mobile
                ? "This version of the Mux Cloud app is no longer supported. Update the app to " + minimum + " or later."
                : rc.ClientKind == Web
                    ? "This page is out of date. Reload to get Mux Cloud " + minimum + " or later."
                    : "This client is no longer supported. Update to Mux Cloud " + minimum + " or later.";
            return new ClientUpgradeRequiredException(rc.ClientKind, minimum, message);
        }

        /// <summary>
        /// Parse the numeric core of a version such as 3.0.0 or 3.1.0-beta.2 (major, minor, and optional patch).
        /// </summary>
        /// <param name="value">Version text.</param>
        /// <returns>Version, or null when blank or malformed.</returns>
        public static Version? ParseVersion(string? value)
        {
            if (String.IsNullOrWhiteSpace(value)) return null;
            string core = value.Trim();
            int cut = core.IndexOfAny(new[] { '-', '+' });
            if (cut >= 0) core = core.Substring(0, cut);
            string[] parts = core.Split('.');
            if (parts.Length < 2 || parts.Length > 3) return null;
            int[] numbers = new int[3];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!Int32.TryParse(parts[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out numbers[i])) return null;
            }

            return new Version(numbers[0], numbers[1], numbers[2]);
        }

        #endregion
    }
}
