using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Metadata;

public enum ValidationMode
{
    /// <summary>Validating an upload: missing required values are errors.</summary>
    Upload,

    /// <summary>Validating a metadata file on its own: missing required values are warnings, because options or prompts can supply them.</summary>
    MetadataFile,
}

public sealed record ValidationResult(IReadOnlyList<ValidationIssue> Issues, UploadRequest? Request)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

/// <summary>Checks metadata against YouTube's limits and the input file guard before anything is uploaded.</summary>
public sealed partial class MetadataValidator(InputFileGuard guard, TimeProvider timeProvider)
{
    public ValidationResult Validate(VideoMetadata metadata, ValidationMode mode)
    {
        var issues = new List<ValidationIssue>();

        void Missing(string field, string message) =>
            issues.Add(mode == ValidationMode.Upload ? ValidationIssue.Error(field, message) : ValidationIssue.Warning(field, message + " Provide it with an option or at the prompt."));

        // Video
        InputFileSnapshot? video = null;
        if (string.IsNullOrWhiteSpace(metadata.Video))
        {
            Missing("video", "No video file is set.");
        }
        else
        {
            video = InspectFile(metadata.Video, InputFileKind.Video, "video", issues);
        }

        // Title
        var title = metadata.Title?.Trim();
        if (string.IsNullOrEmpty(title))
        {
            Missing("title", "No title is set.");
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

        // Description
        var description = ValidateDescription(metadata.Description, metadata.DescriptionFile, "description", "descriptionFile", required: false, issues);

        // Tags
        var tags = new List<string>();
        if (metadata.Tags is not null)
        {
            for (var i = 0; i < metadata.Tags.Count; i++)
            {
                var tag = metadata.Tags[i]?.Trim() ?? string.Empty;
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

            // YouTube checks the combined length before it drops any tags.
            var combined = CombinedTagLength(tags);
            if (combined > MetadataLimits.TagsMaxCombinedCharacters)
            {
                issues.Add(ValidationIssue.Error("tags", $"The tags add up to {combined} characters as YouTube counts them; the limit is {MetadataLimits.TagsMaxCombinedCharacters}."));
            }
        }

        // Category
        string? categoryId = null;
        if (!string.IsNullOrWhiteSpace(metadata.Category) && !VideoCategories.TryResolve(metadata.Category, out categoryId))
        {
            issues.Add(ValidationIssue.Error("category", $"'{metadata.Category}' isn't a category ID or a known category name ({string.Join(", ", VideoCategories.Names.Values)})."));
        }

        // Language
        var language = metadata.Language?.Trim();
        if (!string.IsNullOrEmpty(language) && !LanguagePattern().IsMatch(language))
        {
            issues.Add(ValidationIssue.Error("language", $"'{language}' isn't a language code such as ko or en-US."));
        }

        // Localizations
        var localizations = new List<LocalizedMetadata>();
        if (metadata.Localizations is { Count: > 0 })
        {
            if (string.IsNullOrEmpty(language))
            {
                issues.Add(mode == ValidationMode.Upload
                    ? ValidationIssue.Error("language", "No language is set. YouTube requires language (snippet.defaultLanguage) when localizations are set.")
                    : ValidationIssue.Warning("language", $"No language is set. YouTube requires language when localizations are set. Provide it with --language or '{AppInfo.Name} defaults set --language'."));
            }

            var seenLanguages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (rawLang, entry) in metadata.Localizations)
            {
                var lang = rawLang.Trim();
                var field = string.IsNullOrEmpty(lang) ? "localizations" : $"localizations.{lang}";
                var valid = true;

                if (!LanguagePattern().IsMatch(lang))
                {
                    issues.Add(ValidationIssue.Error(field, $"'{lang}' isn't a language code such as ko or en-US."));
                    valid = false;
                }
                else
                {
                    if (!seenLanguages.Add(lang))
                    {
                        issues.Add(ValidationIssue.Error(field, $"There is more than one '{lang}' localization."));
                        valid = false;
                    }

                    if (!string.IsNullOrEmpty(language) && string.Equals(lang, language, StringComparison.OrdinalIgnoreCase))
                    {
                        issues.Add(ValidationIssue.Error(field, $"The localization language '{lang}' matches the default language '{language}'. Put the default language's text in the top-level title and description."));
                        valid = false;
                    }
                }

                if (entry is null)
                {
                    issues.Add(ValidationIssue.Error(field, "The localization entry can't be null."));
                    continue;
                }

                var locTitle = entry.Title?.Trim();
                if (string.IsNullOrEmpty(locTitle))
                {
                    issues.Add(ValidationIssue.Error($"{field}.title", "No title is set."));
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

                var errorCountBefore = issues.Count(issue => issue.Severity == IssueSeverity.Error);
                var locDescription = ValidateDescription(
                    entry.Description,
                    entry.DescriptionFile,
                    $"{field}.description",
                    $"{field}.descriptionFile",
                    required: true,
                    issues);
                if (issues.Count(issue => issue.Severity == IssueSeverity.Error) > errorCountBefore)
                {
                    valid = false;
                }

                if (valid && locTitle is not null && locDescription is not null)
                {
                    localizations.Add(new LocalizedMetadata(lang, locTitle, locDescription));
                }
            }
        }

        // Thumbnail
        InputFileSnapshot? thumbnail = null;
        if (!string.IsNullOrWhiteSpace(metadata.Thumbnail))
        {
            thumbnail = InspectFile(metadata.Thumbnail, InputFileKind.Thumbnail, "thumbnail", issues);
            if (thumbnail is not null && categoryId == VideoCategories.MoviesId && thumbnail.Length > MetadataLimits.MoviesThumbnailMaxBytes)
            {
                issues.Add(ValidationIssue.Error("thumbnail",
                    $"The thumbnail is larger than {InputFileGuard.FormatBytes(MetadataLimits.MoviesThumbnailMaxBytes)}, the limit for videos in the Movies category."));
            }
        }

        // Captions
        var captions = new List<CaptionTrack>();
        if (metadata.Captions is not null)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < metadata.Captions.Count; i++)
            {
                var caption = metadata.Captions[i];
                var field = $"captions[{i}]";
                var lang = caption.Lang?.Trim() ?? string.Empty;
                var name = string.IsNullOrWhiteSpace(caption.Name) ? null : caption.Name.Trim();
                var valid = true;

                if (!LanguagePattern().IsMatch(lang))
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
                    captions.Add(new CaptionTrack(lang, name, file));
                }
            }
        }

