using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Core.Update;

public interface IUpdateObserver
{
    void OnStepStarted(UpdateStep step, int number, int total);

    void OnStepCompleted(UpdateStep step);

    void OnWarning(string message);
}

public sealed record UpdateResult(string VideoId, int AppliedStepCount)
{
    public string WatchUrl => $"https://youtu.be/{VideoId}";

    public string StudioUrl => $"https://studio.youtube.com/video/{VideoId}/edit";
}

/// <summary>An update step failed. Any earlier steps already succeeded on YouTube.</summary>
public sealed class UpdateStepFailedException(UpdateStep step, string videoId, Exception innerException)
    : Exception($"{step.Title} failed: {innerException.Message}", innerException)
{
    public UpdateStep Step { get; } = step;

    public string VideoId { get; } = videoId;
}

/// <summary>Executes an <see cref="UpdatePlan"/> step by step and keeps any matching local <see cref="UploadState"/> synchronized.</summary>
public sealed class UpdateOrchestrator(
    IYouTubeClient client,
    IUploadStateStore? stateStore,
    InputFileGuard guard,
    TimeProvider timeProvider,
    IUpdateObserver observer)
{
    public async Task<UpdateResult> ExecuteAsync(UpdatePlan plan, StoredUploadState? storedState, CancellationToken cancellationToken)
    {
        var stateKey = storedState?.Key;
        var state = storedState?.State;

        for (var i = 0; i < plan.Steps.Count; i++)
        {
            var step = plan.Steps[i];
            cancellationToken.ThrowIfCancellationRequested();
            observer.OnStepStarted(step, i + 1, plan.Steps.Count);

            try
            {
                switch (step.Kind)
                {
                    case UpdateStepKind.VideoMetadata:
                        await UpdateVideoMetadataAsync(plan, cancellationToken).ConfigureAwait(false);
                        state = SyncVideoMetadataState(state, plan);
                        break;

                    case UpdateStepKind.Thumbnail:
                    {
                        using var thumbnail = guard.Open(plan.Patch.Thumbnail!.Path, InputFileKind.Thumbnail);
                        await client.SetThumbnailAsync(plan.Current.VideoId, thumbnail.Stream, thumbnail.ContentType!, cancellationToken).ConfigureAwait(false);
                        if (state is not null)
                        {
                            state = state with { ThumbnailFingerprint = thumbnail.ToSnapshot().Fingerprint };
                        }

                        break;
                    }

                    case UpdateStepKind.CaptionInsert:
                    {
                        var caption = step.Caption!;
                        using var file = guard.Open(caption.File.Path, InputFileKind.Caption);
                        await client.InsertCaptionAsync(plan.Current.VideoId, caption.Language, caption.Name, file.Stream, cancellationToken).ConfigureAwait(false);
                        state = SyncCaptionState(state, caption, file.ToSnapshot().Fingerprint);
                        break;
                    }

                    case UpdateStepKind.CaptionUpdate:
                    {
                        var caption = step.Caption!;
                        using var file = guard.Open(caption.File.Path, InputFileKind.Caption);
                        await client.UpdateCaptionAsync(step.CaptionId!, file.Stream, cancellationToken).ConfigureAwait(false);
                        state = SyncCaptionState(state, caption, file.ToSnapshot().Fingerprint);
                        break;
                    }

                    case UpdateStepKind.PlaylistInsert:
                        await client.InsertPlaylistItemAsync(step.PlaylistId!, plan.Current.VideoId, cancellationToken).ConfigureAwait(false);
                        if (state is not null && !state.Playlists.Contains(step.PlaylistId!, StringComparer.Ordinal))
                        {
                            state = state with { Playlists = [.. state.Playlists, step.PlaylistId!] };
                        }

                        break;

                    case UpdateStepKind.PlaylistDelete:
                        await client.DeletePlaylistItemAsync(step.PlaylistItemId!, cancellationToken).ConfigureAwait(false);
                        if (state is not null && state.Playlists.Contains(step.PlaylistId!, StringComparer.Ordinal))
                        {
                            state = state with { Playlists = state.Playlists.Where(id => !string.Equals(id, step.PlaylistId!, StringComparison.Ordinal)).ToList() };
                        }

                        break;

                    default:
                        throw new InvalidOperationException($"Unknown update step {step.Kind}.");
                }

                if (stateStore is not null && stateKey is not null && state is not null)
                {
                    state = state with { UpdatedAt = timeProvider.GetUtcNow() };
                    stateStore.Save(stateKey, state);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new UpdateStepFailedException(step, plan.Current.VideoId, ex);
            }

            observer.OnStepCompleted(step);
        }

        return new UpdateResult(plan.Current.VideoId, plan.Steps.Count);
    }

    private async Task UpdateVideoMetadataAsync(UpdatePlan plan, CancellationToken cancellationToken)
    {
        var payload = plan.VideoPayload!;
        if (plan.Patch.Publish?.PublishAt is { } at && at - timeProvider.GetUtcNow() < UploadOrchestrator.MinimumScheduleLead)
        {
            throw new UploadException(
                "The scheduled publish time has passed (or is less than a minute away). " +
                "Run the command again with a later --publish-at, or with --privacy public to publish now.");
        }

        await client.UpdateVideoAsync(payload, cancellationToken).ConfigureAwait(false);
    }

    private static UploadState? SyncVideoMetadataState(UploadState? state, UpdatePlan plan)
    {
        if (state is null)
        {
            return null;
        }

        var patch = plan.Patch;
        var payload = plan.VideoPayload!;
        var updated = state;

        if (patch.Publish is { } publish)
        {
            updated = updated with
            {
                AppliedPrivacy = publish.Privacy,
                AppliedPublishAt = publish.PublishAt,
            };
        }

        if (state.AppliedMetadata is { } applied)
        {
            var nextApplied = applied;
            if (payload.Snippet is { } snippet)
            {
                if (patch.Title is not null)
                {
                    nextApplied = nextApplied with { TitleHash = AppliedMetadataState.HashText(snippet.Title) };
                }

                if (patch.Description is not null || patch.ClearDescription)
                {
                    nextApplied = nextApplied with { DescriptionHash = AppliedMetadataState.HashDescription(snippet.Description) };
                }

                if (patch.Tags is not null || patch.ClearTags)
                {
                    nextApplied = nextApplied with { TagsHash = AppliedMetadataState.HashTags(snippet.Tags) };
                }

                if (patch.CategoryId is not null)
                {
                    nextApplied = nextApplied with { CategoryId = snippet.CategoryId };
                }

                if (patch.Language is not null)
                {
                    nextApplied = nextApplied with { Language = snippet.DefaultLanguage };
                }
            }

            if (payload.Localizations is not null)
            {
                nextApplied = nextApplied with
                {
                    LocalizationsHash = AppliedMetadataState.HashLocalizations(plan.ResultingNonDefaultLocalizations),
                };
            }

            if (payload.Status is not null)
            {
                nextApplied = nextApplied with
                {
                    Embeddable = patch.Embeddable ?? nextApplied.Embeddable,
                    License = patch.License?.ToApiValue() ?? nextApplied.License,
                    PublicStatsViewable = patch.PublicStatsViewable ?? nextApplied.PublicStatsViewable,
                    SelfDeclaredMadeForKids = patch.SelfDeclaredMadeForKids ?? nextApplied.SelfDeclaredMadeForKids,
                    ContainsSyntheticMedia = patch.ContainsSyntheticMedia ?? nextApplied.ContainsSyntheticMedia,
                };
            }

            updated = updated with { AppliedMetadata = nextApplied };
        }

        return updated;
    }

    private static UploadState? SyncCaptionState(UploadState? state, CaptionTrack caption, string fingerprint)
    {
        if (state is null)
        {
            return null;
        }

        var fingerprints = new Dictionary<string, string>(
            state.CaptionFingerprints ?? new Dictionary<string, string>(StringComparer.Ordinal),
            StringComparer.Ordinal)
        {
            [caption.Key] = fingerprint,
        };

        return state with
        {
            Captions = state.Captions.Contains(caption.Key, StringComparer.Ordinal) ? state.Captions : [.. state.Captions, caption.Key],
            CaptionFingerprints = fingerprints,
        };
    }
}
