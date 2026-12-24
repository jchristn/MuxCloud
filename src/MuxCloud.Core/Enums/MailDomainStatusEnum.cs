namespace MuxCloud.Core.Enums
{
    /// <summary>
    /// Whether a domain can receive email, according to DNS.
    /// </summary>
    public enum MailDomainStatusEnum
    {
        /// <summary>
        /// DNS did not answer, so nothing is known.
        /// </summary>
        Unknown = 0,

        /// <summary>
        /// The domain has a mail exchanger or an address record.
        /// </summary>
        Deliverable = 1,

        /// <summary>
        /// The domain does not exist, publishes a null MX record, or has neither a mail exchanger nor an address.
        /// </summary>
        Undeliverable = 2
    }
}
