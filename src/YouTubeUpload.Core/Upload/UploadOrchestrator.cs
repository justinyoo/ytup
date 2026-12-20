using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Upload;

public interface IUploadObserver
{
    void OnStepStarted(UploadStep step, int number, int total);

    void OnUploadProgress(long bytesSent, long totalBytes);

    void OnStepCompleted(UploadStep step);

    void OnWarning(string message);
}

public sealed record UploadResult(
    string VideoId,
    PrivacyStatus Privacy,
    DateTimeOffset? PublishAt,
    string? ChannelId = null,
    string? ChannelTitle = null)
{
    public string WatchUrl => $"https://youtu.be/{VideoId}";

    public string StudioUrl => $"https://studio.youtube.com/video/{VideoId}/edit";
}

/// <summary>A user-facing upload error that leaves the saved progress in place.</summary>
public sealed class UploadException(string message, Exception? innerException = null) : Exception(message, innerException);

/// <summary>A step failed. Earlier steps are saved, and the video is still private unless the publish step had already run.</summary>
public sealed class UploadStepFailedException(UploadStep step, string? videoId, Exception innerException)
    : Exception($"{step.Title} failed: {innerException.Message}", innerException)
{
    public UploadStep Step { get; } = step;

    public string? VideoId { get; } = videoId;
}

