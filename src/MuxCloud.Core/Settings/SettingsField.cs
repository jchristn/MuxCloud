namespace MuxCloud.Core.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json;
    using MuxCloud.Core.Enums;

    /// <summary>
    /// One runtime setting: its path, type, range, format, whether it is secret, and when a change takes effect, plus
    /// typed access to its value. Values are normalized: <see cref="SettingsFieldTypeEnum.Integer"/> is a long,
    /// <see cref="SettingsFieldTypeEnum.Enum"/> is the camelCase name from <see cref="AllowedValues"/>,
    /// <see cref="SettingsFieldTypeEnum.StringList"/> is a List of string, and
    /// <see cref="SettingsFieldTypeEnum.SyslogServerList"/> is a List of <see cref="SyslogServerSettings"/>.
    /// Thread safety: immutable after construction; <see cref="Read"/> and <see cref="Write"/> touch the settings object
    /// passed in and are as safe as that object.
    /// </summary>
    public sealed class SettingsField
    {
        #region Public-Members

        /// <summary>
        /// Setting path in camelCase, matching the JSON of GET /v3.0/api/admin/settings, for example auth.accessTokenMinutes.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Top-level section, the first segment of <see cref="Path"/>, for example auth.
        /// </summary>
        public string Section { get; }

        /// <summary>
        /// Value type.
        /// </summary>
        public SettingsFieldTypeEnum Type { get; }

        /// <summary>
        /// When a saved change takes effect.
        /// </summary>
        public SettingsApplyModeEnum ApplyMode { get; }

        /// <summary>
        /// Whether the value is secret. Secrets are never returned; reads show "(set)" or "(not set)".
        /// </summary>
        public bool Secret { get; }

        /// <summary>
        /// Smallest allowed value for integers, or null.
        /// </summary>
        public long? Minimum { get; }

        /// <summary>
        /// Largest allowed value for integers, or null.
        /// </summary>
        public long? Maximum { get; }

        /// <summary>
        /// Allowed values for enums (camelCase); empty for other types. Never null.
        /// </summary>
        public IReadOnlyList<string> AllowedValues { get; }

        /// <summary>
        /// Format for strings and string lists.
        /// </summary>
        public SettingsTextFormatEnum Format { get; }

        /// <summary>
        /// Environment variable that overrides the field, or null when none does.
        /// </summary>
        public string? EnvironmentVariable { get; }

        /// <summary>
        /// Short English description. Never null.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Mask shown in place of a secret that has a value.
        /// </summary>
        public const string SecretSetMask = "(set)";

        /// <summary>
        /// Mask shown in place of a secret that is empty.
        /// </summary>
        public const string SecretNotSetMask = "(not set)";

        #endregion

        #region Private-Members

        private static readonly JsonSerializerOptions _CompareOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        private readonly Func<MuxCloudSettings, object?> _Getter;
        private readonly Action<MuxCloudSettings, object?> _Setter;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="path">camelCase path with at least two segments.</param>
        /// <param name="type">Value type.</param>
        /// <param name="applyMode">When a change takes effect.</param>
        /// <param name="getter">Reads the normalized value.</param>
        /// <param name="setter">Writes a normalized value.</param>
        /// <param name="description">Description.</param>
        /// <param name="secret">Whether the value is secret.</param>
        /// <param name="minimum">Integer minimum, or null.</param>
        /// <param name="maximum">Integer maximum, or null.</param>
        /// <param name="allowedValues">Enum values, or null.</param>
        /// <param name="format">String format.</param>
        /// <param name="environmentVariable">Overriding environment variable, or null.</param>
        /// <exception cref="ArgumentException">path has fewer than two segments.</exception>
        /// <exception cref="ArgumentNullException">getter or setter is null.</exception>
        public SettingsField(
            string path,
            SettingsFieldTypeEnum type,
            SettingsApplyModeEnum applyMode,
            Func<MuxCloudSettings, object?> getter,
            Action<MuxCloudSettings, object?> setter,
            string description,
            bool secret = false,
            long? minimum = null,
            long? maximum = null,
            IReadOnlyList<string>? allowedValues = null,
            SettingsTextFormatEnum format = SettingsTextFormatEnum.Any,
            string? environmentVariable = null)
        {
            if (String.IsNullOrWhiteSpace(path) || path.IndexOf('.', StringComparison.Ordinal) < 1) throw new ArgumentException("A settings path needs a section and a name.", nameof(path));
            Path = path;
            Section = path.Substring(0, path.IndexOf('.', StringComparison.Ordinal));
            Type = type;
            ApplyMode = applyMode;
            _Getter = getter ?? throw new ArgumentNullException(nameof(getter));
            _Setter = setter ?? throw new ArgumentNullException(nameof(setter));
            Description = description ?? String.Empty;
            Secret = secret;
            Minimum = minimum;
            Maximum = maximum;
            AllowedValues = allowedValues ?? new List<string>();
            Format = format;
            EnvironmentVariable = environmentVariable;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read the normalized value.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <returns>Value.</returns>
        /// <exception cref="ArgumentNullException">settings is null.</exception>
        public object? Read(MuxCloudSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            return _Getter(settings);
        }

        /// <summary>
        /// Write a normalized value (as produced by <see cref="Parse"/>).
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <param name="value">Value.</param>
        /// <exception cref="ArgumentNullException">settings is null.</exception>
        public void Write(MuxCloudSettings settings, object? value)
        {
            ArgumentNullException.ThrowIfNull(settings);
            _Setter(settings, value);
        }

        /// <summary>
        /// Whether two normalized values are equal.
        /// </summary>
        /// <param name="a">First value.</param>
        /// <param name="b">Second value.</param>
        /// <returns>True when equal.</returns>
        public static bool ValuesEqual(object? a, object? b)
        {
            return JsonSerializer.Serialize(a, _CompareOptions) == JsonSerializer.Serialize(b, _CompareOptions);
        }

        /// <summary>
        /// Whether a JSON value is one of the secret masks.
        /// </summary>
        /// <param name="element">JSON value.</param>
        /// <returns>True for "(set)" and "(not set)".</returns>
        public static bool IsMask(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.String) return false;
            string? text = element.GetString();
            return text == SecretSetMask || text == SecretNotSetMask;
        }

        /// <summary>
        /// Parse and validate a JSON value for this field.
        /// </summary>
        /// <param name="element">JSON value.</param>
        /// <param name="value">Normalized value when valid, otherwise null.</param>
        /// <returns>Null when valid, otherwise the error.</returns>
        public SettingsFieldError? Parse(JsonElement element, out object? value)
        {
            value = null;
            switch (Type)
            {
                case SettingsFieldTypeEnum.Integer:
                    if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt64(out long number)) return Error("InvalidType", "must be a whole number");
                    value = number;
                    return Check(value);
                case SettingsFieldTypeEnum.Boolean:
                    if (element.ValueKind != JsonValueKind.True && element.ValueKind != JsonValueKind.False) return Error("InvalidType", "must be true or false");
                    value = element.GetBoolean();
                    return null;
                case SettingsFieldTypeEnum.Enum:
                    string? name = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
                    string? match = name == null ? null : AllowedValues.FirstOrDefault(v => String.Equals(v, name, StringComparison.OrdinalIgnoreCase));
                    if (match == null) return Error("InvalidValue", "must be one of " + String.Join(", ", AllowedValues));
                    value = match;
                    return null;
                case SettingsFieldTypeEnum.StringList:
                    if (element.ValueKind != JsonValueKind.Array) return Error("InvalidType", "must be an array of strings");
                    List<string> items = new List<string>();
                    foreach (JsonElement item in element.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.String) return Error("InvalidType", "must be an array of strings");
                        items.Add((item.GetString() ?? String.Empty).Trim());
                    }

                    value = items;
                    return Check(value);
                case SettingsFieldTypeEnum.SyslogServerList:
                    return ParseSyslog(element, out value);
                default:
                    if (element.ValueKind != JsonValueKind.String) return Error("InvalidType", "must be a string");
                    value = element.GetString() ?? String.Empty;
                    return Check(value);
            }
        }

        /// <summary>
        /// Validate a normalized value against the field's range and format.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Null when valid, otherwise the error.</returns>
        public SettingsFieldError? Check(object? value)
        {
            if (value is long number)
            {
                if ((Minimum.HasValue && number < Minimum.Value) || (Maximum.HasValue && number > Maximum.Value))
                {
                    return Error("OutOfRange", "must be between " + Minimum?.ToString(CultureInfo.InvariantCulture) + " and " + Maximum?.ToString(CultureInfo.InvariantCulture));
                }

                return null;
            }

            if (value is string text)
            {
                if (Format != SettingsTextFormatEnum.Any && String.IsNullOrWhiteSpace(text)) return Error("Required", "must not be empty");
                string? problem = FormatProblem(text);
                return problem == null ? null : Error("InvalidValue", problem);
            }

            if (value is List<string> list)
            {
                foreach (string item in list)
                {
                    string? problem = String.IsNullOrWhiteSpace(item) ? "must not contain empty entries" : FormatProblem(item);
                    if (problem != null) return Error("InvalidValue", problem + " ('" + item + "')");
                }
            }

            return null;
        }

        #endregion

        #region Private-Methods

        private SettingsFieldError Error(string code, string problem)
        {
            return new SettingsFieldError(Path, code, Path + " " + problem + ".");
        }

        private SettingsFieldError? ParseSyslog(JsonElement element, out object? value)
        {
            value = null;
            if (element.ValueKind != JsonValueKind.Array) return Error("InvalidType", "must be an array of { hostname, port } objects");
            List<SyslogServerSettings> servers = new List<SyslogServerSettings>();
            foreach (JsonElement item in element.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) return Error("InvalidType", "must be an array of { hostname, port } objects");
                string hostname = String.Empty;
                long port = 514;
                foreach (JsonProperty property in item.EnumerateObject())
                {
                    if (String.Equals(property.Name, "hostname", StringComparison.OrdinalIgnoreCase))
                    {
                        if (property.Value.ValueKind != JsonValueKind.String) return Error("InvalidType", "hostname must be a string");
                        hostname = (property.Value.GetString() ?? String.Empty).Trim();
                    }
                    else if (String.Equals(property.Name, "port", StringComparison.OrdinalIgnoreCase))
                    {
                        if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt64(out port)) return Error("InvalidType", "port must be a whole number");
                    }
                }

                if (String.IsNullOrWhiteSpace(hostname) || hostname.Any(Char.IsWhiteSpace)) return Error("InvalidValue", "hostname must be a host name or IP address");
                if (port < 1 || port > 65535) return Error("OutOfRange", "port must be between 1 and 65535");
                servers.Add(new SyslogServerSettings { Hostname = hostname, Port = (int)port });
            }

            value = servers;
            return null;
        }

        private string? FormatProblem(string text)
        {
            switch (Format)
            {
                case SettingsTextFormatEnum.Url:
                    bool url = Uri.TryCreate(text.Trim(), UriKind.Absolute, out Uri? uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
                    return url ? null : "must be an absolute http or https URL";
                case SettingsTextFormatEnum.Email:
                    string email = text.Trim();
                    int at = email.IndexOf('@', StringComparison.Ordinal);
                    bool valid = at > 0 && at == email.LastIndexOf('@') && at < email.Length - 1 && !email.Any(Char.IsWhiteSpace);
                    return valid ? null : "must be an email address";
                case SettingsTextFormatEnum.Hostname:
                    return text.Trim().Any(c => Char.IsWhiteSpace(c) || c == '/') ? "must be a host name or IP address" : null;
                case SettingsTextFormatEnum.SigningKey:
                    return text.Length < 32 ? "must be at least 32 characters" : null;
                default:
                    return null;
            }
        }

        #endregion
    }
}
