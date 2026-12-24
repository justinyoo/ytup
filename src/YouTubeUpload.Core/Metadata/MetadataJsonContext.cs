using System.Text.Json;
using System.Text.Json.Serialization;

namespace YouTubeUpload.Core.Metadata;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    RespectNullableAnnotations = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(VideoMetadata))]
[JsonSerializable(typeof(LocalizationMetadata))]
[JsonSerializable(typeof(PlaylistMetadata))]
[JsonSerializable(typeof(PlaylistLocalizationMetadata))]
internal sealed partial class MetadataJsonContext : JsonSerializerContext;

/// <summary>
/// Deserializes the <c>localizations</c> language map while rejecting duplicate language keys (exact or differing only in case)
/// and <see langword="null"/> entries instead of silently overwriting earlier entries.
/// </summary>
internal sealed class LocalizationsJsonConverter : JsonConverter<IReadOnlyDictionary<string, LocalizationMetadata>>
{
    public override IReadOnlyDictionary<string, LocalizationMetadata>? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected an object mapping language codes to localized titles and descriptions.");
        }

        var result = new Dictionary<string, LocalizationMetadata>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return result;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected a language code property name.");
            }

            var key = reader.GetString() ?? string.Empty;
            var normalizedKey = key.Trim();
            if (!seen.Add(normalizedKey))
            {
                throw new JsonException($"Duplicate localization language '{key}'.");
            }

            if (!reader.Read())
            {
                throw new JsonException($"Unexpected end of JSON while reading localization '{key}'.");
            }

            if (reader.TokenType == JsonTokenType.Null)
            {
                throw new JsonException($"Localization for '{key}' can't be null.");
            }

            var value = JsonSerializer.Deserialize(ref reader, MetadataJsonContext.Default.LocalizationMetadata)
                ?? throw new JsonException($"Localization for '{key}' must be a JSON object.");

            result[key] = value;
        }

        throw new JsonException("Unexpected end of JSON while reading localizations.");
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyDictionary<string, LocalizationMetadata> value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (lang, localization) in value)
        {
            writer.WritePropertyName(lang);
            JsonSerializer.Serialize(writer, localization, MetadataJsonContext.Default.LocalizationMetadata);
        }

        writer.WriteEndObject();
    }
}

/// <summary>
/// Deserializes playlist <c>localizations</c> while rejecting duplicate language keys (exact or differing only in case)
/// and <see langword="null"/> entries.
/// </summary>
internal sealed class PlaylistLocalizationsJsonConverter : JsonConverter<IReadOnlyDictionary<string, PlaylistLocalizationMetadata>>
{
    public override IReadOnlyDictionary<string, PlaylistLocalizationMetadata>? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw new JsonException("Expected an object mapping language codes to localized playlist titles and descriptions.");
        }

        var result = new Dictionary<string, PlaylistLocalizationMetadata>(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return result;
            }

            if (reader.TokenType != JsonTokenType.PropertyName)
            {
                throw new JsonException("Expected a language code property name.");
            }

            var key = reader.GetString() ?? string.Empty;
            var normalizedKey = key.Trim();
            if (!seen.Add(normalizedKey))
            {
                throw new JsonException($"Duplicate localization language '{key}'.");
            }

            if (!reader.Read())
            {
                throw new JsonException($"Unexpected end of JSON while reading localization '{key}'.");
            }

            if (reader.TokenType == JsonTokenType.Null)
            {
                throw new JsonException($"Localization for '{key}' can't be null.");
            }

            var value = JsonSerializer.Deserialize(ref reader, MetadataJsonContext.Default.PlaylistLocalizationMetadata)
                ?? throw new JsonException($"Localization for '{key}' must be a JSON object.");

            result[key] = value;
        }

        throw new JsonException("Unexpected end of JSON while reading localizations.");
    }

    public override void Write(
        Utf8JsonWriter writer,
        IReadOnlyDictionary<string, PlaylistLocalizationMetadata> value,
        JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var (lang, localization) in value)
        {
            writer.WritePropertyName(lang);
            JsonSerializer.Serialize(writer, localization, MetadataJsonContext.Default.PlaylistLocalizationMetadata);
        }

        writer.WriteEndObject();
    }
}
