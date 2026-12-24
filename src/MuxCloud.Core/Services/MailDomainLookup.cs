namespace MuxCloud.Core.Services
{
    using System.Collections.Generic;
    using MuxCloud.Core.Enums;

    /// <summary>
    /// What DNS says about the mail of a domain.
    /// Thread safety: not safe to change while shared.
    /// </summary>
    public class MailDomainLookup
    {
        /// <summary>
        /// Whether the domain can receive email. Default Unknown.
        /// </summary>
        public MailDomainStatusEnum Status { get; set; } = MailDomainStatusEnum.Unknown;

        /// <summary>
        /// Lower-case host names of the domain's mail exchangers, without a trailing dot. Empty when it has none or DNS did
        /// not answer. Never null.
        /// </summary>
        public List<string> Exchanges
        {
            get => _Exchanges;
            set => _Exchanges = value ?? new List<string>();
        }

        private List<string> _Exchanges = new List<string>();
    }
}
