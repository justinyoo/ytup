using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Core.Playlists;

public static class PlaylistUrls
{
    public static string Watch(string playlistId) => $"https://www.youtube.com/playlist?list={playlistId}";
}

/// <summary>A YouTube playlist returned by <c>playlists.list</c>, <c>playlists.insert</c>, or <c>playlists.update</c>.</summary>
public sealed record PlaylistDetails
{
    public required string PlaylistId { get; init; }

    public string? ChannelId { get; init; }

    public string? ChannelTitle { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public required string PrivacyStatus { get; init; }

    public string? DefaultLanguage { get; init; }

    public int ItemCount { get; init; }

    public DateTimeOffset? PublishedAt { get; init; }

    public IReadOnlyDictionary<string, LocalizedMetadata> Localizations { get; init; } =
        new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal);

    public string Url => PlaylistUrls.Watch(PlaylistId);
}

/// <summary>A video entry inside a YouTube playlist returned by <c>playlistItems.list</c>, <c>insert</c>, or <c>update</c>.</summary>
public sealed record PlaylistItemDetails
{
    public required string ItemId { get; init; }

    public required string PlaylistId { get; init; }

    public required string VideoId { get; init; }

    /// <summary>Zero-based position as returned by the YouTube Data API v3 (<c>0</c> is the first video).</summary>
    public int ZeroBasedPosition { get; init; }

    /// <summary>One-based position displayed to users and accepted by CLI <c>--position</c> (<c>1</c> is the first video).</summary>
    public int Position => ZeroBasedPosition + 1;

    public string? Title { get; init; }

    public string? VideoOwnerChannelId { get; init; }

    public string? VideoOwnerChannelTitle { get; init; }

    public string? PrivacyStatus { get; init; }

    public DateTimeOffset? AddedAt { get; init; }

    public DateTimeOffset? VideoPublishedAt { get; init; }

    public string WatchUrl => $"https://youtu.be/{VideoId}";
}

public sealed record PlaylistListResult(IReadOnlyList<PlaylistDetails> Items, int ApiCallCount);

public sealed record PlaylistItemListResult(IReadOnlyList<PlaylistItemDetails> Items, int ApiCallCount);

/// <summary>Payload for <c>playlists.insert</c>.</summary>
public sealed record PlaylistInsertRequest
{
    public required string Title { get; init; }

    public string? Description { get; init; }

    public required string PrivacyStatus { get; init; }

    public string? DefaultLanguage { get; init; }

    public IReadOnlyList<LocalizedMetadata>? Localizations { get; init; }
}

/// <summary>
/// Payload for <c>playlists.update</c>. <c>snippet</c> is always sent with every preserved field because YouTube clears omitted
/// <c>description</c>, <c>defaultLanguage</c>, and <c>localizations</c> values. <c>status</c> is sent only when
/// <see cref="PrivacyStatus"/> is non-null.
/// </summary>
public sealed record PlaylistUpdatePayload
{
    public required string PlaylistId { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public string? DefaultLanguage { get; init; }

    public string? PrivacyStatus { get; init; }

    public IReadOnlyList<LocalizedMetadata>? Localizations { get; init; }
}
