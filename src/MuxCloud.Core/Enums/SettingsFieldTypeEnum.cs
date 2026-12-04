namespace MuxCloud.Core.Enums
{
    /// <summary>
    /// The value type of a runtime setting, as described by the settings field metadata.
    /// </summary>
    public enum SettingsFieldTypeEnum
    {
        /// <summary>
        /// A string.
        /// </summary>
        String = 0,

        /// <summary>
        /// A whole number within the field's minimum and maximum.
        /// </summary>
        Integer = 1,

        /// <summary>
        /// True or false.
        /// </summary>
        Boolean = 2,

        /// <summary>
        /// One of the field's allowed values.
        /// </summary>
        Enum = 3,

        /// <summary>
        /// An array of strings.
        /// </summary>
        StringList = 4,

        /// <summary>
        /// An array of syslog destinations, each with a hostname and a port.
        /// </summary>
        SyslogServerList = 5
    }
}
