namespace Test.Shared
{
    using System;
    using System.Linq;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Services;

    /// <summary>
    /// Serves both public lists of temporary email domains, filled up to the size the server accepts.
    /// </summary>
    public class FakeDomainListHandler : HttpMessageHandler
    {
        /// <summary>
        /// Lines added to the larger list. Default empty.
        /// </summary>
        public string Extra { get; set; } = String.Empty;

        /// <summary>
        /// Whether requests fail. Default false.
        /// </summary>
        public bool Down { get; set; } = false;

        /// <summary>
        /// Whether the larger list is cut short. Default false.
        /// </summary>
        public bool Short { get; set; } = false;

        /// <summary>
        /// Requests received.
        /// </summary>
        public int Calls { get; private set; } = 0;

        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Down) throw new HttpRequestException("unreachable");
            bool larger = request.RequestUri!.AbsoluteUri == DisposableDomainList.AggregateUrl;
            int lines = larger ? (Short ? 500 : DisposableDomainList.AggregateMinimum) : DisposableDomainList.CommunityMinimum;
            string body = String.Join("\n", Enumerable.Range(0, lines).Select(i => "fill" + i + ".test")) + (larger ? "\n" + Extra : String.Empty);
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(body) });
        }
    }
}
