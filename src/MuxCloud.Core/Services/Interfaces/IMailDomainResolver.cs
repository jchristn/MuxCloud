namespace MuxCloud.Core.Services.Interfaces
{
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Enums;

    /// <summary>
    /// Finds out whether a domain can receive email.
    /// Thread safety: implementations are safe to call concurrently.
    /// </summary>
    public interface IMailDomainResolver
    {
        /// <summary>
        /// Look a domain up. Never throws for a DNS failure.
        /// </summary>
        /// <param name="domain">Lower-case ASCII domain.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Status; <see cref="MailDomainStatusEnum.Unknown"/> when DNS did not answer.</returns>
        Task<MailDomainStatusEnum> ResolveAsync(string domain, CancellationToken token = default);
    }
}
