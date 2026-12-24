using System.Globalization;
using System.Text;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Update;

namespace YouTubeUpload.Core.Playlists;

public sealed record PlaylistCreateInput
{
    public string? Title { get; init; }

    public string? Description { get; init; }

    public string? DescriptionFile { get; init; }

    public PrivacyStatus? Privacy { get; init; }

    public string? Language { get; init; }

    public IReadOnlyDictionary<string, LocalizationMetadata>? Localizations { get; init; }
}

public sealed record PlaylistCreateValidationResult(IReadOnlyList<ValidationIssue> Issues, PlaylistInsertRequest? Request)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

public sealed record PlaylistMetadataValidationResult(IReadOnlyList<ValidationIssue> Issues)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

public sealed record PlaylistUpdateInput
{
    public PlaylistMetadata? FromFile { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    public string? DescriptionFile { get; init; }

    public bool ClearDescription { get; init; }

    public PrivacyStatus? Privacy { get; init; }

    public string? Language { get; init; }

    public bool ClearLanguage { get; init; }

    public IReadOnlyDictionary<string, LocalizationMetadata>? Localizations { get; init; }

    public IReadOnlyList<string> RemoveLocalizations { get; init; } = [];
}

public sealed record PlaylistUpdatePatch
{
    public string? Title { get; init; }

    public string? Description { get; init; }

    public bool ClearDescription { get; init; }

    public PrivacyStatus? Privacy { get; init; }

    public string? Language { get; init; }

    public bool ClearLanguage { get; init; }

    public IReadOnlyList<LocalizationPatch> Localizations { get; init; } = [];

    public IReadOnlyList<string> RemoveLocalizations { get; init; } = [];

    public bool HasAnyChange =>
        Title is not null
        || Description is not null
        || ClearDescription
        || Privacy is not null
        || Language is not null
        || ClearLanguage
        || Localizations.Count > 0
        || RemoveLocalizations.Count > 0;
}

public sealed record PlaylistUpdateValidationResult(IReadOnlyList<ValidationIssue> Issues, PlaylistUpdatePatch? Patch)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

public sealed record PlaylistAddItemsInput
{
    public IReadOnlyList<string> Videos { get; init; } = [];

    public int? Position { get; init; }

    public bool AllowDuplicates { get; init; }
}

public sealed record PlaylistAddItemsRequest(IReadOnlyList<string> VideoIds, int? Position, bool AllowDuplicates);

public sealed record PlaylistAddItemsValidationResult(IReadOnlyList<ValidationIssue> Issues, PlaylistAddItemsRequest? Request)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

public sealed record PlaylistRemoveItemsInput
{
    public IReadOnlyList<string> Videos { get; init; } = [];

    public IReadOnlyList<string> ItemIds { get; init; } = [];
}

public sealed record PlaylistRemoveItemsRequest(IReadOnlyList<string> VideoIds, IReadOnlyList<string> ItemIds);

public sealed record PlaylistRemoveItemsValidationResult(IReadOnlyList<ValidationIssue> Issues, PlaylistRemoveItemsRequest? Request)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

public sealed record PlaylistMoveItemInput
{
    public string? Video { get; init; }

    public string? ItemId { get; init; }

    public int? Position { get; init; }
}

public sealed record PlaylistMoveItemRequest(string? VideoId, string? ItemId, int Position);

public sealed record PlaylistMoveItemValidationResult(IReadOnlyList<ValidationIssue> Issues, PlaylistMoveItemRequest? Request)
{
    public bool HasErrors => Issues.Any(issue => issue.Severity == IssueSeverity.Error);
}

/// <summary>Validates local inputs for <c>ytup playlist</c> mutating commands before contacting YouTube.</summary>
public sealed class PlaylistValidator(InputFileGuard guard)
{
    private const char UnicodeLineSeparator = '\u2028';

