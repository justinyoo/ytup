using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

/// <summary>Records every call, in order, and fails on demand.</summary>
internal sealed class FakeYouTubeClient : IYouTubeClient
{
    public List<string> Calls { get; } = [];

    public VideoInsertRequest? Inserted { get; private set; }

    public List<VideoStatusSettings> StatusUpdates { get; } = [];

    public VideoStatusSettings CurrentStatus { get; set; } = new() { PrivacyStatus = "private" };

    public Uri? ResumedFrom { get; private set; }

    public Func<string, Exception?> FailOn { get; set; } = _ => null;

    /// <summary>Simulates an interruption after the session starts and half the bytes are sent.</summary>
    public bool InterruptUpload { get; set; }

    public bool SessionExpired { get; set; }

    public ChannelInfo? Channel { get; set; }

    public string? InsertedChannelId { get; set; }

    public string? InsertedChannelTitle { get; set; }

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
        return Task.FromResult(new VideoInsertResult("video-123", InsertedChannelId, InsertedChannelTitle));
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
