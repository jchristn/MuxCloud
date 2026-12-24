namespace MuxCloud.Core.Services.Implementations
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using DnsClient;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Services.Interfaces;

    /// <summary>
    /// Looks up MX records, then address records (RFC 5321 section 5.1), with the machine's own DNS servers. A null MX record
    /// (RFC 7505) means the domain takes no mail.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class DnsMailDomainResolver : IMailDomainResolver
    {
        #region Private-Members

        private readonly LookupClient _Client;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        public DnsMailDomainResolver()
        {
            _Client = new LookupClient(new LookupClientOptions { Timeout = TimeSpan.FromSeconds(3), Retries = 1, UseCache = true, ThrowDnsErrors = false });
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public async Task<MailDomainLookup> ResolveAsync(string domain, CancellationToken token = default)
        {
            if (String.IsNullOrWhiteSpace(domain)) return new MailDomainLookup { Status = MailDomainStatusEnum.Undeliverable };
            string name = domain.TrimEnd('.') + ".";
            try
            {
                IDnsQueryResponse mx = await _Client.QueryAsync(name, QueryType.MX, QueryClass.IN, token).ConfigureAwait(false);
                if (mx.Header.ResponseCode == DnsHeaderResponseCode.NotExistentDomain) return new MailDomainLookup { Status = MailDomainStatusEnum.Undeliverable };
                if (mx.HasError) return new MailDomainLookup { Status = MailDomainStatusEnum.Unknown };
                if (mx.Answers.MxRecords().Any())
                {
                    List<string> exchanges = mx.Answers.MxRecords().Select(r => r.Exchange.Value.TrimEnd('.').ToLowerInvariant()).Where(e => e.Length > 0).ToList();
                    return new MailDomainLookup { Status = exchanges.Count > 0 ? MailDomainStatusEnum.Deliverable : MailDomainStatusEnum.Undeliverable, Exchanges = exchanges };
                }

                foreach (QueryType type in new[] { QueryType.A, QueryType.AAAA })
                {
                    IDnsQueryResponse address = await _Client.QueryAsync(name, type, QueryClass.IN, token).ConfigureAwait(false);
                    if (address.HasError) return new MailDomainLookup { Status = MailDomainStatusEnum.Unknown };
                    if (address.Answers.AddressRecords().Any()) return new MailDomainLookup { Status = MailDomainStatusEnum.Deliverable };
                }

                return new MailDomainLookup { Status = MailDomainStatusEnum.Undeliverable };
            }
            catch (Exception e) when (!token.IsCancellationRequested && (e is DnsResponseException || e is OperationCanceledException || e is System.Net.Sockets.SocketException || e is InvalidOperationException || e is ArgumentException))
            {
                return new MailDomainLookup { Status = MailDomainStatusEnum.Unknown };
            }
        }

        #endregion
    }
}
