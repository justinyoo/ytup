using System.Globalization;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Core.Update;

public enum UpdateStepKind
{
    VideoMetadata,
    Thumbnail,
    CaptionInsert,
    CaptionUpdate,
    PlaylistInsert,
    PlaylistDelete,
}

public sealed record UpdateFieldChange(string Field, string Current, string New);

public sealed record UpdateReadCall(string ApiCall, int QuotaUnits, string Scope);

public sealed record UpdateStep(UpdateStepKind Kind, string Title, string ApiCalls, int QuotaUnits, string Scope)
{
    public CaptionTrack? Caption { get; init; }

    public string? CaptionId { get; init; }

    public string? PlaylistId { get; init; }

    public string? PlaylistItemId { get; init; }
}

public sealed record UpdatePlan
{
    public required VideoDetails Current { get; init; }

    public required UpdatePatch Patch { get; init; }

    public VideoUpdatePayload? VideoPayload { get; init; }

    public IReadOnlyList<LocalizedMetadata> ResultingNonDefaultLocalizations { get; init; } = [];

    public IReadOnlyList<UpdateFieldChange> Changes { get; init; } = [];

    public IReadOnlyList<string> Notes { get; init; } = [];

    public IReadOnlyList<UpdateReadCall> ReadCalls { get; init; } = [];

    public IReadOnlyList<UpdateStep> Steps { get; init; } = [];

    public bool IsNoOp => Steps.Count == 0;

    public IReadOnlySet<string> WriteRequiredScopes =>
        Steps.Select(step => step.Scope).ToHashSet(StringComparer.Ordinal);

    public IReadOnlySet<string> AllRequiredScopes =>
        ReadCalls.Select(call => call.Scope).Concat(Steps.Select(step => step.Scope)).ToHashSet(StringComparer.Ordinal);

    public int ReadQuotaUnits => ReadCalls.Sum(call => call.QuotaUnits);

    public int WriteQuotaUnits => Steps.Sum(step => step.QuotaUnits);

    public int TotalQuotaUnits => ReadQuotaUnits + WriteQuotaUnits;
}

public sealed record UpdatePlanResult(UpdatePlan? Plan, IReadOnlyList<ValidationIssue> Issues)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

/// <summary>
/// Merges requested edits onto a video's current YouTube values, computes field-by-field diffs, selects only changed
/// <c>videos.update</c> parts, and plans thumbnail, caption, and playlist operations with least-privilege scopes.
/// </summary>
public static class UpdatePlanner
{
    public const int VideoListQuota = 1;
    public const int VideoUpdateQuota = 50;
    public const int ThumbnailQuota = 50;
    public const int CaptionListQuota = 50;
    public const int CaptionInsertQuota = 400;
    public const int CaptionUpdateQuota = 450;
    public const int PlaylistListQuota = 1;
    public const int PlaylistInsertQuota = 50;
    public const int PlaylistDeleteQuota = 50;

