using System.Globalization;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Update;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Core.Playlists;

public enum PlaylistStepKind
{
    Create,
    Update,
    AddItem,
    RemoveItem,
    MoveItem,
}

public sealed record PlaylistStep(
    PlaylistStepKind Kind,
    string Title,
    string ApiCalls,
    int QuotaUnits,
    string Scope)
{
    public string? VideoId { get; init; }

    public string? PlaylistItemId { get; init; }

    /// <summary>Optional 1-based target position for <see cref="PlaylistStepKind.AddItem"/> or <see cref="PlaylistStepKind.MoveItem"/>.</summary>
    public int? Position { get; init; }
}

public sealed record PlaylistCreatePlan
{
    public required PlaylistInsertRequest Request { get; init; }

    public required IReadOnlyList<PlaylistStep> Steps { get; init; }

    public int QuotaUnits => Steps.Sum(step => step.QuotaUnits);

    public IReadOnlySet<string> RequiredScopes => Steps.Select(step => step.Scope).ToHashSet(StringComparer.Ordinal);
}

public sealed record PlaylistUpdatePlan
{
    public required PlaylistDetails Current { get; init; }

    public required PlaylistUpdatePatch Patch { get; init; }

    public PlaylistUpdatePayload? Payload { get; init; }

    public required IReadOnlyList<UpdateFieldChange> Changes { get; init; }

    public required IReadOnlyList<string> Notes { get; init; }

    public required IReadOnlyList<UpdateReadCall> ReadCalls { get; init; }

    public required IReadOnlyList<PlaylistStep> Steps { get; init; }

    public bool IsNoOp => Steps.Count == 0;

    public int ReadQuotaUnits => ReadCalls.Sum(call => call.QuotaUnits);

    public int WriteQuotaUnits => Steps.Sum(step => step.QuotaUnits);

    public int TotalQuotaUnits => ReadQuotaUnits + WriteQuotaUnits;

    public IReadOnlySet<string> WriteRequiredScopes => Steps.Select(step => step.Scope).ToHashSet(StringComparer.Ordinal);
}

public sealed record PlaylistUpdatePlanResult(IReadOnlyList<ValidationIssue> Issues, PlaylistUpdatePlan? Plan)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

public sealed record PlaylistItemsPlan
{
    public required PlaylistDetails Current { get; init; }

    public required IReadOnlyList<UpdateFieldChange> Changes { get; init; }

    public required IReadOnlyList<string> Notes { get; init; }

    public required IReadOnlyList<UpdateReadCall> ReadCalls { get; init; }

    public required IReadOnlyList<PlaylistStep> Steps { get; init; }

    public bool IsNoOp => Steps.Count == 0;

    public int ReadQuotaUnits => ReadCalls.Sum(call => call.QuotaUnits);

    public int WriteQuotaUnits => Steps.Sum(step => step.QuotaUnits);

    public int TotalQuotaUnits => ReadQuotaUnits + WriteQuotaUnits;

    public IReadOnlySet<string> WriteRequiredScopes => Steps.Select(step => step.Scope).ToHashSet(StringComparer.Ordinal);
}

public sealed record PlaylistItemsPlanResult(IReadOnlyList<ValidationIssue> Issues, PlaylistItemsPlan? Plan)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

/// <summary>Builds validated execution plans, before/after diffs, and quota estimates for <c>ytup playlist</c> mutating commands.</summary>
public static class PlaylistPlanner
{
    public const int PlaylistListQuota = 1;
    public const int PlaylistInsertQuota = 50;
    public const int PlaylistUpdateQuota = 50;
    public const int PlaylistItemListQuota = 1;
    public const int PlaylistItemInsertQuota = 50;
    public const int PlaylistItemUpdateQuota = 50;
    public const int PlaylistItemDeleteQuota = 50;

    public static PlaylistCreatePlan PlanCreate(PlaylistInsertRequest request)
    {
        var parts = request.Localizations is { Count: > 0 } ? "snippet, status, localizations" : "snippet, status";
        return new PlaylistCreatePlan
        {
            Request = request,
            Steps =
            [
                new PlaylistStep(
                    PlaylistStepKind.Create,
                    $"Create playlist ({parts})",
                    "playlists.insert",
                    PlaylistInsertQuota,
                    YouTubeScopes.ForceSsl),
            ],
        };
    }

