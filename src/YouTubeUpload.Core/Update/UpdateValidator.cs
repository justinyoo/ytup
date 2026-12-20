using System.Globalization;
using System.Text;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Update;

public sealed record UpdateValidationResult(IReadOnlyList<ValidationIssue> Issues, UpdatePatch? Patch)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

/// <summary>Validates local update inputs (CLI options + optional <c>--meta</c> file) before signing in or calling YouTube.</summary>
public sealed class UpdateValidator(InputFileGuard guard, TimeProvider timeProvider)
{
    public UpdateValidationResult Validate(UpdateInput input)
    {
        var issues = new List<ValidationIssue>();
        var options = input.FromOptions;
        var file = input.FromFile;

        // Title
        var rawTitle = options.Title ?? file.Title;
        string? title = null;
        if (rawTitle is not null)
        {
            title = rawTitle.Trim();
            if (title.Length == 0)
            {
                issues.Add(ValidationIssue.Error("title", "The title can't be empty."));
                title = null;
            }
            else
            {
                var length = title.EnumerateRunes().Count();
                if (length > MetadataLimits.TitleMaxCharacters)
                {
                    issues.Add(ValidationIssue.Error("title", $"The title is {length} characters; the limit is {MetadataLimits.TitleMaxCharacters}."));
                }

                if (ContainsAngleBrackets(title))
                {
                    issues.Add(ValidationIssue.Error("title", "The title can't contain < or >."));
                }
            }
        }

        // Description (supports --clear-description and JSON "description": "")
        string? description = null;
        var clearDescription = false;
        var optionsSetDescription = options.Description is not null || options.DescriptionFile is not null;
        if (input.ClearDescription && optionsSetDescription)
        {
            issues.Add(ValidationIssue.Error("description", "Don't combine --clear-description with --description or --description-file."));
        }
        else if (input.ClearDescription)
        {
            clearDescription = true;
        }
        else if (optionsSetDescription)
        {
            if (options.Description is not null && options.DescriptionFile is not null)
            {
                issues.Add(ValidationIssue.Error("description", "Set either --description or --description-file, not both."));
            }
            else if (options.Description is not null && MetadataValidator.NormalizeText(options.Description).Length == 0)
            {
                issues.Add(ValidationIssue.Error("description", "The description can't be empty. Pass --clear-description to clear the existing description."));
            }
            else
            {
                description = ValidateDescription(options.Description, options.DescriptionFile, "description", "descriptionFile", required: false, issues);
            }
        }
        else if (file.Description is not null || file.DescriptionFile is not null)
        {
            if (file.Description is not null && file.DescriptionFile is not null)
            {
                issues.Add(ValidationIssue.Error("description", "Set either description or descriptionFile, not both."));
            }
            else if (file.Description is not null && MetadataValidator.NormalizeText(file.Description).Length == 0)
            {
                clearDescription = true;
            }
            else
            {
                description = ValidateDescription(file.Description, file.DescriptionFile, "description", "descriptionFile", required: false, issues);
            }
        }

        // Tags (supports --clear-tags and JSON "tags": [])
        IReadOnlyList<string>? tags = null;
        var clearTags = false;
        if (input.ClearTags && options.Tags is not null)
        {
            issues.Add(ValidationIssue.Error("tags", "Don't combine --clear-tags with --tags."));
        }
        else if (input.ClearTags)
        {
            clearTags = true;
        }
        else if (options.Tags is not null)
        {
            if (options.Tags.Count == 0)
            {
                issues.Add(ValidationIssue.Error("tags", "Pass at least one tag, or use --clear-tags to clear the existing tags."));
            }
            else
            {
                tags = ValidateTags(options.Tags, issues);
            }
        }
        else if (file.Tags is not null)
        {
            if (file.Tags.Count == 0)
            {
                clearTags = true;
            }
            else
            {
                tags = ValidateTags(file.Tags, issues);
            }
        }

        // Category
        var rawCategory = options.Category ?? file.Category;
        string? categoryId = null;
        if (!string.IsNullOrWhiteSpace(rawCategory) && !VideoCategories.TryResolve(rawCategory, out categoryId))
        {
            issues.Add(ValidationIssue.Error("category", $"'{rawCategory}' isn't a category ID or a known category name ({string.Join(", ", VideoCategories.Names.Values)})."));
        }

        // Language
        var rawLanguage = options.Language ?? file.Language;
        var language = rawLanguage?.Trim();
        if (rawLanguage is not null && string.IsNullOrEmpty(language))
        {
            issues.Add(ValidationIssue.Error("language", "The language code can't be empty."));
            language = null;
        }
        else if (!string.IsNullOrEmpty(language) && !MetadataValidator.IsValidLanguageCode(language))
        {
            issues.Add(ValidationIssue.Error("language", $"'{language}' isn't a language code such as ko or en-US."));
        }

        // Localizations (merged CLI over JSON; partial title-only or description-only allowed here and verified post-read)
        var mergedLocalizations = MetadataMerger.Merge(
            new VideoMetadata { Localizations = options.Localizations },
            new VideoMetadata { Localizations = file.Localizations }).Localizations;

        var localizations = new List<LocalizationPatch>();
        var localizationLanguages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (mergedLocalizations is { Count: > 0 })
        {
            foreach (var (rawLang, entry) in mergedLocalizations)
            {
                var lang = rawLang.Trim();
                var field = string.IsNullOrEmpty(lang) ? "localizations" : $"localizations.{lang}";
                var valid = true;

                if (!MetadataValidator.IsValidLanguageCode(lang))
                {
                    issues.Add(ValidationIssue.Error(field, $"'{lang}' isn't a language code such as ko or en-US."));
                    valid = false;
                }
                else
                {
                    if (!localizationLanguages.Add(lang))
                    {
                        issues.Add(ValidationIssue.Error(field, $"There is more than one '{lang}' localization."));
                        valid = false;
                    }

                    if (!string.IsNullOrEmpty(language) && string.Equals(lang, language, StringComparison.OrdinalIgnoreCase))
                    {
                        issues.Add(ValidationIssue.Error(field, $"The localization language '{lang}' matches the default language '{language}'. Update the top-level title and description instead."));
                        valid = false;
                    }
                }

                if (entry is null)
                {
                    issues.Add(ValidationIssue.Error(field, "The localization entry can't be null."));
                    continue;
                }

                string? locTitle = null;
                if (entry.Title is not null)
                {
                    locTitle = entry.Title.Trim();
                    if (locTitle.Length == 0)
                    {
                        issues.Add(ValidationIssue.Error($"{field}.title", "The title can't be empty."));
                        valid = false;
                    }
                    else
                    {
                        var length = locTitle.EnumerateRunes().Count();
                        if (length > MetadataLimits.TitleMaxCharacters)
                        {
                            issues.Add(ValidationIssue.Error($"{field}.title", $"The title is {length} characters; the limit is {MetadataLimits.TitleMaxCharacters}."));
                            valid = false;
                        }

                        if (ContainsAngleBrackets(locTitle))
                        {
                            issues.Add(ValidationIssue.Error($"{field}.title", "The title can't contain < or >."));
                            valid = false;
                        }
                    }
                }

                string? locDescription = null;
                if (entry.Description is not null || entry.DescriptionFile is not null)
                {
                    var errorsBefore = issues.Count(issue => issue.Severity == IssueSeverity.Error);
                    locDescription = ValidateDescription(
                        entry.Description,
                        entry.DescriptionFile,
                        $"{field}.description",
                        $"{field}.descriptionFile",
                        required: true,
                        issues);
                    if (issues.Count(issue => issue.Severity == IssueSeverity.Error) > errorsBefore)
                    {
                        valid = false;
                    }
                }

                if (locTitle is null && locDescription is null && valid)
                {
                    issues.Add(ValidationIssue.Error(field, "Specify a title, a description, or both for this localization."));
                    valid = false;
                }

                if (valid)
                {
                    localizations.Add(new LocalizationPatch(lang, locTitle, locDescription));
                }
            }
        }

        // Remove localizations
        var removeLocalizations = new List<string>();
        var removedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLang in input.RemoveLocalizations)
        {
            var lang = rawLang.Trim();
            if (!MetadataValidator.IsValidLanguageCode(lang))
            {
                issues.Add(ValidationIssue.Error("--remove-localization", $"'{lang}' isn't a language code such as ko or en-US."));
                continue;
            }

            if (localizationLanguages.Contains(lang))
            {
                issues.Add(ValidationIssue.Error("--remove-localization", $"'{lang}' is set in both --remove-localization and localizations. Either update it or remove it."));
                continue;
            }

            if (removedSet.Add(lang))
            {
                removeLocalizations.Add(lang);
            }
        }

