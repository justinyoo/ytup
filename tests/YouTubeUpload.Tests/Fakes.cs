using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Update;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

/// <summary>Records every call, in order, and fails on demand.</summary>
internal sealed class FakeYouTubeClient : IYouTubeClient
{
    public List<string> Calls { get; } = [];

    public VideoInsertRequest? Inserted { get; private set; }

    public List<VideoStatusSettings> StatusUpdates { get; } = [];

    public List<VideoUpdatePayload> VideoUpdates { get; } = [];

    public VideoStatusSettings CurrentStatus { get; set; } = new() { PrivacyStatus = "private" };

    public VideoDetails CurrentVideo { get; set; } = new()
    {
        VideoId = "dQw4w9WgXcQ",
        ChannelId = "UCchannel123",
        ChannelTitle = "Test Channel",
        Snippet = new VideoSnippetSettings
        {
            Title = "Original Title",
            Description = "Original description",
            Tags = ["original", "tag"],
            CategoryId = "28",
            DefaultLanguage = "en",
            DefaultAudioLanguage = "en",
        },
        Status = new VideoStatusSettings
        {
            PrivacyStatus = "unlisted",
            Embeddable = true,
            License = "youtube",
            PublicStatsViewable = true,
            SelfDeclaredMadeForKids = false,
            ContainsSyntheticMedia = false,
        },
        Localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal)
        {
            ["ko"] = new("ko", "기존 한국어 제목", "기존 한국어 설명"),
        },
    };

    public List<ExistingCaptionTrack> ExistingCaptions { get; } = [];

    public Dictionary<string, List<ExistingPlaylistItem>> ExistingPlaylistItems { get; } = new(StringComparer.Ordinal);

    public Uri? ResumedFrom { get; private set; }

    public Func<string, Exception?> FailOn { get; set; } = _ => null;

    /// <summary>Simulates an interruption after the session starts and half the bytes are sent.</summary>
    public bool InterruptUpload { get; set; }

    public bool SessionExpired { get; set; }

    public ChannelInfo? Channel { get; set; }

    public string? InsertedChannelId { get; set; }

    public string? InsertedChannelTitle { get; set; }

    public string NextVideoId { get; set; } = "video-123";

    public Task<ChannelInfo?> GetMyChannelAsync(CancellationToken cancellationToken)
    {
        Record("channels.list");
        return Task.FromResult(Channel);
    }

    public Task<VideoInsertResult> InsertVideoAsync(
        VideoInsertRequest request,
        Stream content,
        Uri? resumeSessionUri,
        Action<Uri> onSessionStarted,
        IProgress<long> progress,
        CancellationToken cancellationToken)
    {
        Record(resumeSessionUri is null ? "videos.insert" : "videos.insert(resume)");
        Inserted = request;
        ResumedFrom = resumeSessionUri;

        if (resumeSessionUri is not null && SessionExpired)
        {
            SessionExpired = false;
            throw new UploadSessionExpiredException("expired");
        }

        if (resumeSessionUri is null)
        {
            onSessionStarted(new Uri("https://www.googleapis.com/upload/youtube/v3/videos?uploadType=resumable&upload_id=session-1"));
        }

        progress.Report(content.Length / 2);
        if (InterruptUpload)
        {
            InterruptUpload = false;
            throw new IOException("The network connection was lost.");
        }

        content.Seek(0, SeekOrigin.End);
        progress.Report(content.Length);
        return Task.FromResult(new VideoInsertResult(NextVideoId, InsertedChannelId, InsertedChannelTitle));
    }

    public Task SetThumbnailAsync(string videoId, Stream content, string contentType, CancellationToken cancellationToken)
    {
        Record($"thumbnails.set({contentType})");
        return Task.CompletedTask;
    }

    public Task InsertCaptionAsync(string videoId, string language, string? name, Stream content, CancellationToken cancellationToken)
    {
        Record($"captions.insert({language})");
        return Task.CompletedTask;
    }

    public Task InsertPlaylistItemAsync(string playlistId, string videoId, CancellationToken cancellationToken)
    {
        Record($"playlistItems.insert({playlistId})");
        return Task.CompletedTask;
    }

    public Task<VideoStatusSettings> GetVideoStatusAsync(string videoId, CancellationToken cancellationToken)
    {
        Record("videos.list");
        return Task.FromResult(CurrentStatus);
    }

    public Task UpdateVideoStatusAsync(string videoId, VideoStatusSettings status, CancellationToken cancellationToken)
    {
        Record("videos.update");
        StatusUpdates.Add(status);
        CurrentStatus = status;
        return Task.CompletedTask;
    }

    public Task<VideoDetails> GetVideoAsync(string videoId, CancellationToken cancellationToken)
    {
        Record($"videos.list({videoId})");
        return Task.FromResult(CurrentVideo with { VideoId = videoId });
    }

    public Task UpdateVideoAsync(VideoUpdatePayload payload, CancellationToken cancellationToken)
    {
        var parts = new List<string>(3);
        if (payload.Snippet is not null)
        {
            parts.Add("snippet");
        }

        if (payload.Status is not null)
        {
            parts.Add("status");
        }

        if (payload.Localizations is not null)
        {
            parts.Add("localizations");
        }

        Record($"videos.update({string.Join(',', parts)})");
        VideoUpdates.Add(payload);
        CurrentVideo = CurrentVideo with
        {
            VideoId = payload.VideoId,
            Snippet = payload.Snippet ?? CurrentVideo.Snippet,
            Status = payload.Status ?? CurrentVideo.Status,
            Localizations = payload.Localizations is null
                ? CurrentVideo.Localizations
                : payload.Localizations.ToDictionary(item => item.Language, item => item, StringComparer.Ordinal),
        };
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ExistingCaptionTrack>> ListCaptionsAsync(string videoId, CancellationToken cancellationToken)
    {
        Record($"captions.list({videoId})");
        return Task.FromResult<IReadOnlyList<ExistingCaptionTrack>>([.. ExistingCaptions]);
    }

    public Task UpdateCaptionAsync(string captionId, Stream content, CancellationToken cancellationToken)
    {
        Record($"captions.update({captionId})");
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ExistingPlaylistItem>> ListPlaylistItemsAsync(string playlistId, string videoId, CancellationToken cancellationToken)
    {
        Record($"playlistItems.list({playlistId})");
        IReadOnlyList<ExistingPlaylistItem> items = ExistingPlaylistItems.TryGetValue(playlistId, out var list) ? [.. list] : [];
        return Task.FromResult(items);
    }

    public Task DeletePlaylistItemAsync(string playlistItemId, CancellationToken cancellationToken)
    {
        Record($"playlistItems.delete({playlistItemId})");
        return Task.CompletedTask;
    }

    private void Record(string call)
    {
        Calls.Add(call);
        if (FailOn(call) is { } exception)
        {
            throw exception;
        }
    }
}

internal sealed class InMemoryStateStore : IUploadStateStore
{
    public Dictionary<string, UploadState> States { get; } = [];

    public int Saves { get; private set; }

    public string Describe(string key) => key;

    public UploadState? Load(string key) => States.GetValueOrDefault(key);

    public StoredUploadState? FindByVideoId(string videoId) =>
        States
            .Where(pair => string.Equals(pair.Value.VideoId, videoId, StringComparison.Ordinal))
            .OrderByDescending(pair => pair.Value.UpdatedAt)
            .Select(pair => new StoredUploadState(pair.Key, pair.Value))
            .FirstOrDefault();

    public void Save(string key, UploadState state)
    {
        Saves++;
        States[key] = state;
    }

    public void Delete(string key) => States.Remove(key);
}

internal sealed class RecordingObserver : IUploadObserver
{
    public List<string> Events { get; } = [];

    public void OnStepStarted(UploadStep step, int number, int total) => Events.Add($"start {step.Kind}");

    public void OnUploadProgress(long bytesSent, long totalBytes) => Events.Add($"progress {bytesSent}/{totalBytes}");

    public void OnStepCompleted(UploadStep step) => Events.Add($"done {step.Kind}");

    public void OnWarning(string message) => Events.Add($"warning {message}");
}

internal sealed class RecordingUpdateObserver : IUpdateObserver
{
    public List<string> Events { get; } = [];

    public void OnStepStarted(UpdateStep step, int number, int total) => Events.Add($"start {step.Kind}");

    public void OnStepCompleted(UpdateStep step) => Events.Add($"done {step.Kind}");

    public void OnWarning(string message) => Events.Add($"warning {message}");
}
