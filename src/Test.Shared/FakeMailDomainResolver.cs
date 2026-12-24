namespace Test.Shared
{
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;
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

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public Task<MailDomainStatusEnum> ResolveAsync(string domain, CancellationToken token = default)
        {
            return Task.FromResult(Status);
        }

        #endregion
    }
}