        // Thumbnail
        var thumbnailFromCli = !string.IsNullOrWhiteSpace(options.Thumbnail);
        var rawThumbnail = thumbnailFromCli ? options.Thumbnail : file.Thumbnail;
        InputFileSnapshot? thumbnail = null;
        if (!string.IsNullOrWhiteSpace(rawThumbnail))
        {
            thumbnail = InspectFile(rawThumbnail, InputFileKind.Thumbnail, "thumbnail", issues);
            if (thumbnail is not null && categoryId == VideoCategories.MoviesId && thumbnail.Length > MetadataLimits.MoviesThumbnailMaxBytes)
            {
                issues.Add(ValidationIssue.Error("thumbnail",
                    $"The thumbnail is larger than {InputFileGuard.FormatBytes(MetadataLimits.MoviesThumbnailMaxBytes)}, the limit for videos in the Movies category."));
            }
        }

        // Captions (CLI tracks replace JSON tracks with the same language; keep source provenance per track)
        var captions = ValidateCaptions(options.Captions, file.Captions, issues);

        // Playlists (CLI --playlist overrides JSON playlist; --remove-playlist removes)
        var rawAddPlaylists = input.AddPlaylistsFromOptions.Count > 0
            ? input.AddPlaylistsFromOptions
            : string.IsNullOrWhiteSpace(file.Playlist) ? [] : [file.Playlist];

