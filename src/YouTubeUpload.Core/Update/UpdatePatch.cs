using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Core.Update;

/// <summary>Raw inputs collected from CLI options and an optional <c>--meta</c> file before validation.</summary>
public sealed record UpdateInput
{
    public VideoMetadata FromOptions { get; init; } = new();

    public VideoMetadata FromFile { get; init; } = new();

    public bool ClearDescription { get; init; }

    public bool ClearTags { get; init; }

    public bool ForceThumbnail { get; init; }

    public IReadOnlyList<string> RemoveLocalizations { get; init; } = [];

    public IReadOnlyList<string> AddPlaylistsFromOptions { get; init; } = [];

    public IReadOnlyList<string> RemovePlaylists { get; init; } = [];
}

/// <summary>A partial or full localized metadata edit for one language.</summary>
public sealed record LocalizationPatch(string Language, string? Title, string? Description);

/// <summary>A validated caption track along with whether it was given explicitly on the command line.</summary>
public sealed record CaptionPatch(CaptionTrack Track, bool FromCli);

/// <summary>An explicit visibility or schedule change. Replacing visibility without <see cref="PublishAt"/> cancels any existing schedule.</summary>
public sealed record PublishPatch(PrivacyStatus Privacy, DateTimeOffset? PublishAt);

/// <summary>Validated requested edits for an existing video. Null/empty fields mean "keep the current value on YouTube".</summary>
public sealed record UpdatePatch
{
    public string? Title { get; init; }

    public string? Description { get; init; }

    public bool ClearDescription { get; init; }

    public IReadOnlyList<string>? Tags { get; init; }

    public bool ClearTags { get; init; }

    public string? CategoryId { get; init; }

    public string? Language { get; init; }

    public IReadOnlyList<LocalizationPatch> Localizations { get; init; } = [];

    public IReadOnlyList<string> RemoveLocalizations { get; init; } = [];

    public InputFileSnapshot? Thumbnail { get; init; }

    public bool ThumbnailFromCli { get; init; }

    public bool ForceThumbnail { get; init; }

    public IReadOnlyList<CaptionPatch> Captions { get; init; } = [];

    public IReadOnlyList<string> AddPlaylists { get; init; } = [];

    public IReadOnlyList<string> RemovePlaylists { get; init; } = [];

    public bool? SelfDeclaredMadeForKids { get; init; }

    public bool? ContainsSyntheticMedia { get; init; }

    public bool? Embeddable { get; init; }

    public bool? PublicStatsViewable { get; init; }

    public VideoLicense? License { get; init; }

    public PublishPatch? Publish { get; init; }

    public bool HasAnyChange =>
        Title is not null
        || Description is not null
        || ClearDescription
        || Tags is not null
        || ClearTags
        || CategoryId is not null
        || Language is not null
        || Localizations.Count > 0
        || RemoveLocalizations.Count > 0
        || Thumbnail is not null
        || Captions.Count > 0
        || AddPlaylists.Count > 0
        || RemovePlaylists.Count > 0
        || SelfDeclaredMadeForKids is not null
        || ContainsSyntheticMedia is not null
        || Embeddable is not null
        || PublicStatsViewable is not null
        || License is not null
        || Publish is not null;

    /// <summary>Whether at least one requested caption won't be skipped via saved fingerprints and therefore needs <c>captions.list</c>.</summary>
    public bool NeedsCaptionsRead(UploadState? savedState) =>
        Captions.Any(caption =>
            caption.FromCli
            || savedState?.CaptionFingerprints is null
            || !savedState.CaptionFingerprints.TryGetValue(caption.Track.Key, out var fingerprint)
            || !string.Equals(fingerprint, caption.Track.File.Fingerprint, StringComparison.Ordinal));

    /// <summary>All distinct playlist IDs whose current membership needs to be checked via <c>playlistItems.list</c>.</summary>
    public IReadOnlyList<string> PlaylistsToInspect() =>
        AddPlaylists.Concat(RemovePlaylists).Distinct(StringComparer.Ordinal).ToList();
}
