namespace Test.Shared
{
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
    using MuxCloud.Core.Services;
    using MuxCloud.Core.Services.Interfaces;

    /// <summary>
    /// Mail domain resolver that answers without DNS.
    /// </summary>
    public class FakeMailDomainResolver : IMailDomainResolver
    {
        #region Public-Members

        /// <summary>
        /// Answer for every domain. Default Deliverable.
        /// </summary>
        public MailDomainStatusEnum Status { get; set; } = MailDomainStatusEnum.Deliverable;

        /// <summary>
        /// Mail server of every domain, or null for none. Default null.
        /// </summary>
        public string? Exchange { get; set; } = null;

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public Task<MailDomainLookup> ResolveAsync(string domain, CancellationToken token = default)
        {
            MailDomainLookup lookup = new MailDomainLookup { Status = Status };
            if (Exchange != null) lookup.Exchanges.Add(Exchange);
            return Task.FromResult(lookup);
        }

        #endregion
    }
}
