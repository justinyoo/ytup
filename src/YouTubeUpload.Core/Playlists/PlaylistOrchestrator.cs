using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Core.Playlists;

public interface IPlaylistObserver
{
    void OnStepStarted(PlaylistStep step, int number, int total);

    void OnStepCompleted(PlaylistStep step);

    void OnWarning(string message);
}

public sealed record PlaylistItemsExecutionResult(string PlaylistId, int AppliedStepCount)
{
    public string Url => PlaylistUrls.Watch(PlaylistId);
}

/// <summary>A playlist step failed. Any earlier steps already succeeded on YouTube.</summary>
public sealed class PlaylistStepFailedException(PlaylistStep step, string? playlistId, Exception innerException)
    : Exception($"{step.Title} failed: {innerException.Message}", innerException)
{
    public PlaylistStep Step { get; } = step;

    public string? PlaylistId { get; } = playlistId;
}

/// <summary>Executes validated <c>ytup playlist</c> write plans step by step.</summary>
public sealed class PlaylistOrchestrator(IYouTubeClient client, IPlaylistObserver observer)
{
    public async Task<PlaylistDetails> ExecuteCreateAsync(PlaylistCreatePlan plan, CancellationToken cancellationToken)
    {
        var step = plan.Steps[0];
        cancellationToken.ThrowIfCancellationRequested();
        observer.OnStepStarted(step, 1, 1);

        try
        {
            var created = await client.InsertPlaylistAsync(plan.Request, cancellationToken).ConfigureAwait(false);
            observer.OnStepCompleted(step);
            return created;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new PlaylistStepFailedException(step, null, ex);
        }
    }

    public async Task<PlaylistDetails> ExecuteUpdateAsync(PlaylistUpdatePlan plan, CancellationToken cancellationToken)
    {
        var step = plan.Steps[0];
        cancellationToken.ThrowIfCancellationRequested();
        observer.OnStepStarted(step, 1, 1);

        try
        {
            var updated = await client.UpdatePlaylistAsync(plan.Payload!, cancellationToken).ConfigureAwait(false);
            observer.OnStepCompleted(step);
            return updated;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new PlaylistStepFailedException(step, plan.Current.PlaylistId, ex);
        }
    }

    public async Task<PlaylistItemsExecutionResult> ExecuteItemsAsync(PlaylistItemsPlan plan, CancellationToken cancellationToken)
    {
        for (var i = 0; i < plan.Steps.Count; i++)
        {
            var step = plan.Steps[i];
            cancellationToken.ThrowIfCancellationRequested();
            observer.OnStepStarted(step, i + 1, plan.Steps.Count);

            try
            {
                switch (step.Kind)
                {
                    case PlaylistStepKind.AddItem:
                        await client.InsertPlaylistItemAsync(
                            plan.Current.PlaylistId,
                            step.VideoId!,
                            step.Position is { } addPos ? addPos - 1 : null,
                            cancellationToken).ConfigureAwait(false);
                        break;

                    case PlaylistStepKind.RemoveItem:
                        await client.DeletePlaylistItemAsync(step.PlaylistItemId!, cancellationToken).ConfigureAwait(false);
                        break;

                    case PlaylistStepKind.MoveItem:
                        await client.UpdatePlaylistItemPositionAsync(
                            step.PlaylistItemId!,
                            plan.Current.PlaylistId,
                            step.VideoId!,
                            step.Position!.Value - 1,
                            cancellationToken).ConfigureAwait(false);
                        break;

                    default:
                        throw new InvalidOperationException($"Unknown playlist item step {step.Kind}.");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new PlaylistStepFailedException(step, plan.Current.PlaylistId, ex);
            }

            observer.OnStepCompleted(step);
        }

        return new PlaylistItemsExecutionResult(plan.Current.PlaylistId, plan.Steps.Count);
    }
}