    public static UpdatePlanResult Create(
        VideoDetails current,
        UpdatePatch patch,
        UploadState? savedState = null,
        IReadOnlyList<ExistingCaptionTrack>? existingCaptions = null,
        IReadOnlyDictionary<string, IReadOnlyList<ExistingPlaylistItem>>? existingPlaylistItems = null)
    {
        var issues = new List<ValidationIssue>();
        var changes = new List<UpdateFieldChange>();
        var notes = new List<string>();
        var readCalls = new List<UpdateReadCall> { new("videos.list", VideoListQuota, YouTubeScopes.ReadOnly) };
        var steps = new List<UpdateStep>();

        // 1. Snippet merge (always preserve Title, CategoryId, Description, Tags, DefaultLanguage, DefaultAudioLanguage).
        var currentSnippet = current.Snippet;
        var currentDescription = string.IsNullOrEmpty(currentSnippet.Description)
            ? null
            : MetadataValidator.NormalizeText(currentSnippet.Description);

        var newTitle = patch.Title ?? currentSnippet.Title;
        var newDescription = patch.ClearDescription
            ? null
            : patch.Description is not null
                ? MetadataValidator.NormalizeText(patch.Description)
                : currentDescription;
        var newTags = patch.ClearTags
            ? []
            : patch.Tags is not null
                ? patch.Tags
                : currentSnippet.Tags;
        var newCategoryId = patch.CategoryId ?? currentSnippet.CategoryId;
        var newDefaultLanguage = patch.Language ?? currentSnippet.DefaultLanguage;
        var newDefaultAudioLanguage = patch.Language ?? currentSnippet.DefaultAudioLanguage;

        var snippetChanged = false;
        if (patch.Title is not null && !string.Equals(newTitle, currentSnippet.Title, StringComparison.Ordinal))
        {
            snippetChanged = true;
            changes.Add(new UpdateFieldChange("Title", currentSnippet.Title, newTitle));
        }

        if ((patch.ClearDescription || patch.Description is not null)
            && !string.Equals(newDescription, currentDescription, StringComparison.Ordinal))
        {
            snippetChanged = true;
            changes.Add(new UpdateFieldChange("Description", FormatDescription(currentDescription), FormatDescription(newDescription)));
        }

        if ((patch.ClearTags || patch.Tags is not null)
            && !TagsEqual(currentSnippet.Tags, newTags))
        {
            snippetChanged = true;
            changes.Add(new UpdateFieldChange("Tags", FormatTags(currentSnippet.Tags), FormatTags(newTags)));
        }

        if (patch.CategoryId is not null && !string.Equals(newCategoryId, currentSnippet.CategoryId, StringComparison.Ordinal))
        {
            snippetChanged = true;
            changes.Add(new UpdateFieldChange("Category", VideoCategories.Describe(currentSnippet.CategoryId), VideoCategories.Describe(newCategoryId)));
        }

        if (patch.Language is not null
            && (!string.Equals(newDefaultLanguage, currentSnippet.DefaultLanguage, StringComparison.Ordinal)
                || !string.Equals(newDefaultAudioLanguage, currentSnippet.DefaultAudioLanguage, StringComparison.Ordinal)))
        {
            snippetChanged = true;
            changes.Add(new UpdateFieldChange("Language", FormatOptional(currentSnippet.DefaultLanguage), newDefaultLanguage!));
        }

        var mergedSnippet = snippetChanged
            ? new VideoSnippetSettings
            {
                Title = newTitle,
                Description = newDescription,
                Tags = newTags,
                CategoryId = newCategoryId,
                DefaultLanguage = newDefaultLanguage,
                DefaultAudioLanguage = newDefaultAudioLanguage,
            }
            : null;

        // 2. Status merge (always carry over PrivacyStatus for forced-private / members-only videos and every mutable field).
        var currentStatus = current.Status;
        var currentPrivacy = ParsePrivacyOrDefault(currentStatus.PrivacyStatus);
        var newPrivacyStatus = patch.Publish is { } publishPatch
            ? publishPatch.PublishAt is not null ? PrivacyStatus.Private.ToApiValue() : publishPatch.Privacy.ToApiValue()
            : currentStatus.PrivacyStatus;
        var newPublishAt = patch.Publish is not null ? patch.Publish.PublishAt : currentStatus.PublishAt;
        var newEmbeddable = patch.Embeddable ?? currentStatus.Embeddable;
        var newLicense = patch.License?.ToApiValue() ?? currentStatus.License;
        var newPublicStats = patch.PublicStatsViewable ?? currentStatus.PublicStatsViewable;
        var newMadeForKids = patch.SelfDeclaredMadeForKids ?? currentStatus.SelfDeclaredMadeForKids;
        var newSyntheticMedia = patch.ContainsSyntheticMedia ?? currentStatus.ContainsSyntheticMedia;

        var statusChanged = false;
        if (patch.Publish is not null
            && (!string.Equals(newPrivacyStatus, currentStatus.PrivacyStatus, StringComparison.OrdinalIgnoreCase)
                || !TimestampsEqual(newPublishAt, currentStatus.PublishAt)))
        {
            statusChanged = true;
            changes.Add(new UpdateFieldChange(
                "Visibility",
                UploadPlanner.DescribeVisibility(currentPrivacy, currentStatus.PublishAt, asAction: false),
                UploadPlanner.DescribeVisibility(patch.Publish.Privacy, newPublishAt, asAction: false)));
        }

        if (patch.SelfDeclaredMadeForKids is not null && newMadeForKids != currentStatus.SelfDeclaredMadeForKids)
        {
            statusChanged = true;
            changes.Add(new UpdateFieldChange("Made for kids", FormatFlag(currentStatus.SelfDeclaredMadeForKids), FormatFlag(newMadeForKids)));
        }

        if (patch.ContainsSyntheticMedia is not null && newSyntheticMedia != currentStatus.ContainsSyntheticMedia)
        {
            statusChanged = true;
            changes.Add(new UpdateFieldChange("Altered or synthetic content", FormatFlag(currentStatus.ContainsSyntheticMedia), FormatFlag(newSyntheticMedia)));
        }

        if (patch.Embeddable is not null && newEmbeddable != currentStatus.Embeddable)
        {
            statusChanged = true;
            changes.Add(new UpdateFieldChange("Embeddable", FormatFlag(currentStatus.Embeddable), FormatFlag(newEmbeddable)));
        }

        if (patch.PublicStatsViewable is not null && newPublicStats != currentStatus.PublicStatsViewable)
        {
            statusChanged = true;
            changes.Add(new UpdateFieldChange("Public stats", FormatFlag(currentStatus.PublicStatsViewable), FormatFlag(newPublicStats)));
        }

        if (patch.License is not null && !string.Equals(newLicense, currentStatus.License, StringComparison.OrdinalIgnoreCase))
        {
            statusChanged = true;
            changes.Add(new UpdateFieldChange("License", FormatOptional(currentStatus.License), newLicense!));
        }

        var mergedStatus = statusChanged
            ? new VideoStatusSettings
            {
                PrivacyStatus = newPrivacyStatus,
                PublishAt = newPublishAt,
                Embeddable = newEmbeddable,
                License = newLicense,
                PublicStatsViewable = newPublicStats,
                SelfDeclaredMadeForKids = newMadeForKids,
                ContainsSyntheticMedia = newSyntheticMedia,
            }
            : null;

        // 3. Localizations merge (merge by language case-insensitively, allow partial updates of existing languages, support removal).
        var currentNonDefault = new Dictionary<string, LocalizedMetadata>(StringComparer.OrdinalIgnoreCase);
        foreach (var (lang, entry) in current.Localizations)
        {
            if (!string.IsNullOrWhiteSpace(currentSnippet.DefaultLanguage)
                && string.Equals(lang, currentSnippet.DefaultLanguage, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            currentNonDefault[lang] = entry with { Description = MetadataValidator.NormalizeText(entry.Description) };
        }

        var workingLocalizations = new Dictionary<string, LocalizedMetadata>(currentNonDefault, StringComparer.OrdinalIgnoreCase);

        if (patch.Language is not null && !string.IsNullOrWhiteSpace(newDefaultLanguage)
            && workingLocalizations.ContainsKey(newDefaultLanguage)
            && !patch.RemoveLocalizations.Contains(newDefaultLanguage, StringComparer.OrdinalIgnoreCase))
        {
            issues.Add(ValidationIssue.Error("language",
                $"This video already has a '{newDefaultLanguage}' localization. Pass --remove-localization {newDefaultLanguage} when changing the default language to '{newDefaultLanguage}'."));
        }

        foreach (var lang in patch.RemoveLocalizations)
        {
            if (!workingLocalizations.Remove(lang))
            {
                issues.Add(ValidationIssue.Warning("--remove-localization", $"No '{lang}' localization exists on this video; skipping removal."));
            }
        }

        foreach (var locPatch in patch.Localizations)
        {
            var lang = locPatch.Language;
            if (!string.IsNullOrWhiteSpace(newDefaultLanguage)
                && string.Equals(lang, newDefaultLanguage, StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(ValidationIssue.Error($"localizations.{lang}",
                    $"The localization language '{lang}' matches the default language '{newDefaultLanguage}'. Update the top-level title and description instead."));
                continue;
            }

            if (workingLocalizations.TryGetValue(lang, out var existing))
            {
                var updatedTitle = locPatch.Title ?? existing.Title;
                var updatedDescription = locPatch.Description is not null
                    ? MetadataValidator.NormalizeText(locPatch.Description)
                    : existing.Description;
                workingLocalizations[existing.Language] = new LocalizedMetadata(existing.Language, updatedTitle, updatedDescription);
            }
            else
            {
                var validNew = true;
                if (string.IsNullOrWhiteSpace(locPatch.Title))
                {
                    issues.Add(ValidationIssue.Error($"localizations.{lang}.title", $"Adding a new '{lang}' localization requires a title."));
                    validNew = false;
                }

                if (string.IsNullOrWhiteSpace(locPatch.Description))
                {
                    issues.Add(ValidationIssue.Error($"localizations.{lang}.description", $"Adding a new '{lang}' localization requires a description (or descriptionFile)."));
                    validNew = false;
                }

                if (validNew)
                {
                    workingLocalizations[lang] = new LocalizedMetadata(lang, locPatch.Title!, MetadataValidator.NormalizeText(locPatch.Description!));
                }
            }
        }

        if (workingLocalizations.Count > 0 && string.IsNullOrWhiteSpace(newDefaultLanguage))
        {
            issues.Add(ValidationIssue.Error("language",
                "No default language is set on this video. Pass --language when adding or updating localizations."));
        }

        var localizationsChanged = false;
        var allLanguages = currentNonDefault.Keys
            .Union(workingLocalizations.Keys, StringComparer.OrdinalIgnoreCase)
            .OrderBy(lang => lang, StringComparer.OrdinalIgnoreCase);

        foreach (var lang in allLanguages)
        {
            var had = currentNonDefault.TryGetValue(lang, out var before);
            var has = workingLocalizations.TryGetValue(lang, out var after);
            if (had && !has)
            {
                localizationsChanged = true;
                changes.Add(new UpdateFieldChange($"Localization ({before!.Language})", FormatLocalization(before), "(removed)"));
            }
            else if (!had && has)
            {
                localizationsChanged = true;
                changes.Add(new UpdateFieldChange($"Localization ({after!.Language})", "(not set)", FormatLocalization(after)));
            }
            else if (had && has && (!string.Equals(before!.Title, after!.Title, StringComparison.Ordinal)
                || !string.Equals(before.Description, after.Description, StringComparison.Ordinal)))
            {
                localizationsChanged = true;
                changes.Add(new UpdateFieldChange($"Localization ({after.Language})", FormatLocalization(before), FormatLocalization(after)));
            }
        }

        IReadOnlyList<LocalizedMetadata>? payloadLocalizations = null;
        if (localizationsChanged)
        {
            if (workingLocalizations.Count > 0)
            {
                payloadLocalizations = workingLocalizations.Values.OrderBy(item => item.Language, StringComparer.OrdinalIgnoreCase).ToList();
            }
            else if (!string.IsNullOrWhiteSpace(newDefaultLanguage))
            {
                // YouTube ignores an empty localizations map on videos.update; sending only the default language clears all non-default entries.
                payloadLocalizations = [new LocalizedMetadata(newDefaultLanguage, newTitle, newDescription ?? string.Empty)];
            }
            else
            {
                issues.Add(ValidationIssue.Error("localizations",
                    "Can't remove the last localization because this video has no default language set. Pass --language or remove it in YouTube Studio."));
            }
        }

        VideoUpdatePayload? videoPayload = null;
        if (snippetChanged || statusChanged || localizationsChanged)
        {
            videoPayload = new VideoUpdatePayload
            {
                VideoId = current.VideoId,
                Snippet = mergedSnippet,
                Status = mergedStatus,
                Localizations = payloadLocalizations,
            };

            var parts = new List<string>(3);
            if (mergedSnippet is not null)
            {
                parts.Add("snippet");
            }

            if (mergedStatus is not null)
            {
                parts.Add("status");
            }

            if (payloadLocalizations is not null)
            {
                parts.Add("localizations");
            }

            steps.Add(new UpdateStep(
                UpdateStepKind.VideoMetadata,
                $"Update video metadata ({string.Join(", ", parts)})",
                "videos.update",
                VideoUpdateQuota,
                YouTubeScopes.ForceSsl));
        }

        // 4. Thumbnail
        if (patch.Thumbnail is { } thumbnail)
        {
            if (newCategoryId == VideoCategories.MoviesId && thumbnail.Length > MetadataLimits.MoviesThumbnailMaxBytes)
            {
                issues.Add(ValidationIssue.Error("thumbnail",
                    $"The thumbnail is larger than {InputFileGuard.FormatBytes(MetadataLimits.MoviesThumbnailMaxBytes)}, the limit for videos in the Movies category."));
            }
            else if (!patch.ThumbnailFromCli
                && !patch.ForceThumbnail
                && savedState?.ThumbnailFingerprint is { } savedThumb
                && string.Equals(savedThumb, thumbnail.Fingerprint, StringComparison.Ordinal))
            {
                notes.Add("Thumbnail matches the last uploaded or updated file; skipped (pass --force-thumbnail or --thumbnail to re-upload).");
            }
            else
            {
                changes.Add(new UpdateFieldChange(
                    "Thumbnail",
                    "(current)",
                    $"{thumbnail.DisplayPath} ({InputFileGuard.FormatBytes(thumbnail.Length)})"));
                steps.Add(new UpdateStep(
                    UpdateStepKind.Thumbnail,
                    "Set the custom thumbnail",
                    "thumbnails.set",
                    ThumbnailQuota,
                    YouTubeScopes.Upload));
            }
        }

        // 5. Captions (add or replace non-ASR track)
        var captionsToRun = new List<CaptionPatch>();
        foreach (var captionPatch in patch.Captions)
        {
            if (!captionPatch.FromCli
                && savedState?.CaptionFingerprints is not null
                && savedState.CaptionFingerprints.TryGetValue(captionPatch.Track.Key, out var savedFp)
                && string.Equals(savedFp, captionPatch.Track.File.Fingerprint, StringComparison.Ordinal))
            {
                notes.Add($"Caption '{captionPatch.Track.Language}' matches the last uploaded or updated file; skipped (pass --caption to force an update).");
                continue;
            }

            captionsToRun.Add(captionPatch);
        }

        if (captionsToRun.Count > 0)
        {
            readCalls.Add(new UpdateReadCall("captions.list", CaptionListQuota, YouTubeScopes.ForceSsl));
            var existingNonAsr = (existingCaptions ?? [])
                .Where(track => !track.IsAutomatic)
                .ToList();

            foreach (var captionPatch in captionsToRun)
            {
                var track = captionPatch.Track;
                var match = existingNonAsr.FirstOrDefault(existing => string.Equals(existing.Key, track.Key, StringComparison.Ordinal));
                var label = track.Name is null ? $"'{track.Language}'" : $"'{track.Language}' ({track.Name})";

                if (match is not null)
                {
                    if (track.File.Length > MetadataLimits.CaptionUpdateMaxBytes)
                    {
                        issues.Add(ValidationIssue.Error("captions",
                            $"The replacement caption file '{track.File.DisplayPath}' is larger than {InputFileGuard.FormatBytes(MetadataLimits.CaptionUpdateMaxBytes)}, the limit for captions.update."));
                        continue;
                    }

                    changes.Add(new UpdateFieldChange($"Caption ({track.Language})", "existing track", $"replace with {track.File.DisplayPath}"));
                    steps.Add(new UpdateStep(
                        UpdateStepKind.CaptionUpdate,
                        $"Replace the {label} captions",
                        "captions.update",
                        CaptionUpdateQuota,
                        YouTubeScopes.ForceSsl)
                    {
                        Caption = track,
                        CaptionId = match.Id,
                    });
                }
                else
                {
                    changes.Add(new UpdateFieldChange($"Caption ({track.Language})", "(not present)", $"add {track.File.DisplayPath}"));
                    steps.Add(new UpdateStep(
                        UpdateStepKind.CaptionInsert,
                        $"Add the {label} captions",
                        "captions.insert",
                        CaptionInsertQuota,
                        YouTubeScopes.ForceSsl)
                    {
                        Caption = track,
                    });
                }
            }
        }

        // 6. Playlists (add / remove after checking current membership)
        var inspectedPlaylists = patch.PlaylistsToInspect();
        foreach (var _ in inspectedPlaylists)
        {
            readCalls.Add(new UpdateReadCall("playlistItems.list", PlaylistListQuota, YouTubeScopes.ReadOnly));
        }

        foreach (var playlistId in patch.AddPlaylists)
        {
            var items = existingPlaylistItems is not null && existingPlaylistItems.TryGetValue(playlistId, out var found) ? found : [];
            if (items.Count > 0)
            {
                notes.Add($"Video is already in playlist '{playlistId}'; skipped.");
                continue;
            }

            changes.Add(new UpdateFieldChange("Playlist", "(not in playlist)", $"add to {playlistId}"));
            steps.Add(new UpdateStep(
                UpdateStepKind.PlaylistInsert,
                $"Add the video to playlist '{playlistId}'",
                "playlistItems.insert",
                PlaylistInsertQuota,
                YouTubeScopes.ForceSsl)
            {
                PlaylistId = playlistId,
            });
        }

        foreach (var playlistId in patch.RemovePlaylists)
        {
            var items = existingPlaylistItems is not null && existingPlaylistItems.TryGetValue(playlistId, out var found) ? found : [];
            if (items.Count == 0)
            {
                issues.Add(ValidationIssue.Warning("--remove-playlist", $"Video isn't in playlist '{playlistId}'; skipping removal."));
                continue;
            }

            changes.Add(new UpdateFieldChange("Playlist", $"in {playlistId}", $"remove from {playlistId}"));
            foreach (var item in items)
            {
                steps.Add(new UpdateStep(
                    UpdateStepKind.PlaylistDelete,
                    $"Remove the video from playlist '{playlistId}'",
                    "playlistItems.delete",
                    PlaylistDeleteQuota,
                    YouTubeScopes.ForceSsl)
                {
                    PlaylistId = playlistId,
                    PlaylistItemId = item.Id,
                });
            }
        }

        if (issues.Any(issue => issue.Severity == IssueSeverity.Error))
        {
            return new UpdatePlanResult(null, issues);
        }

        var plan = new UpdatePlan
        {
            Current = current,
            Patch = patch,
            VideoPayload = videoPayload,
            ResultingNonDefaultLocalizations = workingLocalizations.Values.OrderBy(item => item.Language, StringComparer.OrdinalIgnoreCase).ToList(),
            Changes = changes,
            Notes = notes,
            ReadCalls = readCalls,
            Steps = steps,
        };

        return new UpdatePlanResult(plan, issues);
    }

    private static bool TagsEqual(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TimestampsEqual(DateTimeOffset? left, DateTimeOffset? right) =>
        (left is null && right is null)
        || (left is { } l && right is { } r && l.ToUniversalTime() == r.ToUniversalTime());

    private static PrivacyStatus ParsePrivacyOrDefault(string? value) => value?.ToLowerInvariant() switch
    {
        "public" => PrivacyStatus.Public,
        "unlisted" => PrivacyStatus.Unlisted,
        _ => PrivacyStatus.Private,
    };

    private static string FormatDescription(string? description)
    {
        if (string.IsNullOrEmpty(description))
        {
            return "(empty)";
        }

        var lines = description.Split('\n');
        var first = lines[0].Length > 50 ? lines[0][..50] + "…" : lines[0];
        var chars = description.EnumerateRunes().Count();
        return $"{first} ({lines.Length} line{(lines.Length == 1 ? string.Empty : "s")}, {chars.ToString("N0", CultureInfo.InvariantCulture)} chars)";
    }

    private static string FormatTags(IReadOnlyList<string> tags) =>
        tags.Count == 0
            ? "(none)"
            : $"{string.Join(", ", tags)} ({MetadataValidator.CombinedTagLength(tags)}/{MetadataLimits.TagsMaxCombinedCharacters})";

    private static string FormatLocalization(LocalizedMetadata loc)
    {
        var lines = loc.Description.Split('\n');
        var chars = loc.Description.EnumerateRunes().Count();
        return $"{loc.Title} ({lines.Length} line{(lines.Length == 1 ? string.Empty : "s")}, {chars.ToString("N0", CultureInfo.InvariantCulture)} chars)";
    }

    private static string FormatFlag(bool? value) => value switch
    {
        true => "yes",
        false => "no",
        null => "(not set)",
    };

    private static string FormatOptional(string? value) => string.IsNullOrWhiteSpace(value) ? "(not set)" : value;
}