        var addPlaylists = new List<string>();
        var addPlaylistSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in rawAddPlaylists)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            if (!PlaylistReference.TryParse(raw, out var playlistId))
            {
                issues.Add(ValidationIssue.Error("playlist", $"'{raw}' isn't a playlist ID or a playlist URL with a list= parameter."));
                continue;
            }

            if (addPlaylistSet.Add(playlistId))
            {
                addPlaylists.Add(playlistId);
            }
        }

        var removePlaylists = new List<string>();
        var removePlaylistSet = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in input.RemovePlaylists)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            if (!PlaylistReference.TryParse(raw, out var playlistId))
            {
                issues.Add(ValidationIssue.Error("--remove-playlist", $"'{raw}' isn't a playlist ID or a playlist URL with a list= parameter."));
                continue;
            }

            if (addPlaylistSet.Contains(playlistId))
            {
                issues.Add(ValidationIssue.Error("--remove-playlist", $"Playlist '{playlistId}' is set in both --playlist and --remove-playlist."));
                continue;
            }

            if (removePlaylistSet.Add(playlistId))
            {
                removePlaylists.Add(playlistId);
            }
        }

        // Publish (taken as a whole from CLI over JSON)
        var rawPublish = HasPublishValue(options.Publish) ? options.Publish : HasPublishValue(file.Publish) ? file.Publish : null;
        PublishPatch? publish = null;
        if (rawPublish is not null)
        {
            var privacy = rawPublish.Privacy ?? PrivacyStatus.Private;
            var publishAt = rawPublish.At;
            if (publishAt is { } at)
            {
                var now = timeProvider.GetUtcNow();
                if (at <= now)
                {
                    issues.Add(ValidationIssue.Error("publish.at", $"The scheduled time {at.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture)} isn't in the future."));
                }

                if (rawPublish.Privacy is PrivacyStatus.Private or PrivacyStatus.Unlisted)
                {
                    issues.Add(ValidationIssue.Error("publish.privacy", "A scheduled video always becomes public, so publish.privacy must be public or unset when publish.at is set."));
                }

                privacy = PrivacyStatus.Public;
            }

            publish = new PublishPatch(privacy, publishAt);
        }

        if (issues.Any(issue => issue.Severity == IssueSeverity.Error))
        {
            return new UpdateValidationResult(issues, null);
        }

        var patch = new UpdatePatch
        {
            Title = title,
            Description = description,
            ClearDescription = clearDescription,
            Tags = tags,
            ClearTags = clearTags,
            CategoryId = categoryId,
            Language = string.IsNullOrEmpty(language) ? null : language,
            Localizations = localizations,
            RemoveLocalizations = removeLocalizations,
            Thumbnail = thumbnail,
            ThumbnailFromCli = thumbnailFromCli,
            ForceThumbnail = input.ForceThumbnail,
            Captions = captions,
            AddPlaylists = addPlaylists,
            RemovePlaylists = removePlaylists,
            SelfDeclaredMadeForKids = options.SelfDeclaredMadeForKids ?? file.SelfDeclaredMadeForKids,
            ContainsSyntheticMedia = options.ContainsSyntheticMedia ?? file.ContainsSyntheticMedia,
            Embeddable = options.Embeddable ?? file.Embeddable,
            PublicStatsViewable = options.PublicStatsViewable ?? file.PublicStatsViewable,
            License = options.License ?? file.License,
            Publish = publish,
        };

        return new UpdateValidationResult(issues, patch);
    }

    private static bool HasPublishValue(PublishMetadata? publish) => publish is { Privacy: not null } or { At: not null };

    private List<CaptionPatch> ValidateCaptions(
        IReadOnlyList<CaptionMetadata>? fromOptions,
        IReadOnlyList<CaptionMetadata>? fromFile,
        List<ValidationIssue> issues)
    {
        var combined = new List<(CaptionMetadata Meta, bool FromCli)>();
        var overriddenLanguages = (fromOptions ?? [])
            .Select(caption => caption.Lang?.Trim() ?? string.Empty)
            .Where(lang => lang.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (fromFile is not null)
        {
            foreach (var caption in fromFile)
            {
                if (!overriddenLanguages.Contains(caption.Lang?.Trim() ?? string.Empty))
                {
                    combined.Add((caption, false));
                }
            }
        }

        if (fromOptions is not null)
        {
            foreach (var caption in fromOptions)
            {
                combined.Add((caption, true));
            }
        }

        var result = new List<CaptionPatch>();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < combined.Count; i++)
        {
            var (caption, fromCli) = combined[i];
            var field = $"captions[{i}]";
            var lang = caption.Lang?.Trim() ?? string.Empty;
            var name = string.IsNullOrWhiteSpace(caption.Name) ? null : caption.Name.Trim();
            var valid = true;

            if (!MetadataValidator.IsValidLanguageCode(lang))
            {
                issues.Add(ValidationIssue.Error($"{field}.lang", $"'{lang}' isn't a language code such as ko or en-US."));
                valid = false;
            }

            if (name is not null && name.EnumerateRunes().Count() > MetadataLimits.CaptionNameMaxCharacters)
            {
                issues.Add(ValidationIssue.Error($"{field}.name", $"The caption name can't exceed {MetadataLimits.CaptionNameMaxCharacters} characters."));
                valid = false;
            }

            if (!keys.Add($"{lang.ToLowerInvariant()}|{name}"))
            {
                issues.Add(ValidationIssue.Error(field, $"There is more than one '{lang}' caption track{(name is null ? string.Empty : $" named '{name}'")}."));
                valid = false;
            }

            if (string.IsNullOrWhiteSpace(caption.File))
            {
                issues.Add(ValidationIssue.Error($"{field}.file", "No caption file is set."));
                continue;
            }

            var file = InspectFile(caption.File, InputFileKind.Caption, $"{field}.file", issues);
            if (valid && file is not null)
            {
                result.Add(new CaptionPatch(new CaptionTrack(lang, name, file), fromCli));
            }
        }

        return result;
    }

    private static IReadOnlyList<string> ValidateTags(IReadOnlyList<string> rawTags, List<ValidationIssue> issues)
    {
        var tags = new List<string>();
        for (var i = 0; i < rawTags.Count; i++)
        {
            var tag = rawTags[i]?.Trim() ?? string.Empty;
            if (tag.Length == 0)
            {
                issues.Add(ValidationIssue.Error($"tags[{i}]", "Tags can't be empty."));
            }
            else if (ContainsAngleBrackets(tag) || tag.Contains(','))
            {
                issues.Add(ValidationIssue.Error($"tags[{i}]", $"The tag '{tag}' can't contain <, >, or commas."));
            }
            else
            {
                WarnIfSilentlyDropped(tag, $"tags[{i}]", tags, issues);
                tags.Add(tag);
            }
        }

        var combined = MetadataValidator.CombinedTagLength(tags);
        if (combined > MetadataLimits.TagsMaxCombinedCharacters)
        {
            issues.Add(ValidationIssue.Error("tags", $"The tags add up to {combined} characters as YouTube counts them; the limit is {MetadataLimits.TagsMaxCombinedCharacters}."));
        }

        return tags;
    }

    private string? ValidateDescription(
        string? inlineDescription,
        string? descriptionFile,
        string descriptionField,
        string descriptionFileField,
        bool required,
        List<ValidationIssue> issues)
    {
        var description = inlineDescription;
        var readFailed = false;
        if (inlineDescription is not null && descriptionFile is not null)
        {
            issues.Add(ValidationIssue.Error(descriptionField, "Set either description or descriptionFile, not both."));
            return null;
        }

        if (descriptionFile is not null)
        {
            description = ReadDescriptionFile(descriptionFile, descriptionFileField, issues, out readFailed);
        }

        if (description is null)
        {
            if (required && !readFailed)
            {
                issues.Add(ValidationIssue.Error(descriptionField, "No description is set. Set either description or descriptionFile."));
            }

            return null;
        }

        description = MetadataValidator.NormalizeText(description);
        var characters = description.EnumerateRunes().Count();
        var bytes = Encoding.UTF8.GetByteCount(description);
        if (characters > MetadataLimits.DescriptionMaxCharacters)
        {
            issues.Add(ValidationIssue.Error(descriptionField, string.Create(CultureInfo.InvariantCulture, $"The description is {characters:N0} characters; the limit is {MetadataLimits.DescriptionMaxCharacters:N0}.")));
        }
        else if (bytes > MetadataLimits.DescriptionMaxUtf8Bytes)
        {
            issues.Add(ValidationIssue.Warning(descriptionField, string.Create(CultureInfo.InvariantCulture,
                $"The description is {bytes:N0} bytes in UTF-8. YouTube documents a limit of {MetadataLimits.DescriptionMaxCharacters:N0} characters, " +
                $"but its older API documentation said {MetadataLimits.DescriptionMaxUtf8Bytes:N0} bytes; if YouTube rejects the description, " +
                $"shorten it to {MetadataLimits.DescriptionMaxUtf8Bytes:N0} bytes (most Korean, Chinese, and Japanese characters take 3).")));
        }

        if (ContainsAngleBrackets(description))
        {
            issues.Add(ValidationIssue.Error(descriptionField, "The description can't contain < or >."));
        }

        if (required && string.IsNullOrWhiteSpace(description))
        {
            issues.Add(ValidationIssue.Error(descriptionField, "The description can't be empty."));
            return null;
        }

        return description.Length == 0 ? null : description;
    }

    private static void WarnIfSilentlyDropped(string tag, string field, IReadOnlyList<string> earlierTags, List<ValidationIssue> issues)
    {
        var length = tag.EnumerateRunes().Count();
        if (length > MetadataLimits.TagMaxCharacters)
        {
            issues.Add(ValidationIssue.Warning(field, $"The tag '{tag}' is {length} characters; YouTube silently drops tags longer than {MetadataLimits.TagMaxCharacters}."));
        }
        else if (length == 1 && tag.EnumerateRunes().First().Value <= 0xFF)
        {
            issues.Add(ValidationIssue.Warning(field, $"The tag '{tag}' is a single ASCII or Latin-1 character; YouTube silently drops such tags."));
        }

        if (earlierTags.Contains(tag, StringComparer.Ordinal))
        {
            issues.Add(ValidationIssue.Warning(field, $"The tag '{tag}' is a duplicate; YouTube silently drops duplicate tags."));
        }
        else if (earlierTags.FirstOrDefault(existing => string.Equals(existing, tag, StringComparison.OrdinalIgnoreCase)) is { } similar)
        {
            issues.Add(ValidationIssue.Warning(field, $"The tag '{tag}' differs from '{similar}' only in case; YouTube may drop it as a duplicate."));
        }
    }

    private static bool ContainsAngleBrackets(string value) => value.AsSpan().IndexOfAny('<', '>') >= 0;

    private InputFileSnapshot? InspectFile(string path, InputFileKind kind, string field, List<ValidationIssue> issues)
    {
        try
        {
            return guard.Inspect(path, kind);
        }
        catch (InputFileRejectedException ex)
        {
            issues.Add(ValidationIssue.Error(field, ex.Message));
            return null;
        }
    }

    private string? ReadDescriptionFile(string path, string field, List<ValidationIssue> issues, out bool failed)
    {
        failed = false;
        try
        {
            using var file = guard.Open(path, InputFileKind.DescriptionText);
            using var reader = new StreamReader(file.Stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true), detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (InputFileRejectedException ex)
        {
            issues.Add(ValidationIssue.Error(field, ex.Message));
            failed = true;
        }
        catch (DecoderFallbackException)
        {
            issues.Add(ValidationIssue.Error(field, $"The description file '{path}' isn't valid UTF-8 text."));
            failed = true;
        }

        return null;
    }
}
