namespace MuxCloud.Server.ApiDocs
{
    using System;

    /// <summary>
    /// A query parameter a route reads beside the list parameters, for the OpenAPI document.
    /// Thread safety: immutable.
    /// </summary>
    public class ApiFilter
    {
        #region Public-Members

        /// <summary>
        /// Query parameter name. Never null.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// JSON schema type: string, integer, number, or boolean. Never null.
        /// </summary>
        public string Type { get; }

        /// <summary>
        /// JSON schema format (for example date-time), or null.
        /// </summary>
        public string? Format { get; }

        /// <summary>
        /// What the filter matches. Never null.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Whether the route refuses a request without the parameter.
        /// </summary>
        public bool Required { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="name">Query parameter name.</param>
        /// <param name="type">JSON schema type.</param>
        /// <param name="description">What the filter matches.</param>
        /// <param name="format">JSON schema format, or null.</param>
        /// <param name="required">Whether the parameter is required.</param>
        /// <exception cref="ArgumentNullException">name, type, or description is null.</exception>
        public ApiFilter(string name, string type, string description, string? format = null, bool required = false)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(type);
            ArgumentNullException.ThrowIfNull(description);
            Name = name;
            Type = type;
            Description = description;
            Format = format;
            Required = required;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// A string filter.
        /// </summary>
        /// <param name="name">Query parameter name.</param>
        /// <param name="description">What the filter matches.</param>
        /// <returns>Filter.</returns>
        public static ApiFilter Text(string name, string description)
        {
            return new ApiFilter(name, "string", description);
        }

        /// <summary>
        /// A boolean filter (true or false).
        /// </summary>
        /// <param name="name">Query parameter name.</param>
        /// <param name="description">What the filter matches.</param>
        /// <returns>Filter.</returns>
        public static ApiFilter Flag(string name, string description)
        {
            return new ApiFilter(name, "boolean", description);
        }

        /// <summary>
        /// A 32-bit integer filter.
        /// </summary>
        /// <param name="name">Query parameter name.</param>
        /// <param name="description">What the filter matches.</param>
        /// <returns>Filter.</returns>
        public static ApiFilter Integer(string name, string description)
        {
            return new ApiFilter(name, "integer", description, "int32");
        }

        /// <summary>
        /// A floating point filter.
        /// </summary>
        /// <param name="name">Query parameter name.</param>
        /// <param name="description">What the filter matches.</param>
        /// <returns>Filter.</returns>
        public static ApiFilter Number(string name, string description)
        {
            return new ApiFilter(name, "number", description, "double");
        }

        #endregion
    }
}
