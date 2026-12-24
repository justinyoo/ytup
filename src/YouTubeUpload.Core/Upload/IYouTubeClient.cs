using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Playlists;

namespace YouTubeUpload.Core.Upload;

public sealed record ChannelInfo(string Id, string Title, string? Handle);

public sealed record VideoInsertResult(string VideoId, string? ChannelId = null, string? ChannelTitle = null);

/// <summary>The YouTube Data API calls the upload needs. Implemented by <c>GoogleYouTubeClient</c>; faked in tests.</summary>
public interface IYouTubeClient
{
    /// <summary>
    /// Returns the authenticated channel's ID, title, and handle (requires <c>youtube.readonly</c> or <c>youtube.force-ssl</c>),
    /// or <see langword="null"/> if the Google account has no YouTube channel.
    /// </summary>
    Task<ChannelInfo?> GetMyChannelAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Uploads the video with a resumable upload and returns the new video ID (and channel info when returned by YouTube).
    /// Pass <paramref name="resumeSessionUri"/> to resume an interrupted upload. <paramref name="onSessionStarted"/> receives the
    /// session URI as soon as the session exists.
    /// </summary>
    /// <exception cref="UploadSessionExpiredException">The session to resume no longer exists.</exception>
    Task<VideoInsertResult> InsertVideoAsync(
        VideoInsertRequest request,
        Stream content,
        Uri? resumeSessionUri,
        Action<Uri> onSessionStarted,
        IProgress<long> progress,
        CancellationToken cancellationToken);

    Task SetThumbnailAsync(string videoId, Stream content, string contentType, CancellationToken cancellationToken);

    Task InsertCaptionAsync(string videoId, string language, string? name, Stream content, CancellationToken cancellationToken);

    Task InsertPlaylistItemAsync(string playlistId, string videoId, CancellationToken cancellationToken);

    Task<VideoStatusSettings> GetVideoStatusAsync(string videoId, CancellationToken cancellationToken);

    /// <summary>Replaces the video's <c>status</c> part. Unset fields are reset by YouTube, so send every mutable field.</summary>
    Task UpdateVideoStatusAsync(string videoId, VideoStatusSettings status, CancellationToken cancellationToken);

    /// <summary>Reads the video's <c>snippet</c>, <c>status</c>, and <c>localizations</c> parts via <c>videos.list</c>.</summary>
    Task<VideoDetails> GetVideoAsync(string videoId, CancellationToken cancellationToken);

    /// <summary>
    /// Updates only the parts present on <paramref name="payload"/> in a single <c>videos.update</c> call.
    /// Every included part replaces all mutable fields in that part on YouTube.
    /// </summary>
    Task UpdateVideoAsync(VideoUpdatePayload payload, CancellationToken cancellationToken);

    /// <summary>Lists existing caption tracks on <paramref name="videoId"/> via <c>captions.list</c> (requires <c>youtube.force-ssl</c>).</summary>
    Task<IReadOnlyList<ExistingCaptionTrack>> ListCaptionsAsync(string videoId, CancellationToken cancellationToken);

    /// <summary>Replaces the caption file for an existing non-ASR caption track via <c>captions.update</c>.</summary>
    Task UpdateCaptionAsync(string captionId, Stream content, CancellationToken cancellationToken);

    /// <summary>Lists items matching <paramref name="videoId"/> inside <paramref name="playlistId"/> via <c>playlistItems.list</c>.</summary>
    Task<IReadOnlyList<ExistingPlaylistItem>> ListPlaylistItemsAsync(string playlistId, string videoId, CancellationToken cancellationToken);

    /// <summary>Removes a video from a playlist by its playlist item ID via <c>playlistItems.delete</c>.</summary>
    Task DeletePlaylistItemAsync(string playlistItemId, CancellationToken cancellationToken);

    /// <summary>Lists playlists owned by the authenticated channel via <c>playlists.list</c> (<c>mine=true</c>).</summary>
    Task<PlaylistListResult> ListMyPlaylistsAsync(int? maxItems, CancellationToken cancellationToken);

    /// <summary>Reads a single playlist's <c>snippet</c>, <c>status</c>, <c>contentDetails</c>, and <c>localizations</c> via <c>playlists.list</c>.</summary>
    Task<PlaylistDetails> GetPlaylistAsync(string playlistId, CancellationToken cancellationToken);

