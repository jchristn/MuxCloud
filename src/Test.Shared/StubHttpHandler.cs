namespace Test.Shared
{
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// HTTP handler that answers every request with one body, or fails when the body is null.
    /// </summary>
    public class StubHttpHandler : HttpMessageHandler
    {
        #region Public-Members

        /// <summary>
        /// Response body; null fails the request. Default null.
        /// </summary>
        public string? Body { get; set; } = null;

        /// <summary>
        /// Body of the latest request.
        /// </summary>
        public string? LastRequest { get; private set; } = null;

        #endregion

        #region Private-Methods

        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (Body == null) throw new HttpRequestException("unreachable");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Body) };
        }

        #endregion
    }
}
