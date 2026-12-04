namespace MuxCloud.Server.ApiDocs
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Text.Json.Serialization;
    using WatsonWebserver.Core.OpenApi;

    /// <summary>
    /// Builds OpenAPI component schemas from the request and response types by reflection, following the server's
    /// JSON rules (<see cref="Http.ServerJson"/>): camelCase or <see cref="JsonPropertyNameAttribute"/> names, enums
    /// as camelCase strings, members marked <see cref="JsonIgnoreCondition.Always"/> left out. Object types become named components
    /// referenced with <c>$ref</c>; a page of T becomes the component <c>TPage</c>.
    /// Thread safety: not thread safe; build the document once at startup.
    /// </summary>
    public class ApiSchemaRegistry
    {
        #region Public-Members

        /// <summary>
        /// Component schemas by name. Never null.
        /// </summary>
        public Dictionary<string, OpenApiSchemaMetadata> Schemas { get; } = new Dictionary<string, OpenApiSchemaMetadata>(StringComparer.Ordinal);

        #endregion

        #region Private-Members

        private readonly NullabilityInfoContext _Nullability = new NullabilityInfoContext();

        #endregion

        #region Public-Methods

        /// <summary>
        /// The schema for a type: a primitive inline, an array of its item, or a reference to a component that is
        /// registered on first use.
        /// </summary>
        /// <param name="type">Type.</param>
        /// <returns>Schema. Never null.</returns>
        /// <exception cref="ArgumentNullException">type is null.</exception>
        public OpenApiSchemaMetadata For(Type type)
        {
            ArgumentNullException.ThrowIfNull(type);
            Type actual = Nullable.GetUnderlyingType(type) ?? type;
            if (actual == typeof(string)) return OpenApiSchemaMetadata.String();
            if (actual == typeof(bool)) return OpenApiSchemaMetadata.Boolean();
            if (actual == typeof(int) || actual == typeof(short) || actual == typeof(byte)) return OpenApiSchemaMetadata.Integer("int32");
            if (actual == typeof(long)) return OpenApiSchemaMetadata.Integer("int64");
            if (actual == typeof(double) || actual == typeof(float) || actual == typeof(decimal)) return OpenApiSchemaMetadata.Number("double");
            if (actual == typeof(DateTime) || actual == typeof(DateTimeOffset)) return OpenApiSchemaMetadata.String("date-time");
            if (actual == typeof(TimeSpan) || actual == typeof(Guid)) return OpenApiSchemaMetadata.String();
            if (actual.IsEnum) return EnumSchema(actual);
            if (IsFreeForm(actual)) return FreeForm();
            Type? item = ItemType(actual);
            if (item != null) return OpenApiSchemaMetadata.CreateArray(For(item));
            if (IsDictionary(actual)) return FreeForm();
            return Reference(actual);
        }

        /// <summary>
        /// The schema of a page of items (<c>{ items, pageNumber, pageSize, totalCount, totalPages }</c>), registered as
        /// the component <c>&lt;Item&gt;Page</c>.
        /// </summary>
        /// <param name="item">Item type.</param>
        /// <returns>Reference schema. Never null.</returns>
        /// <exception cref="ArgumentNullException">item is null.</exception>
        public OpenApiSchemaMetadata PageOf(Type item)
        {
            ArgumentNullException.ThrowIfNull(item);
            string name = item.Name + "Page";
            if (!Schemas.ContainsKey(name))
            {
                OpenApiSchemaMetadata page = new OpenApiSchemaMetadata
                {
                    Type = "object",
                    Description = "A page of " + item.Name + " (REST_API.md \"Lists\").",
                    Properties = new Dictionary<string, OpenApiSchemaMetadata>(StringComparer.Ordinal)
                };
                Schemas[name] = page;
                page.Properties["items"] = OpenApiSchemaMetadata.CreateArray(For(item));
                page.Properties["pageNumber"] = OpenApiSchemaMetadata.Integer("int32");
                page.Properties["pageSize"] = OpenApiSchemaMetadata.Integer("int32");
                page.Properties["totalCount"] = OpenApiSchemaMetadata.Integer("int64");
                page.Properties["totalPages"] = OpenApiSchemaMetadata.Integer("int64");
                page.Required = new List<string> { "items", "pageNumber", "pageSize", "totalCount", "totalPages" };
            }

            return OpenApiSchemaMetadata.CreateRef(name);
        }

        /// <summary>
        /// A free-form JSON object schema.
        /// </summary>
        /// <returns>Schema. Never null.</returns>
        public static OpenApiSchemaMetadata FreeForm()
        {
            return new OpenApiSchemaMetadata { Type = "object" };
        }

        #endregion

        #region Private-Methods

        private OpenApiSchemaMetadata Reference(Type type)
        {
            string name = type.Name;
            if (!Schemas.ContainsKey(name))
            {
                OpenApiSchemaMetadata schema = new OpenApiSchemaMetadata
                {
                    Type = "object",
                    Properties = new Dictionary<string, OpenApiSchemaMetadata>(StringComparer.Ordinal)
                };
                Schemas[name] = schema;
                List<string> required = new List<string>();
                foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (property.GetIndexParameters().Length > 0 || property.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition == JsonIgnoreCondition.Always) continue;
                    JsonPropertyNameAttribute? named = property.GetCustomAttribute<JsonPropertyNameAttribute>();
                    string json = named?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name);
                    OpenApiSchemaMetadata propertySchema = For(property.PropertyType);
                    if (IsNullable(property))
                    {
                        if (propertySchema.Ref == null) propertySchema.Nullable = true;
                    }
                    else if (property.PropertyType.IsValueType)
                    {
                        required.Add(json);
                    }

                    schema.Properties[json] = propertySchema;
                }

                if (required.Count > 0) schema.Required = required;
            }

            return OpenApiSchemaMetadata.CreateRef(name);
        }

        private bool IsNullable(PropertyInfo property)
        {
            if (Nullable.GetUnderlyingType(property.PropertyType) != null) return true;
            if (property.PropertyType.IsValueType) return false;
            return _Nullability.Create(property).ReadState == NullabilityState.Nullable;
        }

        private static OpenApiSchemaMetadata EnumSchema(Type type)
        {
            OpenApiSchemaMetadata schema = OpenApiSchemaMetadata.String();
            schema.Enum = new List<object>();
            foreach (string name in Enum.GetNames(type)) schema.Enum.Add(JsonNamingPolicy.CamelCase.ConvertName(name));
            return schema;
        }

        private static bool IsFreeForm(Type type)
        {
            return type == typeof(object) || typeof(JsonNode).IsAssignableFrom(type) || type == typeof(JsonElement) || type == typeof(JsonDocument);
        }

        private static bool IsDictionary(Type type)
        {
            return typeof(IDictionary).IsAssignableFrom(type) || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>));
        }

        private static Type? ItemType(Type type)
        {
            if (type.IsArray) return type.GetElementType();
            if (!type.IsGenericType || IsDictionary(type)) return null;
            Type definition = type.GetGenericTypeDefinition();
            if (definition == typeof(List<>) || definition == typeof(IList<>) || definition == typeof(IReadOnlyList<>) || definition == typeof(IEnumerable<>) || definition == typeof(ICollection<>) || definition == typeof(IReadOnlyCollection<>) || definition == typeof(HashSet<>))
            {
                return type.GetGenericArguments()[0];
            }

            return null;
        }

        #endregion
    }
}
