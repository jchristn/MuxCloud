namespace MuxCloud.Server.Http
{
    using System;
    using System.Globalization;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Security;
    using MuxCloud.Server.Tunnel;
    using WatsonWebserver.Core;

    /// <summary>
    /// API key credential authentication. A request presents x-access-key with either x-secret-key (direct), or x-date,
    /// x-nonce, and x-signature (signed): the signature is base64 HMAC-SHA256, keyed with the secret key, over
    /// METHOD, path, query string (without ?), x-date, x-nonce, and the lowercase hex SHA-256 of the body, joined by
    /// newlines. A signed request must be within <see cref="SkewSeconds"/> of the server clock and its nonce is accepted
    /// once. Requests with an Origin header (browsers) are never authenticated by credential.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class CredentialAuthenticator
    {
        #region Public-Members

        /// <summary>
        /// Access key header.
        /// </summary>
        public const string AccessKeyHeader = "x-access-key";

        /// <summary>
        /// Secret key header (direct authentication).
        /// </summary>
        public const string SecretKeyHeader = "x-secret-key";

        /// <summary>
        /// Request time header (signed requests): ISO 8601 UTC, for example 2026-12-03T10:00:00Z.
        /// </summary>
        public const string DateHeader = "x-date";

        /// <summary>
        /// Nonce header (signed requests): 16 to 128 characters, used once.
        /// </summary>
        public const string NonceHeader = "x-nonce";

        /// <summary>
        /// Signature header (signed requests).
        /// </summary>
        public const string SignatureHeader = "x-signature";

        /// <summary>
        /// Largest difference, in seconds, between x-date and the server clock.
        /// </summary>
        public const int SkewSeconds = 300;

        #endregion

        #region Private-Members

        private readonly MuxCloudServer _Server;
        private readonly ReplayCache _Nonces = new ReplayCache { Window = TimeSpan.FromSeconds(SkewSeconds * 2) };

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <exception cref="ArgumentNullException">server is null.</exception>
        public CredentialAuthenticator(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Authenticate a request that carries x-access-key.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <returns>Principal, or null when the credential or proof is wrong, stale, replayed, or sent by a browser.</returns>
        /// <exception cref="ArgumentNullException">ctx is null.</exception>
        public async Task<AuthenticatedPrincipal?> AuthenticateAsync(HttpContextBase ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            string? accessKey = ctx.Request.RetrieveHeaderValue(AccessKeyHeader);
            if (String.IsNullOrWhiteSpace(accessKey)) return null;
            if (!String.IsNullOrEmpty(ctx.Request.RetrieveHeaderValue("Origin"))) return null;
            string? secret = ctx.Request.RetrieveHeaderValue(SecretKeyHeader);
            if (!String.IsNullOrEmpty(secret))
            {
                return await _Server.Credentials.AuthenticateAsync(accessKey, (string actual) => SecretHash.FixedTimeEquals(actual, secret), ctx.Token).ConfigureAwait(false);
            }

            string? date = ctx.Request.RetrieveHeaderValue(DateHeader);
            string? nonce = ctx.Request.RetrieveHeaderValue(NonceHeader);
            string? signature = ctx.Request.RetrieveHeaderValue(SignatureHeader);
            if (String.IsNullOrEmpty(date) || String.IsNullOrEmpty(nonce) || String.IsNullOrEmpty(signature)) return null;
            if (nonce.Length < 16 || nonce.Length > 128) return null;
            if (!DateTime.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime when)) return null;
            if (Math.Abs((DateTime.UtcNow - when).TotalSeconds) > SkewSeconds) return null;
            byte[] body = await ctx.Request.ReadBodyAsync(ctx.Token).ConfigureAwait(false) ?? Array.Empty<byte>();
            string canonical = Canonical(ctx.Request.Method.ToString(), ctx.Request.Url.RawWithoutQuery ?? String.Empty, ctx.Request.Query.Querystring ?? String.Empty, date, nonce, body);
            AuthenticatedPrincipal? principal = await _Server.Credentials.AuthenticateAsync(accessKey, (string actual) => SecretHash.FixedTimeEquals(Sign(actual, canonical), signature), ctx.Token).ConfigureAwait(false);
            if (principal == null || !_Nonces.TryAdd(accessKey + "|" + nonce)) return null;
            return principal;
        }

        /// <summary>
        /// The string a signed request signs.
        /// </summary>
        /// <param name="method">HTTP method, uppercase.</param>
        /// <param name="path">Path without the query string.</param>
        /// <param name="query">Query string without the leading ?, or empty.</param>
        /// <param name="date">x-date value.</param>
        /// <param name="nonce">x-nonce value.</param>
        /// <param name="body">Body bytes.</param>
        /// <returns>Canonical string.</returns>
        public static string Canonical(string method, string path, string query, string date, string nonce, byte[] body)
        {
            string bodyHash = Convert.ToHexString(SHA256.HashData(body ?? Array.Empty<byte>())).ToLowerInvariant();
            return (method ?? String.Empty).ToUpperInvariant() + "\n" + path + "\n" + (query ?? String.Empty).TrimStart('?') + "\n" + date + "\n" + nonce + "\n" + bodyHash;
        }

        /// <summary>
        /// Sign a canonical string with a secret key.
        /// </summary>
        /// <param name="secretKey">Secret key.</param>
        /// <param name="canonical">Canonical string.</param>
        /// <returns>Base64 HMAC-SHA256.</returns>
        public static string Sign(string secretKey, string canonical)
        {
            return Convert.ToBase64String(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secretKey ?? String.Empty), Encoding.UTF8.GetBytes(canonical ?? String.Empty)));
        }

        #endregion
    }
}