        // Playlist
        string? playlistId = null;
        if (!string.IsNullOrWhiteSpace(metadata.Playlist) && !PlaylistReference.TryParse(metadata.Playlist, out playlistId))
        {
            issues.Add(ValidationIssue.Error("playlist", $"'{metadata.Playlist}' isn't a playlist ID or a playlist URL with a list= parameter."));
        }

        // Publish
        var privacy = metadata.Publish?.Privacy ?? PrivacyStatus.Private;
        var publishAt = metadata.Publish?.At;
        if (publishAt is { } at)
        {
            var now = timeProvider.GetUtcNow();
            if (at <= now)
            {
                issues.Add(ValidationIssue.Error("publish.at", $"The scheduled time {at.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture)} isn't in the future."));
            }

            if (metadata.Publish?.Privacy is PrivacyStatus.Private or PrivacyStatus.Unlisted)
            {
                issues.Add(ValidationIssue.Error("publish.privacy", "A scheduled video always becomes public, so publish.privacy must be public or unset when publish.at is set."));
            }

            privacy = PrivacyStatus.Public;
        }

        if (mode != ValidationMode.Upload || issues.Any(issue => issue.Severity == IssueSeverity.Error) || video is null || title is null)
        {
            return new ValidationResult(issues, null);
        }

        var request = new UploadRequest
        {
            Video = video,
            Title = title,
            Description = description,
            Tags = tags,
            CategoryId = categoryId,
            Language = string.IsNullOrEmpty(language) ? null : language,
            Localizations = localizations,
            Thumbnail = thumbnail,
            Captions = captions,
            PlaylistId = playlistId,
            SelfDeclaredMadeForKids = metadata.SelfDeclaredMadeForKids,
            ContainsSyntheticMedia = metadata.ContainsSyntheticMedia,
            Embeddable = metadata.Embeddable,
            PublicStatsViewable = metadata.PublicStatsViewable,
            License = metadata.License,
            Privacy = privacy,
            PublishAt = publishAt,
        };

        return new ValidationResult(issues, request);
    }

    /// <summary>
    /// YouTube counts the commas between tags, and a tag containing a space as if it were wrapped in quotes.
    /// </summary>
    public static int CombinedTagLength(IEnumerable<string> tags)
    {
        var count = 0;
        var total = 0;
        foreach (var tag in tags)
        {
            total += tag.EnumerateRunes().Count() + (tag.Contains(' ') ? 2 : 0);
            count++;
        }

        return total + Math.Max(0, count - 1);
    }

    /// <summary>Normalizes line endings to LF and trims trailing line breaks.</summary>
    public static string NormalizeText(string text) => text.ReplaceLineEndings("\n").TrimEnd('\n');

    public static bool IsValidLanguageCode(string value) => LanguagePattern().IsMatch(value);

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

        description = NormalizeText(description);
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

    /// <summary>
    /// Warns about a tag YouTube accepts but silently drops: longer than 100 characters, a single ASCII or Latin-1 character,
    /// or a duplicate. YouTube doesn't document whether duplicates are case-sensitive, so a tag that differs only in case gets a softer warning.
    /// </summary>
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

    [GeneratedRegex(MetadataLimits.LanguagePattern)]
    private static partial Regex LanguagePattern();
}
