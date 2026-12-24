namespace MuxCloud.Core.Services.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Services.Interfaces;

    /// <summary>
    /// Verifies Cloudflare Turnstile tokens. The visitor's IP address is not sent.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class TurnstileCaptchaVerifier : ICaptchaVerifier, IDisposable
    {
        #region Private-Members

        private static readonly Uri _Endpoint = new Uri("https://challenges.cloudflare.com/turnstile/v0/siteverify");
        private readonly HttpClient _Http;
        private bool _Disposed = false;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="handler">HTTP handler, or null for the default. Disposed with this object.</param>
        public TurnstileCaptchaVerifier(HttpMessageHandler? handler = null)
        {
            _Http = new HttpClient(handler ?? new SocketsHttpHandler()) { Timeout = TimeSpan.FromSeconds(5) };
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public async Task<CaptchaStatusEnum> VerifyAsync(string secretKey, string response, string action, IReadOnlyCollection<string> hostnames, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(secretKey);
            ArgumentNullException.ThrowIfNull(response);
            ArgumentNullException.ThrowIfNull(action);
            ArgumentNullException.ThrowIfNull(hostnames);
            try
            {
                using (FormUrlEncodedContent form = new FormUrlEncodedContent(new Dictionary<string, string> { { "secret", secretKey }, { "response", response } }))
                using (HttpResponseMessage answer = await _Http.PostAsync(_Endpoint, form, token).ConfigureAwait(false))
                using (JsonDocument document = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(token).ConfigureAwait(false)))
                {
                    return Read(document.RootElement, action, hostnames);
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is JsonException || (e is OperationCanceledException && !token.IsCancellationRequested))
            {
                return CaptchaStatusEnum.Unavailable;
            }
        }

        /// <summary>
        /// Dispose.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        #endregion

        #region Private-Methods

        /// <summary>
        /// Dispose.
        /// </summary>
        /// <param name="disposing">True from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            if (disposing) _Http.Dispose();
            _Disposed = true;
        }

        private static CaptchaStatusEnum Read(JsonElement body, string action, IReadOnlyCollection<string> hostnames)
        {
            if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("success", out JsonElement success)) return CaptchaStatusEnum.Unavailable;
            if (success.ValueKind != JsonValueKind.True)
            {
                List<string> errors = Errors(body);
                if (errors.Contains("invalid-input-secret") || errors.Contains("missing-input-secret")) return CaptchaStatusEnum.InvalidSecret;
                return errors.Contains("internal-error") ? CaptchaStatusEnum.Unavailable : CaptchaStatusEnum.Rejected;
            }

            // Cloudflare's public test keys accept any token and name neither our host nor our form.
            if (body.TryGetProperty("metadata", out JsonElement metadata) && metadata.ValueKind == JsonValueKind.Object && metadata.TryGetProperty("result_with_testing_key", out JsonElement testing) && testing.ValueKind == JsonValueKind.True) return CaptchaStatusEnum.Accepted;
            return Text(body, "action") == action && hostnames.Contains(Text(body, "hostname"), StringComparer.OrdinalIgnoreCase) ? CaptchaStatusEnum.Accepted : CaptchaStatusEnum.Rejected;
        }

        private static List<string> Errors(JsonElement body)
        {
            if (!body.TryGetProperty("error-codes", out JsonElement codes) || codes.ValueKind != JsonValueKind.Array) return new List<string>();
            return codes.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.String).Select(c => c.GetString()!).ToList();
        }

        private static string Text(JsonElement body, string name)
        {
            return body.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : String.Empty;
        }

        #endregion
    }
}
