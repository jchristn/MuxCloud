namespace MuxCloud.Core.Enums
{
    /// <summary>
    /// The format a string setting (or each string in a list setting) must have.
    /// </summary>
    public enum SettingsTextFormatEnum
    {
        /// <summary>
        /// Any value, including empty.
        /// </summary>
        Any = 0,

        /// <summary>
        /// Any non-blank value.
        /// </summary>
        NotBlank = 1,

        /// <summary>
        /// An absolute http or https URL.
        /// </summary>
        Url = 2,

        /// <summary>
        /// An email address.
        /// </summary>
        Email = 3,

        /// <summary>
        /// A host name or IP address without spaces or slashes.
        /// </summary>
        Hostname = 4,

        /// <summary>
        /// A signing key of at least 32 characters.
        /// </summary>
        SigningKey = 5
    }
}
