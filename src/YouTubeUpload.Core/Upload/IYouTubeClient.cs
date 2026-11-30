namespace YouTubeUpload.Core.Upload;

/// <summary>The YouTube Data API calls the upload needs. Implemented by <c>GoogleYouTubeClient</c>; faked in tests.</summary>
public interface IYouTubeClient
{
    /// <summary>
    /// Uploads the video with a resumable upload and returns the new video ID. Pass <paramref name="resumeSessionUri"/> to resume
    /// an interrupted upload. <paramref name="onSessionStarted"/> receives the session URI as soon as the session exists.
    /// </summary>
    /// <exception cref="UploadSessionExpiredException">The session to resume no longer exists.</exception>
    Task<string> InsertVideoAsync(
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
}

public sealed record VideoInsertRequest(
    string Title,
    string? Description,
    IReadOnlyList<string> Tags,
    string? CategoryId,
    string? DefaultLanguage,
    string? DefaultAudioLanguage,
    VideoStatusSettings Status);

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