    public PlaylistCreateValidationResult ValidateCreate(PlaylistCreateInput input)
    {
        var issues = new List<ValidationIssue>();

        var title = input.Title?.Trim();
        if (string.IsNullOrEmpty(title))
        {
            issues.Add(ValidationIssue.Error("title", "No title is set."));
            title = null;
        }
        else
        {
            ValidateTitleText(title, "title", issues);
        }

        var description = ValidateDescription(
            input.Description,
            input.DescriptionFile,
            "description",
            "descriptionFile",
            issues);

        var language = input.Language?.Trim();
        if (input.Language is not null && string.IsNullOrEmpty(language))
        {
            issues.Add(ValidationIssue.Error("language", "The language code can't be empty."));
            language = null;
        }
        else if (!string.IsNullOrEmpty(language) && !MetadataValidator.IsValidLanguageCode(language))
        {
            issues.Add(ValidationIssue.Error("language", $"'{language}' isn't a language code such as ko or en-US."));
        }

        var localizations = new List<LocalizedMetadata>();
        if (input.Localizations is { Count: > 0 })
        {
            if (string.IsNullOrEmpty(language))
            {
                issues.Add(ValidationIssue.Error("language", "No language is set. YouTube requires --language (snippet.defaultLanguage) when localizations are set."));
            }

            var seenLanguages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (rawLang, entry) in input.Localizations)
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
                    if (!seenLanguages.Add(lang))
                    {
                        issues.Add(ValidationIssue.Error(field, $"There is more than one '{lang}' localization."));
                        valid = false;
                    }

                    if (!string.IsNullOrEmpty(language) && string.Equals(lang, language, StringComparison.OrdinalIgnoreCase))
                    {
                        issues.Add(ValidationIssue.Error(field, $"The localization language '{lang}' matches the default language '{language}'. Put the default language's text in --title and --description."));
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
                else if (!ValidateTitleText(locTitle, $"{field}.title", issues))
                {
                    valid = false;
                }

                var errorsBefore = issues.Count(issue => issue.Severity == IssueSeverity.Error);
                var locDescription = ValidateDescription(
                    entry.Description,
                    entry.DescriptionFile,
                    $"{field}.description",
                    $"{field}.descriptionFile",
                    issues);
                if (issues.Count(issue => issue.Severity == IssueSeverity.Error) > errorsBefore)
                {
                    valid = false;
                }

                if (valid && locTitle is not null)
                {
                    localizations.Add(new LocalizedMetadata(lang, locTitle, locDescription ?? string.Empty));
                }
            }
        }

        if (issues.Any(issue => issue.Severity == IssueSeverity.Error) || title is null)
        {
            return new PlaylistCreateValidationResult(issues, null);
        }

        var request = new PlaylistInsertRequest
        {
            Title = title,
            Description = description,
            PrivacyStatus = (input.Privacy ?? PrivacyStatus.Private).ToApiValue(),
            DefaultLanguage = string.IsNullOrEmpty(language) ? null : language,
            Localizations = localizations.Count > 0 ? localizations : null,
        };

        return new PlaylistCreateValidationResult(issues, request);
    }

    public PlaylistMetadataValidationResult ValidateMetadataFile(PlaylistMetadata metadata)
    {
        var issues = new List<ValidationIssue>();

        var title = metadata.Title?.Trim();
        if (string.IsNullOrEmpty(title))
        {
            issues.Add(ValidationIssue.Warning("title", "No title is set. Provide it with --title or at the prompt."));
        }
        else
        {
            ValidateTitleText(title, "title", issues);
        }

        ValidateDescription(metadata.Description, metadata.DescriptionFile, "description", "descriptionFile", issues);

        var language = metadata.Language?.Trim();
        if (!string.IsNullOrEmpty(language) && !MetadataValidator.IsValidLanguageCode(language))
        {
            issues.Add(ValidationIssue.Error("language", $"'{language}' isn't a language code such as ko or en-US."));
        }

        if (metadata.Localizations is { Count: > 0 })
        {
            if (string.IsNullOrEmpty(language))
            {
                issues.Add(ValidationIssue.Warning("language", "No language is set. YouTube requires language (snippet.defaultLanguage) when localizations are set. Provide it with --language."));
            }

            var seenLanguages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (rawLang, entry) in metadata.Localizations)
            {
                var lang = rawLang.Trim();
                var field = string.IsNullOrEmpty(lang) ? "localizations" : $"localizations.{lang}";

                if (!MetadataValidator.IsValidLanguageCode(lang))
                {
                    issues.Add(ValidationIssue.Error(field, $"'{lang}' isn't a language code such as ko or en-US."));
                }
                else
                {
                    if (!seenLanguages.Add(lang))
                    {
                        issues.Add(ValidationIssue.Error(field, $"There is more than one '{lang}' localization."));
                    }

                    if (!string.IsNullOrEmpty(language) && string.Equals(lang, language, StringComparison.OrdinalIgnoreCase))
                    {
                        issues.Add(ValidationIssue.Error(field, $"The localization language '{lang}' matches the default language '{language}'. Put the default language's text in the top-level title and description."));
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
                }
                else
                {
                    ValidateTitleText(locTitle, $"{field}.title", issues);
                }

                ValidateDescription(entry.Description, entry.DescriptionFile, $"{field}.description", $"{field}.descriptionFile", issues);
            }
        }

        return new PlaylistMetadataValidationResult(issues);
    }

