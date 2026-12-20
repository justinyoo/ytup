using System.ComponentModel;
using System.Text.Json.Serialization;

namespace YouTubeUpload.Core.Metadata;

/// <summary>
/// Video metadata as written in a JSON metadata file, given on the command line, or entered at prompts.
/// Every field is optional here; <see cref="MetadataValidator"/> decides what is required.
/// </summary>
[Description("Metadata for uploading and publishing a YouTube video with ytup.")]
public sealed record VideoMetadata
{
    [JsonPropertyName("$schema")]
    [Description("Optional JSON Schema reference, for editor completion and validation.")]
    public string? Schema { get; init; }

    [Description("Path to the video file. Relative paths resolve against the folder of this JSON file.")]
    public string? Video { get; init; }

    [Description("Video title: 1 to 100 characters, without < or >.")]
    [SchemaConstraint(MinLength = 1, MaxLength = MetadataLimits.TitleMaxCharacters, Pattern = MetadataLimits.NoAngleBracketsPattern)]
    public string? Title { get; init; }

    [Description("Video description: at most 5,000 characters, without < or >. Don't combine with descriptionFile.")]
    [SchemaConstraint(MaxLength = MetadataLimits.DescriptionMaxCharacters, Pattern = MetadataLimits.NoAngleBracketsPattern)]
    public string? Description { get; init; }

    [Description("Path to a .txt or .md file that holds the description. Don't combine with description.")]
    public string? DescriptionFile { get; init; }

    [Description("Tags. The combined length can't exceed 500 characters (commas between tags count, and a tag with a space counts 2 extra characters). YouTube silently drops tags longer than 100 characters, single-character ASCII or Latin-1 tags, and duplicates.")]
    [SchemaConstraint(ItemPattern = MetadataLimits.TagPattern)]
    public IReadOnlyList<string>? Tags { get; init; }

    [Description("Category ID (for example \"28\") or a well-known category name (for example \"Science & Technology\").")]
    public string? Category { get; init; }

    [Description("BCP-47 language code of the title, description, and audio, for example \"ko\" or \"en-US\".")]
    [SchemaConstraint(Pattern = MetadataLimits.LanguagePattern)]
    public string? Language { get; init; }

    [Description("Localized titles and descriptions keyed by BCP-47 language code, for example { \"en\": { \"title\": \"...\", \"description\": \"...\" } }. Requires language to be set.")]
    [SchemaConstraint(KeyPattern = MetadataLimits.LanguagePattern)]
    [JsonConverter(typeof(LocalizationsJsonConverter))]
    public IReadOnlyDictionary<string, LocalizationMetadata>? Localizations { get; init; }

    [Description("Path to a custom thumbnail: .jpg, .jpeg, or .png, at most 50 MB (2 MB for videos in the Movies category). Requires a verified channel.")]
    public string? Thumbnail { get; init; }

    [Description("Caption tracks to add after the upload.")]
    public IReadOnlyList<CaptionMetadata>? Captions { get; init; }

    [Description("Playlist ID, or a playlist URL containing list=, to add the video to.")]
    public string? Playlist { get; init; }

    [Description("Whether the video is made for kids (status.selfDeclaredMadeForKids). Not sent unless set.")]
    public bool? SelfDeclaredMadeForKids { get; init; }

    [Description("Whether the video contains realistic altered or synthetic (AI-generated) content (status.containsSyntheticMedia). Not sent unless set.")]
    public bool? ContainsSyntheticMedia { get; init; }

    [Description("Whether the video can be embedded on other websites. Not sent unless set.")]
    public bool? Embeddable { get; init; }

    [Description("Whether the extended video statistics are publicly viewable. Not sent unless set.")]
    public bool? PublicStatsViewable { get; init; }

    [Description("Video license. Not sent unless set.")]
    public VideoLicense? License { get; init; }

    [Description("When and how to publish. Without it, the video stays private.")]
    public PublishMetadata? Publish { get; init; }
}

[Description("Localized title and description for one language.")]
public sealed record LocalizationMetadata
{
    [Description("Localized video title: 1 to 100 characters, without < or >.")]
    [SchemaConstraint(MinLength = 1, MaxLength = MetadataLimits.TitleMaxCharacters, Pattern = MetadataLimits.NoAngleBracketsPattern)]
    public string? Title { get; init; }

    [Description("Localized video description: 1 to 5,000 characters, without < or >. Required unless descriptionFile is set; don't combine with descriptionFile.")]
    [SchemaConstraint(MinLength = 1, MaxLength = MetadataLimits.DescriptionMaxCharacters, Pattern = MetadataLimits.NoAngleBracketsPattern)]
    public string? Description { get; init; }

    [Description("Path to a .txt or .md file that holds the localized description. Required unless description is set; don't combine with description. Relative paths resolve against the folder of this JSON file.")]
    [SchemaConstraint(MinLength = 1)]
    public string? DescriptionFile { get; init; }
}

[Description("A caption track.")]
public sealed record CaptionMetadata
{
    [Description("BCP-47 language code of the captions, for example \"ko\".")]
    [SchemaConstraint(Pattern = MetadataLimits.LanguagePattern)]
    public required string Lang { get; init; }

    [Description("Path to the caption file (.srt, .vtt, .sbv, .sub, .ttml, .dfxp, .scc, .smi, .sami, .stl, .cap). Relative paths resolve against the folder of this JSON file.")]
    public required string File { get; init; }

    [Description("Optional track name shown to viewers.")]
    [SchemaConstraint(MaxLength = MetadataLimits.CaptionNameMaxCharacters)]
    public string? Name { get; init; }
}

[Description("Publishing settings. The video is always uploaded as private first and changed only after every other step succeeds.")]
public sealed record PublishMetadata
{
    [Description("Final privacy: private (default, keeps the video private), unlisted, or public.")]
    public PrivacyStatus? Privacy { get; init; }

    [Description("Schedule the video to become public at this future date and time (ISO 8601 with an offset, for example 2028-01-15T09:00:00+09:00). Privacy must be public or unset.")]
    public DateTimeOffset? At { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter<PrivacyStatus>))]
public enum PrivacyStatus
{
    [JsonStringEnumMemberName("private")]
    Private,

    [JsonStringEnumMemberName("unlisted")]
    Unlisted,

    [JsonStringEnumMemberName("public")]
    Public,
}

[JsonConverter(typeof(JsonStringEnumConverter<VideoLicense>))]
public enum VideoLicense
{
    [JsonStringEnumMemberName("youtube")]
    YouTube,

    [JsonStringEnumMemberName("creativeCommon")]
    CreativeCommon,
}

public static class MetadataEnumExtensions
{
    public static string ToApiValue(this PrivacyStatus privacy) => privacy switch
    {
        PrivacyStatus.Private => "private",
        PrivacyStatus.Unlisted => "unlisted",
        PrivacyStatus.Public => "public",
        _ => throw new ArgumentOutOfRangeException(nameof(privacy)),
    };

    public static string ToApiValue(this VideoLicense license) => license switch
    {
        VideoLicense.YouTube => "youtube",
        VideoLicense.CreativeCommon => "creativeCommon",
        _ => throw new ArgumentOutOfRangeException(nameof(license)),
    };
}

/// <summary>
/// Extra JSON Schema keywords for a metadata property, applied by <see cref="MetadataSchema"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SchemaConstraintAttribute : Attribute
{
    public int MinLength { get; init; } = -1;

    public int MaxLength { get; init; } = -1;

    public string? Pattern { get; init; }

    public string? ItemPattern { get; init; }

    public string? KeyPattern { get; init; }
}