/// <summary>
/// Runs the planned steps in order: upload as private, thumbnail, captions, playlist, then publish. Progress is saved after every
/// step, and the video's visibility changes only in the last step.
/// </summary>
public sealed class UploadOrchestrator(
    IYouTubeClient client,
    IUploadStateStore stateStore,
    InputFileGuard guard,
    TimeProvider timeProvider,
    IUploadObserver observer)
{
    /// <summary>A scheduled time must still be at least this far away when the publish step runs.</summary>
    public static readonly TimeSpan MinimumScheduleLead = TimeSpan.FromMinutes(1);

    private readonly IYouTubeClient client = client;
    private readonly IUploadStateStore stateStore = stateStore;
    private readonly InputFileGuard guard = guard;
    private readonly TimeProvider timeProvider = timeProvider;
    private readonly IUploadObserver observer = observer;

    public async Task<UploadResult> ExecuteAsync(UploadPlan plan, CancellationToken cancellationToken)
    {
        var run = new Run(this, plan);

        for (var i = 0; i < plan.Steps.Count; i++)
        {
            var step = plan.Steps[i];
            cancellationToken.ThrowIfCancellationRequested();
            observer.OnStepStarted(step, i + 1, plan.Steps.Count);

            try
            {
                var task = step.Kind switch
                {
                    UploadStepKind.Upload => run.UploadAsync(cancellationToken),
                    UploadStepKind.Thumbnail => run.SetThumbnailAsync(cancellationToken),
                    UploadStepKind.Caption => run.AddCaptionAsync(step.Caption!, cancellationToken),
                    UploadStepKind.Playlist => run.AddToPlaylistAsync(cancellationToken),
                    UploadStepKind.Publish => run.PublishAsync(cancellationToken),
                    _ => throw new InvalidOperationException($"Unknown step {step.Kind}."),
                };
                await task.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new UploadStepFailedException(step, run.State.VideoId, ex);
            }

            observer.OnStepCompleted(step);
        }

        var videoId = run.State.VideoId ?? throw new InvalidOperationException("No video ID after the upload.");
        return new UploadResult(
            videoId,
            run.State.AppliedPrivacy ?? PrivacyStatus.Private,
            run.State.AppliedPublishAt,
            run.State.ChannelId,
            run.State.ChannelTitle);
    }

    /// <summary>The state of one execution of a plan.</summary>
    private sealed class Run(UploadOrchestrator owner, UploadPlan plan)
    {
        private readonly UploadRequest request = plan.Request;

        public UploadState State { get; private set; } = plan.ExistingState ?? new UploadState
        {
            VideoPath = plan.Request.Video.DisplayPath,
            VideoFingerprint = plan.Request.Video.Fingerprint,
            CreatedAt = owner.timeProvider.GetUtcNow(),
        };

        private string VideoId => State.VideoId ?? throw new InvalidOperationException("The video hasn't been uploaded yet.");

        public async Task UploadAsync(CancellationToken cancellationToken)
        {
            using var video = owner.guard.Open(request.Video.Path, InputFileKind.Video);
            if (!video.Matches(request.Video))
            {
                throw new UploadException("The video file changed after it was checked. Run the command again.");
            }

            var insert = new VideoInsertRequest(
                request.Title,
                request.Description,
                request.Tags,
                request.CategoryId,
                request.Language,
                request.Language,
                new VideoStatusSettings
                {
                    // Always private first; the publish step changes visibility only after every other step succeeded.
                    PrivacyStatus = PrivacyStatus.Private.ToApiValue(),
                    Embeddable = request.Embeddable,
                    License = request.License?.ToApiValue(),
                    PublicStatsViewable = request.PublicStatsViewable,
                    SelfDeclaredMadeForKids = request.SelfDeclaredMadeForKids,
                    ContainsSyntheticMedia = request.ContainsSyntheticMedia,
                },
                request.Localizations);

            void OnSessionStarted(Uri sessionUri) => Save(State with { UploadSessionUri = sessionUri.AbsoluteUri });

            var progress = new SynchronousProgress(sent => owner.observer.OnUploadProgress(sent, video.Length));
            var resumeUri = State.UploadSessionUri is { } saved ? new Uri(saved) : null;

            VideoInsertResult inserted;
            try
            {
                inserted = await owner.client.InsertVideoAsync(insert, video.Stream, resumeUri, OnSessionStarted, progress, cancellationToken).ConfigureAwait(false);
            }
            catch (UploadSessionExpiredException) when (resumeUri is not null)
            {
                owner.observer.OnWarning("The saved upload session has expired. Starting a new upload.");
                Save(State with { UploadSessionUri = null });
                video.Stream.Position = 0;
                inserted = await owner.client.InsertVideoAsync(insert, video.Stream, null, OnSessionStarted, progress, cancellationToken).ConfigureAwait(false);
            }

            Save(State with
            {
                VideoId = inserted.VideoId,
                ChannelId = inserted.ChannelId ?? State.ChannelId,
                ChannelTitle = inserted.ChannelTitle ?? State.ChannelTitle,
                UploadSessionUri = null,
                AppliedPrivacy = PrivacyStatus.Private,
                AppliedPublishAt = null,
                AppliedMetadata = AppliedMetadataState.FromRequest(request),
            });
        }

        public async Task SetThumbnailAsync(CancellationToken cancellationToken)
        {
            using var thumbnail = owner.guard.Open(request.Thumbnail!.Path, InputFileKind.Thumbnail);
            await owner.client.SetThumbnailAsync(VideoId, thumbnail.Stream, thumbnail.ContentType!, cancellationToken).ConfigureAwait(false);
            Save(State with { ThumbnailFingerprint = thumbnail.ToSnapshot().Fingerprint });
        }

        public async Task AddCaptionAsync(CaptionTrack caption, CancellationToken cancellationToken)
        {
            using var file = owner.guard.Open(caption.File.Path, InputFileKind.Caption);
            await owner.client.InsertCaptionAsync(VideoId, caption.Language, caption.Name, file.Stream, cancellationToken).ConfigureAwait(false);
            var fingerprints = new Dictionary<string, string>(
                State.CaptionFingerprints ?? new Dictionary<string, string>(StringComparer.Ordinal),
                StringComparer.Ordinal)
            {
                [caption.Key] = caption.File.Fingerprint,
            };
            Save(State with
            {
                Captions = State.Captions.Contains(caption.Key, StringComparer.Ordinal) ? State.Captions : [.. State.Captions, caption.Key],
                CaptionFingerprints = fingerprints,
            });
        }

        public async Task AddToPlaylistAsync(CancellationToken cancellationToken)
        {
            var playlistId = request.PlaylistId!;
            await owner.client.InsertPlaylistItemAsync(playlistId, VideoId, cancellationToken).ConfigureAwait(false);
            Save(State with { Playlists = [.. State.Playlists, playlistId] });
        }

        public async Task PublishAsync(CancellationToken cancellationToken)
        {
            var videoId = VideoId;
            if (request.PublishAt is { } at && at - owner.timeProvider.GetUtcNow() < MinimumScheduleLead)
            {
                throw new UploadException(
                    "The scheduled publish time has passed (or is less than a minute away), so the video stays private. " +
                    "Run the command again with a later --publish-at, or with --privacy public to publish now.");
            }

            // videos.update replaces the whole status part, so carry over every mutable field that wasn't specified.
            var current = await owner.client.GetVideoStatusAsync(videoId, cancellationToken).ConfigureAwait(false);
            var target = new VideoStatusSettings
            {
                PrivacyStatus = request.PublishAt is null ? request.Privacy.ToApiValue() : PrivacyStatus.Private.ToApiValue(),
                PublishAt = request.PublishAt,
                Embeddable = request.Embeddable ?? current.Embeddable,
                License = request.License?.ToApiValue() ?? current.License,
                PublicStatsViewable = request.PublicStatsViewable ?? current.PublicStatsViewable,
                SelfDeclaredMadeForKids = request.SelfDeclaredMadeForKids ?? current.SelfDeclaredMadeForKids,
                ContainsSyntheticMedia = request.ContainsSyntheticMedia ?? current.ContainsSyntheticMedia,
            };

            await owner.client.UpdateVideoStatusAsync(videoId, target, cancellationToken).ConfigureAwait(false);
            var updatedMetadata = State.AppliedMetadata is { } applied
                ? applied with
                {
                    Embeddable = request.Embeddable ?? applied.Embeddable,
                    License = request.License?.ToApiValue() ?? applied.License,
                    PublicStatsViewable = request.PublicStatsViewable ?? applied.PublicStatsViewable,
                    SelfDeclaredMadeForKids = request.SelfDeclaredMadeForKids ?? applied.SelfDeclaredMadeForKids,
                    ContainsSyntheticMedia = request.ContainsSyntheticMedia ?? applied.ContainsSyntheticMedia,
                }
                : null;
            Save(State with
            {
                AppliedPrivacy = request.Privacy,
                AppliedPublishAt = request.PublishAt,
                AppliedMetadata = updatedMetadata,
            });
        }

        private void Save(UploadState updated)
        {
            State = updated with { UpdatedAt = owner.timeProvider.GetUtcNow() };
            owner.stateStore.Save(plan.StateKey, State);
        }
    }

    /// <summary>Reports progress on the calling thread, unlike <see cref="Progress{T}"/>.</summary>
    private sealed class SynchronousProgress(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }
}
