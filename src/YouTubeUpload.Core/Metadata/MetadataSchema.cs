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

    private static readonly JsonSchemaExporterOptions ExporterOptions = new()
    {
        TreatNullObliviousAsNonNullable = true,
        TransformSchemaNode = Annotate,
    };

    public static JsonObject Create() =>
        BuildRootSchema(MetadataJsonContext.Default.VideoMetadata.GetJsonSchemaAsNode(ExporterOptions).AsObject(), $"{AppInfo.Name} metadata");

    /// <summary>Returns the video metadata schema as indented JSON with LF line endings and a trailing newline.</summary>
    public static string CreateJson() => Create().ToJsonString(OutputOptions) + "\n";

    public static JsonObject CreatePlaylist()
    {
        var schema = BuildRootSchema(
            MetadataJsonContext.Default.PlaylistMetadata.GetJsonSchemaAsNode(ExporterOptions).AsObject(),
            $"{AppInfo.Name} playlist metadata");

        var additionalProperties = schema["additionalProperties"];
        schema.Remove("additionalProperties");
        schema["not"] = new JsonObject { ["required"] = new JsonArray("description", "descriptionFile") };
        if (additionalProperties is not null)
        {
            schema["additionalProperties"] = additionalProperties;
        }

        return schema;
    }

    /// <summary>Returns the playlist metadata schema as indented JSON with LF line endings and a trailing newline.</summary>
    public static string CreatePlaylistJson() => CreatePlaylist().ToJsonString(OutputOptions) + "\n";

    private static JsonObject BuildRootSchema(JsonObject exported, string title)
    {
        var schema = new JsonObject
        {
            ["$schema"] = DraftUri,
            ["title"] = title,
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

    private static JsonNode Annotate(JsonSchemaExporterContext context, JsonNode schema)
    {
        var provider = context.PropertyInfo?.AttributeProvider;
        var description = provider is not null
            ? GetAttribute<DescriptionAttribute>(provider)?.Description
            : context.TypeInfo.Type.GetCustomAttribute<DescriptionAttribute>()?.Description;
        var constraint = provider is not null ? GetAttribute<SchemaConstraintAttribute>(provider) : null;

        // Custom converter properties export as an empty/true schema; build the Draft-07 map schema explicitly.
        if (context.PropertyInfo?.PropertyType == typeof(IReadOnlyDictionary<string, LocalizationMetadata>))
        {
            return CreateLocalizationsSchema(description, constraint);
        }

        if (context.PropertyInfo?.PropertyType == typeof(IReadOnlyDictionary<string, PlaylistLocalizationMetadata>))
        {
            return CreatePlaylistLocalizationsSchema(description, constraint);
        }

        if (schema is not JsonObject node)
        {
            return schema;
        }

        if (description is not null && !node.ContainsKey("description"))
        {
            node.Insert(0, "description", description);
        }

        if (constraint is not null)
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

    private static JsonObject CreateLocalizationsSchema(string? description, SchemaConstraintAttribute? constraint)
    {
        var entry = MetadataJsonContext.Default.LocalizationMetadata.GetJsonSchemaAsNode(ExporterOptions).AsObject();
        if (entry["properties"] is JsonObject properties)
        {
            foreach (var (_, value) in properties)
            {
                if (value is JsonObject property)
                {
                    property["type"] = "string";
                }
            }
        }

        var additionalProperties = entry["additionalProperties"];
        entry.Remove("additionalProperties");
        entry["required"] = new JsonArray("title");
        entry["oneOf"] = new JsonArray(
            new JsonObject { ["required"] = new JsonArray("description") },
            new JsonObject { ["required"] = new JsonArray("descriptionFile") });
        if (additionalProperties is not null)
        {
            entry["additionalProperties"] = additionalProperties;
        }

        var map = new JsonObject();
        if (description is not null)
        {
            map["description"] = description;
        }

        map["type"] = new JsonArray("object", "null");
        if (constraint?.KeyPattern is { } keyPattern)
        {
            map["propertyNames"] = new JsonObject { ["pattern"] = keyPattern };
        }

        map["additionalProperties"] = entry;
        return map;
    }

    private static JsonObject CreatePlaylistLocalizationsSchema(string? description, SchemaConstraintAttribute? constraint)
    {
        var entry = MetadataJsonContext.Default.PlaylistLocalizationMetadata.GetJsonSchemaAsNode(ExporterOptions).AsObject();
        if (entry["properties"] is JsonObject properties)
        {
            foreach (var (_, value) in properties)
            {
                if (value is JsonObject property)
                {
                    property["type"] = "string";
                }
            }
        }

        var additionalProperties = entry["additionalProperties"];
        entry.Remove("additionalProperties");
        entry["required"] = new JsonArray("title");
        entry["not"] = new JsonObject { ["required"] = new JsonArray("description", "descriptionFile") };
        if (additionalProperties is not null)
        {
            entry["additionalProperties"] = additionalProperties;
        }

        var map = new JsonObject();
        if (description is not null)
        {
            map["description"] = description;
        }

        map["type"] = new JsonArray("object", "null");
        if (constraint?.KeyPattern is { } keyPattern)
        {
            map["propertyNames"] = new JsonObject { ["pattern"] = keyPattern };
        }

        map["additionalProperties"] = entry;
        return map;
    }

    private static T? GetAttribute<T>(ICustomAttributeProvider provider)
        where T : Attribute =>
        provider.GetCustomAttributes(typeof(T), inherit: true).OfType<T>().FirstOrDefault();
}
