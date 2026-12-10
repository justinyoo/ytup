using System.ComponentModel;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace YouTubeUpload.Core.Metadata;

/// <summary>
/// Generates the JSON Schema for metadata files from <see cref="VideoMetadata"/>.
/// </summary>
public static class MetadataSchema
{
    private const string DraftUri = "http://json-schema.org/draft-07/schema#";

    private static readonly JsonSerializerOptions OutputOptions = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static JsonObject Create()
    {
        var exporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = Annotate,
        };

        var exported = MetadataJsonContext.Default.VideoMetadata.GetJsonSchemaAsNode(exporterOptions).AsObject();

        var schema = new JsonObject
        {
            ["$schema"] = DraftUri,
            ["title"] = $"{AppInfo.Name} metadata",
        };

        foreach (var (key, value) in exported.ToList())
        {
            exported.Remove(key);
            if (key == "description")
            {
                schema.Insert(2, key, value);
                continue;
            }

            schema[key] = value;
        }

        return schema;
    }

    /// <summary>Returns the schema as indented JSON with LF line endings and a trailing newline.</summary>
    public static string CreateJson() => Create().ToJsonString(OutputOptions) + "\n";

    private static JsonNode Annotate(JsonSchemaExporterContext context, JsonNode schema)
    {
        if (schema is not JsonObject node)
        {
            return schema;
        }

        var provider = context.PropertyInfo?.AttributeProvider;
        var description = provider is not null
            ? GetAttribute<DescriptionAttribute>(provider)?.Description
            : context.TypeInfo.Type.GetCustomAttribute<DescriptionAttribute>()?.Description;

        if (description is not null && !node.ContainsKey("description"))
        {
            node.Insert(0, "description", description);
        }

        if (provider is not null && GetAttribute<SchemaConstraintAttribute>(provider) is { } constraint)
        {
            if (constraint.MinLength >= 0)
            {
                node["minLength"] = constraint.MinLength;
            }

            if (constraint.MaxLength >= 0)
            {
                node["maxLength"] = constraint.MaxLength;
            }

            if (constraint.Pattern is not null)
            {
                node["pattern"] = constraint.Pattern;
            }

            if (constraint.ItemPattern is not null && node["items"] is JsonObject items)
            {
                items["pattern"] = constraint.ItemPattern;
            }
        }

        return node;
    }

    private static T? GetAttribute<T>(ICustomAttributeProvider provider)
        where T : Attribute =>
        provider.GetCustomAttributes(typeof(T), inherit: true).OfType<T>().FirstOrDefault();
}
