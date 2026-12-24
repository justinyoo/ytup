using System.ComponentModel;
using System.Text.Json.Serialization;

namespace YouTubeUpload.Core.Metadata;

/// <summary>
/// Playlist metadata as written in a JSON metadata file for <c>ytup playlist create</c> and <c>ytup playlist update</c>.
/// Every field is optional here; <c>PlaylistValidator</c> decides what is required for each command.
/// </summary>
[Description("Metadata for creating or updating a YouTube playlist with ytup.")]
public sealed record PlaylistMetadata
{
    [JsonPropertyName("$schema")]
    [Description("Optional JSON Schema reference, for editor completion and validation.")]
    public string? Schema { get; init; }

    [Description("Playlist title: 1 to 150 characters, without <, >, or U+2028.")]
    [SchemaConstraint(MinLength = 1, MaxLength = MetadataLimits.PlaylistTitleMaxCharacters, Pattern = MetadataLimits.PlaylistTitlePattern)]
    public string? Title { get; init; }

    [Description("Playlist description: at most 5,000 characters, without < or >. Don't combine with descriptionFile. Set to \"\" on update to clear.")]
    [SchemaConstraint(MaxLength = MetadataLimits.DescriptionMaxCharacters, Pattern = MetadataLimits.NoAngleBracketsPattern)]
    public string? Description { get; init; }

    [Description("Path to a .txt or .md file that holds the description. Relative paths resolve against the folder of this JSON file. Don't combine with description.")]
    public string? DescriptionFile { get; init; }

    [Description("Playlist privacy: private (default on create), unlisted, or public.")]
    public PrivacyStatus? Privacy { get; init; }

    [Description("BCP-47 language code of the title and description, for example \"ko\" or \"en-US\". Required when localizations are set. Set to \"\" on update to clear when no localizations remain.")]
    [SchemaConstraint(Pattern = MetadataLimits.LanguagePattern)]
    public string? Language { get; init; }

    [Description("Localized playlist titles and optional descriptions keyed by BCP-47 language code, for example { \"ko\": { \"title\": \"...\", \"description\": \"...\" } }. Requires language to be set.")]
    [SchemaConstraint(KeyPattern = MetadataLimits.LanguagePattern)]
    [JsonConverter(typeof(PlaylistLocalizationsJsonConverter))]
    public IReadOnlyDictionary<string, PlaylistLocalizationMetadata>? Localizations { get; init; }
}

[Description("Localized title and optional description for one playlist language.")]
public sealed record PlaylistLocalizationMetadata
{
    [Description("Localized playlist title: 1 to 150 characters, without <, >, or U+2028.")]
    [SchemaConstraint(MinLength = 1, MaxLength = MetadataLimits.PlaylistTitleMaxCharacters, Pattern = MetadataLimits.PlaylistTitlePattern)]
    public string? Title { get; init; }

    [Description("Optional localized playlist description: at most 5,000 characters, without < or >. Don't combine with descriptionFile.")]
    [SchemaConstraint(MaxLength = MetadataLimits.DescriptionMaxCharacters, Pattern = MetadataLimits.NoAngleBracketsPattern)]
    public string? Description { get; init; }

    [Description("Path to a .txt or .md file that holds the localized description. Relative paths resolve against the folder of this JSON file. Don't combine with description.")]
    [SchemaConstraint(MinLength = 1)]
    public string? DescriptionFile { get; init; }
}

/// <summary>Merges playlist metadata sources field by field with precedence: CLI options &gt; JSON metadata (&ndash;&ndash;meta).</summary>
public static class PlaylistMetadataMerger
{
    public static PlaylistMetadata Merge(PlaylistMetadata higher, PlaylistMetadata lower)
    {
        var higherSetsDescription = higher.Description is not null || higher.DescriptionFile is not null;

        return new PlaylistMetadata
        {
            Schema = higher.Schema ?? lower.Schema,
            Title = higher.Title ?? lower.Title,
            Description = higherSetsDescription ? higher.Description : lower.Description,
            DescriptionFile = higherSetsDescription ? higher.DescriptionFile : lower.DescriptionFile,
            Privacy = higher.Privacy ?? lower.Privacy,
            Language = higher.Language ?? lower.Language,
            Localizations = MergeLocalizations(higher.Localizations, lower.Localizations),
        };
    }

    public static IReadOnlyDictionary<string, LocalizationMetadata>? ToLocalizationMetadataMap(
        IReadOnlyDictionary<string, PlaylistLocalizationMetadata>? localizations) =>
        localizations?.ToDictionary(
            entry => entry.Key,
            entry => new LocalizationMetadata
            {
                Title = entry.Value.Title,
                Description = entry.Value.Description,
                DescriptionFile = entry.Value.DescriptionFile,
            },
            StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, PlaylistLocalizationMetadata>? FromLocalizationMetadataMap(
        IReadOnlyDictionary<string, LocalizationMetadata>? localizations) =>
        localizations?.ToDictionary(
            entry => entry.Key,
            entry => new PlaylistLocalizationMetadata
            {
                Title = entry.Value.Title,
                Description = entry.Value.Description,
                DescriptionFile = entry.Value.DescriptionFile,
            },
            StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, LocalizationMetadata>? MergeLocalizations(
        IReadOnlyDictionary<string, LocalizationMetadata>? higher,
        IReadOnlyDictionary<string, PlaylistLocalizationMetadata>? lower)
    {
        var merged = MergeLocalizations(FromLocalizationMetadataMap(higher), lower);
        return ToLocalizationMetadataMap(merged);
    }

    private static IReadOnlyDictionary<string, PlaylistLocalizationMetadata>? MergeLocalizations(
        IReadOnlyDictionary<string, PlaylistLocalizationMetadata>? higher,
        IReadOnlyDictionary<string, PlaylistLocalizationMetadata>? lower)
    {
        if (higher is null || higher.Count == 0)
        {
            return lower;
        }

        if (lower is null || lower.Count == 0)
        {
            return higher;
        }

        var higherByLanguage = new Dictionary<string, (string Key, PlaylistLocalizationMetadata Value)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in higher)
        {
            higherByLanguage[key.Trim()] = (key, value);
        }

        var merged = new Dictionary<string, PlaylistLocalizationMetadata>(StringComparer.Ordinal);
        var consumed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (lowerKey, lowerValue) in lower)
        {
            var normalized = lowerKey.Trim();
            if (higherByLanguage.TryGetValue(normalized, out var match))
            {
                consumed.Add(normalized);
                merged[match.Key] = MergeLocalization(match.Value, lowerValue);
            }
            else
            {
                merged[lowerKey] = lowerValue;
            }
        }

        foreach (var (higherKey, higherValue) in higher)
        {
            if (!consumed.Contains(higherKey.Trim()))
            {
                merged[higherKey] = higherValue;
            }
        }

        return merged;
    }

    private static PlaylistLocalizationMetadata MergeLocalization(PlaylistLocalizationMetadata higher, PlaylistLocalizationMetadata lower)
    {
        var higherSetsDescription = higher.Description is not null || higher.DescriptionFile is not null;
        return new PlaylistLocalizationMetadata
        {
            Title = higher.Title ?? lower.Title,
            Description = higherSetsDescription ? higher.Description : lower.Description,
            DescriptionFile = higherSetsDescription ? higher.DescriptionFile : lower.DescriptionFile,
        };
    }
}