    /// <summary>Creates a playlist via <c>playlists.insert</c>.</summary>
    Task<PlaylistDetails> InsertPlaylistAsync(PlaylistInsertRequest request, CancellationToken cancellationToken);

    /// <summary>Updates a playlist via <c>playlists.update</c>, preserving untouched snippet/localization values.</summary>
    Task<PlaylistDetails> UpdatePlaylistAsync(PlaylistUpdatePayload payload, CancellationToken cancellationToken);

    /// <summary>Lists items inside <paramref name="playlistId"/> via <c>playlistItems.list</c>, paginated up to <paramref name="maxItems"/>.</summary>
    Task<PlaylistItemListResult> ListAllPlaylistItemsAsync(string playlistId, int? maxItems, CancellationToken cancellationToken);

    /// <summary>Reads specific playlist items by their playlist item IDs via <c>playlistItems.list</c> (<c>id=...</c>).</summary>
    Task<PlaylistItemListResult> GetPlaylistItemsByIdAsync(IReadOnlyList<string> itemIds, CancellationToken cancellationToken);

    /// <summary>Adds a video to a playlist at an optional 0-based position via <c>playlistItems.insert</c>.</summary>
    Task<PlaylistItemDetails> InsertPlaylistItemAsync(string playlistId, string videoId, int? zeroBasedPosition, CancellationToken cancellationToken);

    /// <summary>Updates an item's 0-based position in a manually ordered playlist via <c>playlistItems.update</c> (<c>part=snippet</c>).</summary>
    Task<PlaylistItemDetails> UpdatePlaylistItemPositionAsync(string playlistItemId, string playlistId, string videoId, int zeroBasedPosition, CancellationToken cancellationToken);
}

public sealed record VideoSnippetSettings
{
    public required string Title { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public required string CategoryId { get; init; }

    public string? DefaultLanguage { get; init; }

    public string? DefaultAudioLanguage { get; init; }
}

public sealed record VideoDetails
{
    public required string VideoId { get; init; }

    public string? ChannelId { get; init; }

    public string? ChannelTitle { get; init; }

    public required VideoSnippetSettings Snippet { get; init; }

    public required VideoStatusSettings Status { get; init; }

    public IReadOnlyDictionary<string, LocalizedMetadata> Localizations { get; init; } =
        new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal);
}

/// <summary>The exact parts to send in a single <c>videos.update</c> request. Null parts are not sent.</summary>
public sealed record VideoUpdatePayload
{
    public required string VideoId { get; init; }

    public VideoSnippetSettings? Snippet { get; init; }

    public VideoStatusSettings? Status { get; init; }

    public IReadOnlyList<LocalizedMetadata>? Localizations { get; init; }

    public bool HasAnyPart => Snippet is not null || Status is not null || Localizations is { Count: > 0 };
}

public sealed record ExistingCaptionTrack(string Id, string Language, string? Name, string? TrackKind, bool IsDraft)
{
    public bool IsAutomatic => string.Equals(TrackKind, "ASR", StringComparison.OrdinalIgnoreCase);

    public string Key => $"{Language.Trim().ToLowerInvariant()}|{(string.IsNullOrWhiteSpace(Name) ? null : Name.Trim())}";
}

public sealed record ExistingPlaylistItem(string Id, string PlaylistId, string VideoId);

public sealed record VideoInsertRequest(
    string Title,
    string? Description,
    IReadOnlyList<string> Tags,
    string? CategoryId,
    string? DefaultLanguage,
    string? DefaultAudioLanguage,
    VideoStatusSettings Status,
    IReadOnlyList<LocalizedMetadata>? Localizations = null);

/// <summary>The mutable fields of a video's <c>status</c> part. <see langword="null"/> means "not sent".</summary>
public sealed record VideoStatusSettings
{
    public required string PrivacyStatus { get; init; }

    public DateTimeOffset? PublishAt { get; init; }

    public bool? Embeddable { get; init; }

    public string? License { get; init; }

    public bool? PublicStatsViewable { get; init; }

    public bool? SelfDeclaredMadeForKids { get; init; }

    public bool? ContainsSyntheticMedia { get; init; }
}

public sealed class UploadSessionExpiredException(string message) : Exception(message);

/// <summary>A YouTube Data API error, with a message that is safe to show.</summary>
public sealed class YouTubeApiException(string message, string? reason, int? httpStatus, Exception? innerException = null)
    : Exception(message, innerException)
{
    public string? Reason { get; } = reason;

    public int? HttpStatus { get; } = httpStatus;
}