    public static PlaylistUpdatePlanResult PlanUpdate(PlaylistDetails current, PlaylistUpdatePatch patch)
    {
        var issues = new List<ValidationIssue>();
        var changes = new List<UpdateFieldChange>();
        var notes = new List<string>();
        var readCalls = new List<UpdateReadCall> { new("playlists.list", PlaylistListQuota, YouTubeScopes.ReadOnly) };
        var steps = new List<PlaylistStep>();

        var newTitle = patch.Title ?? current.Title;
        var titleChanged = patch.Title is not null && !string.Equals(newTitle, current.Title, StringComparison.Ordinal);
        if (titleChanged)
        {
            changes.Add(new UpdateFieldChange("Title", current.Title, newTitle));
        }

        var currentDescription = string.IsNullOrEmpty(current.Description) ? null : MetadataValidator.NormalizeText(current.Description);
        var newDescription = patch.ClearDescription
            ? null
            : patch.Description is not null
                ? MetadataValidator.NormalizeText(patch.Description)
                : currentDescription;
        var descriptionChanged = (patch.ClearDescription || patch.Description is not null)
            && !string.Equals(newDescription, currentDescription, StringComparison.Ordinal);
        if (descriptionChanged)
        {
            changes.Add(new UpdateFieldChange("Description", FormatDescription(currentDescription), FormatDescription(newDescription)));
        }

        var newPrivacy = patch.Privacy?.ToApiValue() ?? current.PrivacyStatus;
        var privacyChanged = patch.Privacy is not null
            && !string.Equals(newPrivacy, current.PrivacyStatus, StringComparison.OrdinalIgnoreCase);
        if (privacyChanged)
        {
            changes.Add(new UpdateFieldChange("Privacy", current.PrivacyStatus, newPrivacy));
        }

        var newDefaultLanguage = patch.ClearLanguage
            ? null
            : patch.Language ?? current.DefaultLanguage;
        var languageChanged = (patch.ClearLanguage || patch.Language is not null)
            && !string.Equals(newDefaultLanguage, current.DefaultLanguage, StringComparison.Ordinal);
        if (languageChanged)
        {
            changes.Add(new UpdateFieldChange("Language", FormatOptional(current.DefaultLanguage), FormatOptional(newDefaultLanguage)));
        }

        // Merge non-default localizations case-insensitively and preserve untouched entries so playlists.update never clears them.
        var currentNonDefault = new Dictionary<string, LocalizedMetadata>(StringComparer.OrdinalIgnoreCase);
        foreach (var (lang, entry) in current.Localizations)
        {
            if (!string.IsNullOrWhiteSpace(current.DefaultLanguage)
                && string.Equals(lang, current.DefaultLanguage, StringComparison.OrdinalIgnoreCase))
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
                $"This playlist already has a '{newDefaultLanguage}' localization. Pass --remove-localization {newDefaultLanguage} when changing the default language to '{newDefaultLanguage}'."));
        }

        foreach (var lang in patch.RemoveLocalizations)
        {
            if (!workingLocalizations.Remove(lang))
            {
                issues.Add(ValidationIssue.Warning("--remove-localization", $"No '{lang}' localization exists on this playlist; skipping removal."));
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
                if (string.IsNullOrWhiteSpace(locPatch.Title))
                {
                    issues.Add(ValidationIssue.Error($"localizations.{lang}.title", $"Adding a new '{lang}' localization requires a title."));
                }
                else
                {
                    var normalizedDesc = locPatch.Description is null ? string.Empty : MetadataValidator.NormalizeText(locPatch.Description);
                    workingLocalizations[lang] = new LocalizedMetadata(lang, locPatch.Title, normalizedDesc);
                }
            }
        }

        if (workingLocalizations.Count > 0 && string.IsNullOrWhiteSpace(newDefaultLanguage))
        {
            issues.Add(ValidationIssue.Error("language", patch.ClearLanguage
                ? "Can't clear the default language while localizations are set. Remove all localizations with --remove-localization first."
                : "No default language is set on this playlist. Pass --language when adding or updating localizations."));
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

        if (issues.Any(issue => issue.Severity == IssueSeverity.Error))
        {
            return new PlaylistUpdatePlanResult(issues, null);
        }

        PlaylistUpdatePayload? payload = null;
        if (titleChanged || descriptionChanged || privacyChanged || languageChanged || localizationsChanged)
        {
            // Always send preserved non-default localizations when any remain; omitting localizations clears them on YouTube.
            IReadOnlyList<LocalizedMetadata>? preservedLocalizations = workingLocalizations.Count > 0
                ? workingLocalizations.Values.OrderBy(item => item.Language, StringComparer.OrdinalIgnoreCase).ToList()
                : null;

            payload = new PlaylistUpdatePayload
            {
                PlaylistId = current.PlaylistId,
                Title = newTitle,
                Description = newDescription,
                DefaultLanguage = newDefaultLanguage,
                PrivacyStatus = privacyChanged ? newPrivacy : null,
                Localizations = preservedLocalizations,
            };

            var parts = new List<string>(3) { "snippet" };
            if (privacyChanged)
            {
                parts.Add("status");
            }

            if (preservedLocalizations is { Count: > 0 })
            {
                parts.Add("localizations");
            }

            steps.Add(new PlaylistStep(
                PlaylistStepKind.Update,
                $"Update playlist metadata ({string.Join(", ", parts)})",
                "playlists.update",
                PlaylistUpdateQuota,
                YouTubeScopes.ForceSsl));
        }

        return new PlaylistUpdatePlanResult(issues, new PlaylistUpdatePlan
        {
            Current = current,
            Patch = patch,
            Payload = payload,
            Changes = changes,
            Notes = notes,
            ReadCalls = readCalls,
            Steps = steps,
        });
    }

    public static PlaylistItemsPlanResult PlanAddItems(
        PlaylistDetails current,
        PlaylistAddItemsRequest request,
        IReadOnlyDictionary<string, IReadOnlyList<ExistingPlaylistItem>>? existingByVideo,
        int itemListApiCalls)
    {
        var issues = new List<ValidationIssue>();
        var changes = new List<UpdateFieldChange>();
        var notes = new List<string>();
        var readCalls = new List<UpdateReadCall> { new("playlists.list", PlaylistListQuota, YouTubeScopes.ReadOnly) };
        for (var i = 0; i < itemListApiCalls; i++)
        {
            readCalls.Add(new UpdateReadCall("playlistItems.list", PlaylistItemListQuota, YouTubeScopes.ReadOnly));
        }

        var steps = new List<PlaylistStep>();
        var nextPosition = request.Position;
        foreach (var videoId in request.VideoIds)
        {
            var alreadyPresent = existingByVideo is not null
                && existingByVideo.TryGetValue(videoId, out var existing)
                && existing.Count > 0;
            if (!request.AllowDuplicates && alreadyPresent)
            {
                notes.Add($"Video '{videoId}' is already in this playlist; skipped (pass --allow-duplicates to add it again).");
                continue;
            }

            var targetPosition = nextPosition;
            if (nextPosition is not null)
            {
                nextPosition++;
            }

            var action = targetPosition is { } pos
                ? $"add {videoId} at position {pos.ToString(CultureInfo.InvariantCulture)}"
                : $"add {videoId}";
            var stepTitle = targetPosition is { } stepPos
                ? $"Add video {videoId} at position {stepPos.ToString(CultureInfo.InvariantCulture)}"
                : $"Add video {videoId} to the playlist";

            changes.Add(new UpdateFieldChange(
                "Playlist item",
                alreadyPresent ? "(already in playlist)" : "(not in playlist)",
                action));
            steps.Add(new PlaylistStep(
                PlaylistStepKind.AddItem,
                stepTitle,
                "playlistItems.insert",
                PlaylistItemInsertQuota,
                YouTubeScopes.ForceSsl)
            {
                VideoId = videoId,
                Position = targetPosition,
            });
        }

        if (request.Position is { } requestedPos && steps.Count > 0)
        {
            notes.Add("Custom positions only take effect when the playlist's ordering is set to Manual in YouTube Studio.");
            if (requestedPos > current.ItemCount + 1)
            {
                issues.Add(ValidationIssue.Warning(
                    "--position",
                    $"Position {requestedPos.ToString(CultureInfo.InvariantCulture)} is beyond the current playlist length ({current.ItemCount.ToString(CultureInfo.InvariantCulture)}); YouTube may append the video or reject the position."));
            }
        }

        return new PlaylistItemsPlanResult(issues, new PlaylistItemsPlan
        {
            Current = current,
            Changes = changes,
            Notes = notes,
            ReadCalls = readCalls,
            Steps = steps,
        });
    }

    public static PlaylistItemsPlanResult PlanRemoveItems(
        PlaylistDetails current,
        PlaylistRemoveItemsRequest request,
        IReadOnlyDictionary<string, IReadOnlyList<ExistingPlaylistItem>> existingByVideo,
        IReadOnlyList<PlaylistItemDetails> fetchedByItemId,
        int itemListApiCalls)
    {
        var issues = new List<ValidationIssue>();
        var changes = new List<UpdateFieldChange>();
        var notes = new List<string>();
        var readCalls = new List<UpdateReadCall> { new("playlists.list", PlaylistListQuota, YouTubeScopes.ReadOnly) };
        for (var i = 0; i < itemListApiCalls; i++)
        {
            readCalls.Add(new UpdateReadCall("playlistItems.list", PlaylistItemListQuota, YouTubeScopes.ReadOnly));
        }

        var steps = new List<PlaylistStep>();
        var scheduledItemIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var videoId in request.VideoIds)
        {
            var matches = existingByVideo.TryGetValue(videoId, out var list) ? list : [];
            if (matches.Count == 0)
            {
                notes.Add($"Video '{videoId}' isn't in this playlist; skipped.");
                continue;
            }

            foreach (var match in matches)
            {
                if (!scheduledItemIds.Add(match.Id))
                {
                    continue;
                }

                changes.Add(new UpdateFieldChange("Playlist item", $"{videoId} ({match.Id})", "(removed)"));
                steps.Add(new PlaylistStep(
                    PlaylistStepKind.RemoveItem,
                    $"Remove video {videoId} from the playlist",
                    "playlistItems.delete",
                    PlaylistItemDeleteQuota,
                    YouTubeScopes.ForceSsl)
                {
                    VideoId = videoId,
                    PlaylistItemId = match.Id,
                });
            }
        }

        var byItemId = fetchedByItemId.ToDictionary(item => item.ItemId, StringComparer.Ordinal);
        foreach (var itemId in request.ItemIds)
        {
            if (!byItemId.TryGetValue(itemId, out var item))
            {
                issues.Add(ValidationIssue.Error("--item-id", $"Playlist item '{itemId}' wasn't found."));
                continue;
            }

            if (!string.Equals(item.PlaylistId, current.PlaylistId, StringComparison.Ordinal))
            {
                issues.Add(ValidationIssue.Error("--item-id", $"Playlist item '{itemId}' belongs to playlist '{item.PlaylistId}', not '{current.PlaylistId}'."));
                continue;
            }

            if (!scheduledItemIds.Add(item.ItemId))
            {
                continue;
            }

            var label = string.IsNullOrWhiteSpace(item.Title)
                ? $"{item.VideoId} (position {item.Position.ToString(CultureInfo.InvariantCulture)})"
                : $"{item.VideoId} — {Truncate(item.Title, 40)} (position {item.Position.ToString(CultureInfo.InvariantCulture)})";
            changes.Add(new UpdateFieldChange("Playlist item", label, "(removed)"));
            steps.Add(new PlaylistStep(
                PlaylistStepKind.RemoveItem,
                $"Remove item {item.ItemId} ({item.VideoId}) from the playlist",
                "playlistItems.delete",
                PlaylistItemDeleteQuota,
                YouTubeScopes.ForceSsl)
            {
                VideoId = item.VideoId,
                PlaylistItemId = item.ItemId,
            });
        }

        if (issues.Any(issue => issue.Severity == IssueSeverity.Error))
        {
            return new PlaylistItemsPlanResult(issues, null);
        }

        return new PlaylistItemsPlanResult(issues, new PlaylistItemsPlan
        {
            Current = current,
            Changes = changes,
            Notes = notes,
            ReadCalls = readCalls,
            Steps = steps,
        });
    }

    public static PlaylistItemsPlanResult PlanMoveItem(
        PlaylistDetails current,
        PlaylistMoveItemRequest request,
        IReadOnlyList<PlaylistItemDetails> allItems,
        int itemListApiCalls)
    {
        var issues = new List<ValidationIssue>();
        var changes = new List<UpdateFieldChange>();
        var notes = new List<string>();
        var readCalls = new List<UpdateReadCall> { new("playlists.list", PlaylistListQuota, YouTubeScopes.ReadOnly) };
        for (var i = 0; i < itemListApiCalls; i++)
        {
            readCalls.Add(new UpdateReadCall("playlistItems.list", PlaylistItemListQuota, YouTubeScopes.ReadOnly));
        }

        PlaylistItemDetails? target = null;
        if (request.ItemId is not null)
        {
            target = allItems.FirstOrDefault(item => string.Equals(item.ItemId, request.ItemId, StringComparison.Ordinal));
            if (target is null)
            {
                issues.Add(ValidationIssue.Error("--item-id", $"Playlist item '{request.ItemId}' wasn't found in playlist '{current.PlaylistId}'."));
            }
        }
        else if (request.VideoId is not null)
        {
            var matches = allItems.Where(item => string.Equals(item.VideoId, request.VideoId, StringComparison.Ordinal)).ToList();
            if (matches.Count == 0)
            {
                issues.Add(ValidationIssue.Error("--video-id", $"Video '{request.VideoId}' isn't in playlist '{current.PlaylistId}'."));
            }
            else if (matches.Count > 1)
            {
                var summary = string.Join(", ", matches.Select(match => $"position {match.Position.ToString(CultureInfo.InvariantCulture)}: {match.ItemId}"));
                issues.Add(ValidationIssue.Error("--video-id",
                    $"Video '{request.VideoId}' appears {matches.Count.ToString(CultureInfo.InvariantCulture)} times in this playlist ({summary}). Pass --item-id <id> to choose which entry to move."));
            }
            else
            {
                target = matches[0];
            }
        }

        if (allItems.Count > 0 && request.Position > allItems.Count)
        {
            issues.Add(ValidationIssue.Error("--position",
                $"Position {request.Position.ToString(CultureInfo.InvariantCulture)} is out of range; this playlist has {allItems.Count.ToString(CultureInfo.InvariantCulture)} video{(allItems.Count == 1 ? string.Empty : "s")}."));
        }

        if (issues.Any(issue => issue.Severity == IssueSeverity.Error) || target is null)
        {
            return new PlaylistItemsPlanResult(issues, null);
        }

        var steps = new List<PlaylistStep>();
        if (target.Position == request.Position)
        {
            notes.Add($"Video '{target.VideoId}' is already at position {request.Position.ToString(CultureInfo.InvariantCulture)}.");
        }
        else
        {
            var fieldLabel = string.IsNullOrWhiteSpace(target.Title)
                ? $"Position ({target.VideoId})"
                : $"Position ({target.VideoId} — {Truncate(target.Title, 32)})";
            changes.Add(new UpdateFieldChange(
                fieldLabel,
                $"#{target.Position.ToString(CultureInfo.InvariantCulture)}",
                $"#{request.Position.ToString(CultureInfo.InvariantCulture)}"));
            notes.Add("Reordering only takes effect when the playlist's ordering is set to Manual in YouTube Studio.");
            steps.Add(new PlaylistStep(
                PlaylistStepKind.MoveItem,
                $"Move video {target.VideoId} from position {target.Position.ToString(CultureInfo.InvariantCulture)} to {request.Position.ToString(CultureInfo.InvariantCulture)}",
                "playlistItems.update",
                PlaylistItemUpdateQuota,
                YouTubeScopes.ForceSsl)
            {
                VideoId = target.VideoId,
                PlaylistItemId = target.ItemId,
                Position = request.Position,
            });
        }

        return new PlaylistItemsPlanResult(issues, new PlaylistItemsPlan
        {
            Current = current,
            Changes = changes,
            Notes = notes,
            ReadCalls = readCalls,
            Steps = steps,
        });
    }

    private static string FormatOptional(string? value) => string.IsNullOrWhiteSpace(value) ? "(not set)" : value;

    private static string FormatDescription(string? description)
    {
        if (string.IsNullOrEmpty(description))
        {
            return "(empty)";
        }

        var chars = description.EnumerateRunes().Count();
        var lines = description.Split('\n').Length;
        return $"{chars.ToString("N0", CultureInfo.InvariantCulture)} chars, {lines.ToString("N0", CultureInfo.InvariantCulture)} line{(lines == 1 ? string.Empty : "s")}";
    }

    private static string FormatLocalization(LocalizedMetadata entry)
    {
        if (string.IsNullOrEmpty(entry.Description))
        {
            return $"{Truncate(entry.Title, 40)} (no description)";
        }

        var descChars = entry.Description.EnumerateRunes().Count();
        return $"{Truncate(entry.Title, 40)} ({descChars.ToString("N0", CultureInfo.InvariantCulture)} desc chars)";
    }

    private static string Truncate(string value, int maxChars)
    {
        var runes = value.EnumerateRunes().ToList();
        return runes.Count <= maxChars ? value : string.Concat(runes.Take(maxChars - 1)) + "…";
    }
}
