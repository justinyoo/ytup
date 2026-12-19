using System.Globalization;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;

namespace YouTubeUpload.Core.Upload;

public enum UploadStepKind
{
    Upload,
    Thumbnail,
    Caption,
    Playlist,
    Publish,
}

/// <param name="QuotaUnits">Units from the shared 10,000-units-a-day bucket. videos.insert has its own bucket instead.</param>
public sealed record UploadStep(UploadStepKind Kind, string Title, string ApiCalls, int QuotaUnits, string Scope)
{
    public CaptionTrack? Caption { get; init; }

    /// <summary>For the upload step: whether a saved upload session is resumed.</summary>
    public bool Resumes { get; init; }
}

public sealed record UploadPlan(UploadRequest Request, string StateKey, UploadState? ExistingState, IReadOnlyList<UploadStep> Steps)
{
    public IReadOnlySet<string> RequiredScopes { get; } = Steps.Select(step => step.Scope).ToHashSet(StringComparer.Ordinal);

    public int QuotaUnits => Steps.Sum(step => step.QuotaUnits);

    public int VideoInsertCalls => Steps.Count(step => step.Kind == UploadStepKind.Upload);

    public string? ExistingVideoId => ExistingState?.VideoId;

    public bool IsComplete => Steps.Count == 0;

    /// <summary>The steps that need the youtube.force-ssl scope.</summary>
    public IEnumerable<UploadStep> ForceSslSteps => Steps.Where(step => step.Scope == YouTubeScopes.ForceSsl);
}

/// <summary>Works out which steps still need to run, the scopes they need, and what they cost.</summary>
public static class UploadPlanner
{
    public const int ThumbnailQuota = 50;
    public const int CaptionQuota = 400;
    public const int PlaylistItemQuota = 50;
    public const int PublishQuota = 51;

    public static UploadPlan Create(UploadRequest request, UploadState? state, string profile = ProfileName.Default)
    {
        var key = UploadState.KeyFor(request.Video, profile);
        var steps = new List<UploadStep>();

        if (state?.VideoId is null)
        {
            var resumes = state?.UploadSessionUri is not null;
            steps.Add(new UploadStep(
                UploadStepKind.Upload,
                resumes ? "Resume the interrupted upload (private)" : "Upload the video as private",
                "videos.insert",
                0,
                YouTubeScopes.Upload) { Resumes = resumes });
        }

        if (request.Thumbnail is { } thumbnail && state?.ThumbnailFingerprint != thumbnail.Fingerprint)
        {
            steps.Add(new UploadStep(UploadStepKind.Thumbnail, "Set the custom thumbnail", "thumbnails.set", ThumbnailQuota, YouTubeScopes.Upload));
        }

        foreach (var caption in request.Captions)
        {
            if (state?.Captions.Contains(caption.Key) == true)
            {
                continue;
            }

            var title = caption.Name is null ? $"Add the '{caption.Language}' captions" : $"Add the '{caption.Language}' captions ({caption.Name})";
            steps.Add(new UploadStep(UploadStepKind.Caption, title, "captions.insert", CaptionQuota, YouTubeScopes.ForceSsl) { Caption = caption });
        }

        if (request.PlaylistId is { } playlistId && state?.Playlists.Contains(playlistId) != true)
        {
            steps.Add(new UploadStep(UploadStepKind.Playlist, "Add the video to the playlist", "playlistItems.insert", PlaylistItemQuota, YouTubeScopes.ForceSsl));
        }

        var appliedPrivacy = state?.AppliedPrivacy ?? PrivacyStatus.Private;
        var appliedPublishAt = state?.AppliedPublishAt;
        if (request.Privacy != appliedPrivacy || request.PublishAt != appliedPublishAt)
        {
            steps.Add(new UploadStep(UploadStepKind.Publish, DescribeVisibility(request.Privacy, request.PublishAt, asAction: true), "videos.list, videos.update", PublishQuota, YouTubeScopes.ForceSsl));
        }

        return new UploadPlan(request, key, state, steps);
    }

    public static string DescribeVisibility(PrivacyStatus privacy, DateTimeOffset? publishAt, bool asAction)
    {
        if (publishAt is { } at)
        {
            var when = at.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture);
            return asAction ? $"Schedule the public release for {when}" : $"Private until {when}, then public";
        }

        return (privacy, asAction) switch
        {
            (PrivacyStatus.Public, true) => "Publish as public",
            (PrivacyStatus.Unlisted, true) => "Publish as unlisted",
            (PrivacyStatus.Private, true) => "Make the video private",
            (PrivacyStatus.Public, false) => "Public",
            (PrivacyStatus.Unlisted, false) => "Unlisted",
            _ => "Private",
        };
    }
}