    public PlaylistUpdateValidationResult ValidateUpdate(PlaylistUpdateInput input)
    {
        var issues = new List<ValidationIssue>();
        var file = input.FromFile ?? new PlaylistMetadata();

        var rawTitle = input.Title ?? file.Title;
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
                ValidateTitleText(title, "title", issues);
            }
        }

        string? description = null;
        var clearDescription = false;
        var optionsSetDescription = input.Description is not null || input.DescriptionFile is not null;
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
            if (input.Description is not null && input.DescriptionFile is not null)
            {
                issues.Add(ValidationIssue.Error("description", "Set either --description or --description-file, not both."));
            }
            else if (input.Description is not null && MetadataValidator.NormalizeText(input.Description).Length == 0)
            {
                issues.Add(ValidationIssue.Error("description", "The description can't be empty. Pass --clear-description to clear the existing description."));
            }
            else
            {
                description = ValidateDescription(input.Description, input.DescriptionFile, "description", "descriptionFile", issues);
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
                description = ValidateDescription(file.Description, file.DescriptionFile, "description", "descriptionFile", issues);
            }
        }

        string? language = null;
        var clearLanguage = false;
        if (input.ClearLanguage && input.Language is not null)
        {
            issues.Add(ValidationIssue.Error("language", "Don't combine --clear-language with --language."));
        }
        else if (input.ClearLanguage)
        {
            clearLanguage = true;
        }
        else if (input.Language is not null)
        {
            language = input.Language.Trim();
            if (language.Length == 0)
            {
                issues.Add(ValidationIssue.Error("language", "The language code can't be empty. Pass --clear-language to clear the default language."));
                language = null;
            }
            else if (!MetadataValidator.IsValidLanguageCode(language))
            {
                issues.Add(ValidationIssue.Error("language", $"'{language}' isn't a language code such as ko or en-US."));
            }
        }
        else if (file.Language is not null)
        {
            var fileLang = file.Language.Trim();
            if (fileLang.Length == 0)
            {
                clearLanguage = true;
            }
            else if (!MetadataValidator.IsValidLanguageCode(fileLang))
            {
                issues.Add(ValidationIssue.Error("language", $"'{fileLang}' isn't a language code such as ko or en-US."));
            }
            else
            {
                language = fileLang;
            }
        }

        var mergedLocalizations = PlaylistMetadataMerger.MergeLocalizations(input.Localizations, file.Localizations);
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
                    else if (!ValidateTitleText(locTitle, $"{field}.title", issues))
                    {
                        valid = false;
                    }
                }

                string? locDescription = null;
                if (entry.Description is not null || entry.DescriptionFile is not null)
                {
                    var errorsBefore = issues.Count(issue => issue.Severity == IssueSeverity.Error);
                    var validatedDesc = ValidateDescription(
                        entry.Description,
                        entry.DescriptionFile,
                        $"{field}.description",
                        $"{field}.descriptionFile",
                        issues);
                    if (issues.Count(issue => issue.Severity == IssueSeverity.Error) > errorsBefore)
                    {
                        valid = false;
                    }
                    else
                    {
                        locDescription = validatedDesc ?? string.Empty;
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

        if (issues.Any(issue => issue.Severity == IssueSeverity.Error))
        {
            return new PlaylistUpdateValidationResult(issues, null);
        }

        var patch = new PlaylistUpdatePatch
        {
            Title = title,
            Description = description,
            ClearDescription = clearDescription,
            Privacy = input.Privacy ?? file.Privacy,
            Language = language,
            ClearLanguage = clearLanguage,
            Localizations = localizations,
            RemoveLocalizations = removeLocalizations,
        };

        return new PlaylistUpdateValidationResult(issues, patch);
    }

    public PlaylistAddItemsValidationResult ValidateAddItems(PlaylistAddItemsInput input)
    {
        var issues = new List<ValidationIssue>();
        if (input.Videos.Count == 0)
        {
            issues.Add(ValidationIssue.Error("--video-id", "Specify at least one video with --video-id <id or URL>."));
        }

        var videoIds = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in input.Videos)
        {
            if (!VideoReference.TryParse(raw, out var videoId))
            {
                issues.Add(ValidationIssue.Error("--video-id", $"'{raw}' isn't a YouTube video ID or URL."));
                continue;
            }

            if (!input.AllowDuplicates && !seen.Add(videoId))
            {
                issues.Add(ValidationIssue.Warning("--video-id", $"Video '{videoId}' was passed more than once; keeping a single entry (pass --allow-duplicates to add duplicates)."));
                continue;
            }

            videoIds.Add(videoId);
        }

        if (input.Position is { } position && position < 1)
        {
            issues.Add(ValidationIssue.Error("--position", "Position must be 1 or greater (1 is the first video in the playlist)."));
        }

        return issues.Any(issue => issue.Severity == IssueSeverity.Error)
            ? new PlaylistAddItemsValidationResult(issues, null)
            : new PlaylistAddItemsValidationResult(issues, new PlaylistAddItemsRequest(videoIds, input.Position, input.AllowDuplicates));
    }

    public PlaylistRemoveItemsValidationResult ValidateRemoveItems(PlaylistRemoveItemsInput input)
    {
        var issues = new List<ValidationIssue>();
        if (input.Videos.Count == 0 && input.ItemIds.Count == 0)
        {
            issues.Add(ValidationIssue.Error("--video-id", "Specify at least one --video-id or --item-id to remove from the playlist."));
        }

        var videoIds = new List<string>();
        var seenVideos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in input.Videos)
        {
            if (!VideoReference.TryParse(raw, out var videoId))
            {
                issues.Add(ValidationIssue.Error("--video-id", $"'{raw}' isn't a YouTube video ID or URL."));
                continue;
            }

            if (seenVideos.Add(videoId))
            {
                videoIds.Add(videoId);
            }
        }

        var itemIds = new List<string>();
        var seenItems = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in input.ItemIds)
        {
            var trimmed = raw?.Trim() ?? string.Empty;
            if (trimmed.Length == 0)
            {
                issues.Add(ValidationIssue.Error("--item-id", "The playlist item ID can't be empty."));
                continue;
            }

            if (seenItems.Add(trimmed))
            {
                itemIds.Add(trimmed);
            }
        }

        return issues.Any(issue => issue.Severity == IssueSeverity.Error)
            ? new PlaylistRemoveItemsValidationResult(issues, null)
            : new PlaylistRemoveItemsValidationResult(issues, new PlaylistRemoveItemsRequest(videoIds, itemIds));
    }

    public PlaylistMoveItemValidationResult ValidateMoveItem(PlaylistMoveItemInput input)
    {
        var issues = new List<ValidationIssue>();
        var hasVideo = !string.IsNullOrWhiteSpace(input.Video);
        var hasItem = !string.IsNullOrWhiteSpace(input.ItemId);

        if (hasVideo && hasItem)
        {
            issues.Add(ValidationIssue.Error("--video-id", "Specify either --video-id or --item-id, not both."));
        }
        else if (!hasVideo && !hasItem)
        {
            issues.Add(ValidationIssue.Error("--video-id", "Specify the video to move with --video-id <id or URL> or --item-id <id>."));
        }

        string? videoId = null;
        if (hasVideo && !VideoReference.TryParse(input.Video!, out videoId))
        {
            issues.Add(ValidationIssue.Error("--video-id", $"'{input.Video}' isn't a YouTube video ID or URL."));
        }

        string? itemId = hasItem ? input.ItemId!.Trim() : null;

        if (input.Position is null)
        {
            issues.Add(ValidationIssue.Error("--position", "Specify the target 1-based position with --position <number>."));
        }
        else if (input.Position < 1)
        {
            issues.Add(ValidationIssue.Error("--position", "Position must be 1 or greater (1 is the first video in the playlist)."));
        }

        return issues.Any(issue => issue.Severity == IssueSeverity.Error)
            ? new PlaylistMoveItemValidationResult(issues, null)
            : new PlaylistMoveItemValidationResult(issues, new PlaylistMoveItemRequest(videoId, itemId, input.Position!.Value));
    }

    public static bool IsValidTitle(string title, out string? error)
    {
        var trimmed = title.Trim();
        if (trimmed.Length == 0)
        {
            error = "The title can't be empty.";
            return false;
        }

        var length = trimmed.EnumerateRunes().Count();
        if (length > MetadataLimits.PlaylistTitleMaxCharacters)
        {
            error = $"The title is {length} characters; the limit is {MetadataLimits.PlaylistTitleMaxCharacters}.";
            return false;
        }

        if (ContainsAngleBrackets(trimmed))
        {
            error = "The title can't contain < or >.";
            return false;
        }

        if (trimmed.Contains(UnicodeLineSeparator, StringComparison.Ordinal))
        {
            error = "The title can't contain the Unicode line separator (U+2028).";
            return false;
        }

        error = null;
        return true;
    }

    private static bool ValidateTitleText(string title, string field, List<ValidationIssue> issues)
    {
        var valid = true;
        var length = title.EnumerateRunes().Count();
        if (length > MetadataLimits.PlaylistTitleMaxCharacters)
        {
            issues.Add(ValidationIssue.Error(field, $"The title is {length} characters; the limit is {MetadataLimits.PlaylistTitleMaxCharacters}."));
            valid = false;
        }

        if (ContainsAngleBrackets(title))
        {
            issues.Add(ValidationIssue.Error(field, "The title can't contain < or >."));
            valid = false;
        }

        if (title.Contains(UnicodeLineSeparator, StringComparison.Ordinal))
        {
            issues.Add(ValidationIssue.Error(field, "The title can't contain the Unicode line separator (U+2028)."));
            valid = false;
        }

        return valid;
    }

    private string? ValidateDescription(
        string? inlineDescription,
        string? descriptionFile,
        string descriptionField,
        string descriptionFileField,
        List<ValidationIssue> issues)
    {
        var description = inlineDescription;
        if (inlineDescription is not null && descriptionFile is not null)
        {
            issues.Add(ValidationIssue.Error(descriptionField, "Set either description or descriptionFile, not both."));
            return null;
        }

        if (descriptionFile is not null)
        {
            description = ReadDescriptionFile(descriptionFile, descriptionFileField, issues);
        }

        if (description is null)
        {
            return null;
        }

        description = MetadataValidator.NormalizeText(description);
        var characters = description.EnumerateRunes().Count();
        var bytes = Encoding.UTF8.GetByteCount(description);
        if (characters > MetadataLimits.DescriptionMaxCharacters)
        {
            issues.Add(ValidationIssue.Error(descriptionField, string.Create(CultureInfo.InvariantCulture,
                $"The description is {characters:N0} characters; the limit is {MetadataLimits.DescriptionMaxCharacters:N0}.")));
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

        return description.Length == 0 ? null : description;
    }

    private string? ReadDescriptionFile(string path, string field, List<ValidationIssue> issues)
    {
        try
        {
            using var file = guard.Open(path, InputFileKind.DescriptionText);
            using var reader = new StreamReader(file.Stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true), detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (InputFileRejectedException ex)
        {
            issues.Add(ValidationIssue.Error(field, ex.Message));
        }
        catch (DecoderFallbackException)
        {
            issues.Add(ValidationIssue.Error(field, $"The description file '{path}' isn't valid UTF-8 text."));
        }

        return null;
    }

    private static bool ContainsAngleBrackets(string value) => value.AsSpan().IndexOfAny('<', '>') >= 0;
}
