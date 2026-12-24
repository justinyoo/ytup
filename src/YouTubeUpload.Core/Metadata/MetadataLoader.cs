using System.Text.Json;
using System.Text.RegularExpressions;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Metadata;

public sealed record MetadataLoadResult(VideoMetadata? Metadata, string? SourcePath, IReadOnlyList<ValidationIssue> Issues)
{
    public bool Succeeded => Metadata is not null;
}

public sealed record PlaylistMetadataLoadResult(PlaylistMetadata? Metadata, string? SourcePath, IReadOnlyList<ValidationIssue> Issues)
{
    public bool Succeeded => Metadata is not null;
}

/// <summary>Reads JSON metadata files and resolves their relative paths against the file's folder.</summary>
public static partial class MetadataLoader
{
    public static MetadataLoadResult Load(string path, InputFileGuard guard)
    {
        OpenedInputFile file;
        try
        {
            file = guard.Open(path, InputFileKind.Metadata);
        }
        catch (InputFileRejectedException ex)
        {
            return new MetadataLoadResult(null, null, [ValidationIssue.Error("meta", ex.Message)]);
        }

        using (file)
        {
            var baseDirectory = System.IO.Path.GetDirectoryName(file.RequestedPath)!;
            try
            {
                var metadata = JsonSerializer.Deserialize(file.Stream, MetadataJsonContext.Default.VideoMetadata);
                return metadata is null
                    ? new MetadataLoadResult(null, file.RequestedPath, [ValidationIssue.Error("meta", "The metadata file must contain a JSON object.")])
                    : new MetadataLoadResult(ResolvePaths(metadata, baseDirectory), file.RequestedPath, []);
            }
            catch (JsonException ex)
            {
                return new MetadataLoadResult(null, file.RequestedPath, [Describe(ex)]);
            }
        }
    }

    /// <summary>Parses metadata JSON; relative paths resolve against <paramref name="baseDirectory"/>.</summary>
    /// <exception cref="JsonException">The JSON is invalid.</exception>
    public static VideoMetadata Parse(string json, string baseDirectory)
    {
        var metadata = JsonSerializer.Deserialize(json, MetadataJsonContext.Default.VideoMetadata)
            ?? throw new JsonException("The metadata must be a JSON object.");
        return ResolvePaths(metadata, baseDirectory);
    }

    public static VideoMetadata ResolvePaths(VideoMetadata metadata, string baseDirectory) => metadata with
    {
        Video = Resolve(metadata.Video, baseDirectory),
        DescriptionFile = Resolve(metadata.DescriptionFile, baseDirectory),
        Localizations = metadata.Localizations?.ToDictionary(
            entry => entry.Key,
            entry => entry.Value with { DescriptionFile = Resolve(entry.Value.DescriptionFile, baseDirectory) },
            StringComparer.Ordinal),
        Thumbnail = Resolve(metadata.Thumbnail, baseDirectory),
        Captions = metadata.Captions?.Select(caption => caption with { File = Resolve(caption.File, baseDirectory)! }).ToList(),
    };

    public static PlaylistMetadataLoadResult LoadPlaylist(string path, InputFileGuard guard)
    {
        OpenedInputFile file;
        try
        {
            file = guard.Open(path, InputFileKind.Metadata);
        }
        catch (InputFileRejectedException ex)
        {
            return new PlaylistMetadataLoadResult(null, null, [ValidationIssue.Error("meta", ex.Message)]);
        }

        using (file)
        {
            var baseDirectory = System.IO.Path.GetDirectoryName(file.RequestedPath)!;
            try
            {
                var metadata = JsonSerializer.Deserialize(file.Stream, MetadataJsonContext.Default.PlaylistMetadata);
                return metadata is null
                    ? new PlaylistMetadataLoadResult(null, file.RequestedPath, [ValidationIssue.Error("meta", "The metadata file must contain a JSON object.")])
                    : new PlaylistMetadataLoadResult(ResolvePlaylistPaths(metadata, baseDirectory), file.RequestedPath, []);
            }
            catch (JsonException ex)
            {
                return new PlaylistMetadataLoadResult(null, file.RequestedPath, [Describe(ex, isPlaylist: true)]);
            }
        }
    }

    /// <summary>Parses playlist metadata JSON; relative paths resolve against <paramref name="baseDirectory"/>.</summary>
    /// <exception cref="JsonException">The JSON is invalid.</exception>
    public static PlaylistMetadata ParsePlaylist(string json, string baseDirectory)
    {
        var metadata = JsonSerializer.Deserialize(json, MetadataJsonContext.Default.PlaylistMetadata)
            ?? throw new JsonException("The metadata must be a JSON object.");
        return ResolvePlaylistPaths(metadata, baseDirectory);
    }

    public static PlaylistMetadata ResolvePlaylistPaths(PlaylistMetadata metadata, string baseDirectory) => metadata with
    {
        DescriptionFile = Resolve(metadata.DescriptionFile, baseDirectory),
        Localizations = metadata.Localizations?.ToDictionary(
            entry => entry.Key,
            entry => entry.Value with { DescriptionFile = Resolve(entry.Value.DescriptionFile, baseDirectory) },
            StringComparer.Ordinal),
    };

    private static string? Resolve(string? path, string baseDirectory) =>
        string.IsNullOrWhiteSpace(path) ? path : System.IO.Path.GetFullPath(path.Trim(), baseDirectory);

    private static ValidationIssue Describe(JsonException ex, bool isPlaylist = false)
    {
        var field = string.IsNullOrEmpty(ex.Path) || ex.Path == "$" ? "meta" : ex.Path.TrimStart('$').TrimStart('.');
        var location = ex.LineNumber is { } line ? $" (line {line + 1})" : string.Empty;

        var message = ex.Message;
        var cut = message.IndexOf(" Path: ", StringComparison.Ordinal);
        if (cut >= 0)
        {
            message = message[..cut];
        }

        if (UnmappedProperty().Match(message) is { Success: true } unmapped)
        {
            var schemaHint = isPlaylist ? $"{AppInfo.Name} schema --playlist" : $"{AppInfo.Name} schema";
            message = $"Unknown property '{unmapped.Groups["name"].Value}'. Run '{schemaHint}' to see the supported fields.";
        }
        else if (MissingRequired().Match(message) is { Success: true } missing)
        {
            message = $"Missing required properties: {missing.Groups["names"].Value}.";
        }
        else
        {
            message = QualifiedTypeName().Replace(message, match => FriendlyTypeName(match.Value));
        }

        return ValidationIssue.Error(field, message + location);
    }

    private static string FriendlyTypeName(string typeName) => typeName switch
    {
        _ when typeName.Contains("DateTimeOffset", StringComparison.Ordinal) => "a date and time (ISO 8601, for example 2028-01-15T09:00:00+09:00)",
        _ when typeName.Contains("Boolean", StringComparison.Ordinal) => "true or false",
        _ when typeName.Contains("PrivacyStatus", StringComparison.Ordinal) => "one of private, unlisted, public",
        _ when typeName.Contains("VideoLicense", StringComparison.Ordinal) => "one of youtube, creativeCommon",
        _ when typeName.Contains("String", StringComparison.Ordinal) && typeName.Contains("List", StringComparison.Ordinal) => "an array of strings",
        _ when typeName.Contains("CaptionMetadata", StringComparison.Ordinal) && typeName.Contains("List", StringComparison.Ordinal) => "an array of caption objects",
        _ when typeName.Contains("PlaylistLocalizationMetadata", StringComparison.Ordinal) => "a localization object with title and optional description or descriptionFile",
        _ when typeName.Contains("LocalizationMetadata", StringComparison.Ordinal) => "a localization object with title and description or descriptionFile",
        _ when typeName.Contains("String", StringComparison.Ordinal) => "a string",
        _ => "the expected type",
    };

    [GeneratedRegex("The JSON property '(?<name>[^']*)' could not be mapped")]
    private static partial Regex UnmappedProperty();

    [GeneratedRegex("missing required properties including: (?<names>.*?)\\.?$")]
    private static partial Regex MissingRequired();

    [GeneratedRegex(@"(System|YouTubeUpload)\.[\w.`\[\], ]*?(?=\.(\s|$)|'|$)")]
    private static partial Regex QualifiedTypeName();
}
