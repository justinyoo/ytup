using System.Globalization;
using System.Text;
using Spectre.Console;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using ValidationResult = Spectre.Console.ValidationResult;

namespace YouTubeUpload.Cli.Interactive;

/// <summary>
/// Asks for metadata that no option or metadata file supplied. In guided mode (no metadata given at all) it walks through every
/// field; otherwise it asks only for the required video file and title. Every prompt stops when the cancellation token fires.
/// </summary>
internal sealed class MetadataPrompter(CliEnvironment environment)
{
    private const string PrivateChoice = "Private: keep it private";
    private const string UnlistedChoice = "Unlisted: publish now, only people with the link can watch";
    private const string PublicChoice = "Public: publish now";
    private const string ScheduledChoice = "Public at a scheduled time";
    private const string LocalizedDescriptionEditorChoice = "Write in editor";
    private const string LocalizedDescriptionFileChoice = "Use a .txt or .md file";
    private const string LocalizedDescriptionCancelChoice = "Cancel this language";

    private IAnsiConsole Console => environment.Console;

    /// <returns>A metadata layer with only the prompted values.</returns>
    public async Task<VideoMetadata> PromptAsync(
        VideoMetadata current,
        bool guided,
        CancellationToken cancellationToken,
        ProfileUploadDefaults? profileDefaults = null,
        InputFileGuard? guard = null)
    {
        string? video = null;
        string? title = null;
        string? description = null;
        IReadOnlyList<string>? tags = null;
        string? language = null;
        Dictionary<string, LocalizationMetadata>? localizations = null;
        string? thumbnail = null;
        List<CaptionMetadata>? captions = null;
        PublishMetadata? publish = null;

        if (guided)
        {
            Console.MarkupLine("[grey]Answer the prompts below. Optional ones accept an empty answer.[/]");
        }

        if (string.IsNullOrWhiteSpace(current.Video))
        {
            video = await AskPathAsync("Video file:", InputFileRules.VideoExtensions, optional: false, cancellationToken).ConfigureAwait(false);
        }

        if (string.IsNullOrWhiteSpace(current.Title))
        {
            title = await Console.PromptAsync(new TextPrompt<string>("Title:") { Validator = ValidateTitle }, cancellationToken).ConfigureAwait(false);
        }

        if (!guided && current.Localizations is { Count: > 0 }
            && string.IsNullOrWhiteSpace(current.Language)
            && string.IsNullOrWhiteSpace(profileDefaults?.Language))
        {
            language = await AskDefaultLanguageAsync(cancellationToken).ConfigureAwait(false);
        }

        if (guided)
        {
            var hasDefaultDescription = profileDefaults?.Description is not null || profileDefaults?.DescriptionFile is not null;
            var descriptionPrompt = hasDefaultDescription
                ? "Edit the description in your editor? (pre-filled with profile default; no keeps default)"
                : "Write a description in your editor?";
            if (current.Description is null && current.DescriptionFile is null
                && await Console.PromptAsync(ConfirmationPrompts.Create(descriptionPrompt, defaultValue: !hasDefaultDescription), cancellationToken).ConfigureAwait(false))
            {
                var initialText = ReadDefaultDescription(profileDefaults, guard);
                description = await environment.DescriptionEditor.EditAsync(initialText, cancellationToken).ConfigureAwait(false);
                if (description is null)
                {
                    Console.MarkupLine(hasDefaultDescription
                        ? "[yellow]The editor didn't finish; keeping the profile default description.[/]"
                        : "[yellow]The editor didn't finish; continuing without a description.[/]");
                }
            }

            if (current.Tags is null)
            {
                var tagsPrompt = profileDefaults?.Tags is { Count: > 0 } defaultTags
                    ? $"Tags (comma-separated, optional; empty keeps profile default: {Markup.Escape(string.Join(", ", defaultTags))}):"
                    : "Tags (comma-separated, optional):";
                var answer = await Console.PromptAsync(new TextPrompt<string>(tagsPrompt) { AllowEmpty = true }, cancellationToken).ConfigureAwait(false);
                tags = UploadOptionParser.SplitTags([answer]);
                if (tags.Count == 0)
                {
                    tags = null;
                }
            }

            if (current.Thumbnail is null)
            {
                thumbnail = await AskPathAsync("Thumbnail (.jpg or .png, optional):", InputFileRules.ThumbnailExtensions, optional: true, cancellationToken).ConfigureAwait(false);
            }

            if (current.Captions is null)
            {
                captions = await AskCaptionsAsync(cancellationToken).ConfigureAwait(false);
            }

            if (current.Localizations is null
                && await Console.PromptAsync(ConfirmationPrompts.Create("Add localized titles and descriptions?", defaultValue: false), cancellationToken).ConfigureAwait(false))
            {
                var effectiveDefaultLanguage = current.Language?.Trim();
                if (string.IsNullOrEmpty(effectiveDefaultLanguage))
                {
                    effectiveDefaultLanguage = profileDefaults?.Language?.Trim();
                    if (!string.IsNullOrEmpty(effectiveDefaultLanguage))
                    {
                        Console.MarkupLine($"[grey]Using default language '{Markup.Escape(effectiveDefaultLanguage)}' from profile defaults.[/]");
                    }
                    else
                    {
                        language = await AskDefaultLanguageAsync(cancellationToken).ConfigureAwait(false);
                        effectiveDefaultLanguage = language;
                    }
                }

                localizations = await AskLocalizationsAsync(effectiveDefaultLanguage, guard, cancellationToken).ConfigureAwait(false);
            }

            if (current.Publish is null)
            {
                publish = await AskPublishAsync(profileDefaults?.Privacy, cancellationToken).ConfigureAwait(false);
            }
        }

        return new VideoMetadata
        {
            Video = video,
            Title = title,
            Description = description,
            Tags = tags,
            Language = language,
            Localizations = localizations is { Count: > 0 } ? localizations : null,
            Thumbnail = thumbnail,
            Captions = captions is { Count: > 0 } ? captions : null,
            Publish = publish,
        };
    }

    private async Task<string?> AskPathAsync(string prompt, IReadOnlySet<string> extensions, bool optional, CancellationToken cancellationToken)
    {
        var answer = await Console.PromptAsync(
            new TextPrompt<string>(prompt)
            {
                AllowEmpty = optional,
                Validator = value =>
                {
                    var trimmed = TrimQuotes(value);
                    if (trimmed.Length == 0)
                    {
                        return optional ? ValidationResult.Success() : ValidationResult.Error("[red]A file is required.[/]");
                    }

                    var full = environment.ResolvePath(trimmed);
                    if (!File.Exists(full))
                    {
                        return ValidationResult.Error($"[red]{Markup.Escape(full)} doesn't exist.[/]");
                    }

                    return extensions.Contains(Path.GetExtension(full))
                        ? ValidationResult.Success()
                        : ValidationResult.Error($"[red]Use one of: {Markup.Escape(string.Join(", ", extensions.Order(StringComparer.Ordinal)))}.[/]");
                },
            },
            cancellationToken).ConfigureAwait(false);

        var path = TrimQuotes(answer);
        return path.Length == 0 ? null : environment.ResolvePath(path);
    }

    private async Task<List<CaptionMetadata>> AskCaptionsAsync(CancellationToken cancellationToken)
    {
        var captions = new List<CaptionMetadata>();
        while (true)
        {
            var answer = await Console.PromptAsync(
                new TextPrompt<string>("Caption as [blue]lang=file[/], for example en=en.srt (optional, empty to finish):")
                {
                    AllowEmpty = true,
                    Validator = value =>
                    {
                        if (string.IsNullOrWhiteSpace(value))
                        {
                            return ValidationResult.Success();
                        }

                        if (!UploadOptionParser.TryParseCaption(value, environment.CurrentDirectory, out var caption, out var error))
                        {
                            return ValidationResult.Error($"[red]{Markup.Escape(error)}[/]");
                        }

                        return File.Exists(caption.File) ? ValidationResult.Success() : ValidationResult.Error($"[red]{Markup.Escape(caption.File)} doesn't exist.[/]");
                    },
                },
                cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(answer))
            {
                return captions;
            }

            UploadOptionParser.TryParseCaption(answer, environment.CurrentDirectory, out var parsed, out _);
            captions.Add(parsed!);
        }
    }

    private async Task<string> AskDefaultLanguageAsync(CancellationToken cancellationToken)
    {
        var answer = await Console.PromptAsync(
            new TextPrompt<string>("Default language (BCP-47 code, for example ko or en-US; required for localizations):")
            {
                Validator = value =>
                {
                    var trimmed = value.Trim();
                    if (trimmed.Length == 0)
                    {
                        return ValidationResult.Error("[red]A default language code is required for localizations.[/]");
                    }

                    return MetadataValidator.IsValidLanguageCode(trimmed)
                        ? ValidationResult.Success()
                        : ValidationResult.Error($"[red]'{Markup.Escape(trimmed)}' isn't a language code such as ko or en-US.[/]");
                },
            },
            cancellationToken).ConfigureAwait(false);

        return answer.Trim();
    }

    private async Task<Dictionary<string, LocalizationMetadata>> AskLocalizationsAsync(
        string defaultLanguage,
        InputFileGuard? guard,
        CancellationToken cancellationToken)
    {
        var localizations = new Dictionary<string, LocalizationMetadata>(StringComparer.Ordinal);
        while (true)
        {
            var rawLang = await Console.PromptAsync(
                new TextPrompt<string>("Localized language code, for example ko or ja (empty to finish):")
                {
                    AllowEmpty = true,
                    Validator = value =>
                    {
                        var lang = value.Trim();
                        if (lang.Length == 0)
                        {
                            return ValidationResult.Success();
                        }

                        if (!MetadataValidator.IsValidLanguageCode(lang))
                        {
                            return ValidationResult.Error($"[red]'{Markup.Escape(lang)}' isn't a language code such as ko or en-US.[/]");
                        }

                        if (string.Equals(lang, defaultLanguage, StringComparison.OrdinalIgnoreCase))
                        {
                            return ValidationResult.Error($"[red]'{Markup.Escape(lang)}' is already the default language. Enter a different language code.[/]");
                        }

                        if (localizations.Keys.Any(existing => string.Equals(existing, lang, StringComparison.OrdinalIgnoreCase)))
                        {
                            return ValidationResult.Error($"[red]You already added a '{Markup.Escape(lang)}' localization.[/]");
                        }

                        return ValidationResult.Success();
                    },
                },
                cancellationToken).ConfigureAwait(false);

            var lang = rawLang.Trim();
            if (lang.Length == 0)
            {
                return localizations;
            }

            var locTitle = await Console.PromptAsync(
                new TextPrompt<string>($"Title ({Markup.Escape(lang)}):") { Validator = ValidateTitle },
                cancellationToken).ConfigureAwait(false);

            var (locDescription, locDescriptionFile, cancelled) = await AskLocalizedDescriptionAsync(lang, guard, cancellationToken).ConfigureAwait(false);
            if (cancelled)
            {
                Console.MarkupLine($"[grey]Skipped '{Markup.Escape(lang)}'.[/]");
                continue;
            }

            localizations[lang] = new LocalizationMetadata
            {
                Title = locTitle.Trim(),
                Description = locDescription,
                DescriptionFile = locDescriptionFile,
            };
        }
    }

    private async Task<(string? Description, string? DescriptionFile, bool Cancelled)> AskLocalizedDescriptionAsync(
        string lang,
        InputFileGuard? guard,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var choice = await Console.PromptAsync(
                new SelectionPrompt<string>()
                    .Title($"Description ({Markup.Escape(lang)}, required):")
                    .AddChoices(LocalizedDescriptionEditorChoice, LocalizedDescriptionFileChoice, LocalizedDescriptionCancelChoice),
                cancellationToken).ConfigureAwait(false);

            if (choice == LocalizedDescriptionCancelChoice)
            {
                return (null, null, true);
            }

            if (choice == LocalizedDescriptionEditorChoice)
            {
                var edited = await environment.DescriptionEditor.EditAsync(string.Empty, cancellationToken).ConfigureAwait(false);
                if (edited is null)
                {
                    Console.MarkupLine("[yellow]The editor didn't finish; a localized description is required.[/]");
                    continue;
                }

                if (TryValidateLocalizedDescriptionText(edited, out var normalized, out var error))
                {
                    return (normalized, null, false);
                }

                Console.MarkupLine($"[red]{Markup.Escape(error)}[/]");
                continue;
            }

            var path = await AskPathAsync($"Description file ({Markup.Escape(lang)}, .txt or .md):", InputFileRules.DescriptionExtensions, optional: false, cancellationToken).ConfigureAwait(false);
            if (path is null)
            {
                continue;
            }

            if (guard is not null)
            {
                try
                {
                    using var file = guard.Open(path, InputFileKind.DescriptionText);
                    using var reader = new StreamReader(
                        file.Stream,
                        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
                        detectEncodingFromByteOrderMarks: true);
                    var content = reader.ReadToEnd();
                    if (!TryValidateLocalizedDescriptionText(content, out _, out var error))
                    {
                        Console.MarkupLine($"[red]{Markup.Escape(error)}[/]");
                        continue;
                    }
                }
                catch (InputFileRejectedException ex)
                {
                    Console.MarkupLine($"[red]{Markup.Escape(ex.Message)}[/]");
                    continue;
                }
                catch (DecoderFallbackException)
                {
                    Console.MarkupLine($"[red]The description file '{Markup.Escape(path)}' isn't valid UTF-8 text.[/]");
                    continue;
                }
            }

            return (null, path, false);
        }
    }

    private static bool TryValidateLocalizedDescriptionText(string text, out string normalized, out string error)
    {
        normalized = MetadataValidator.NormalizeText(text);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            error = "The description can't be empty.";
            return false;
        }

        var characters = normalized.EnumerateRunes().Count();
        if (characters > MetadataLimits.DescriptionMaxCharacters)
        {
            error = string.Create(CultureInfo.InvariantCulture, $"The description is {characters:N0} characters; the limit is {MetadataLimits.DescriptionMaxCharacters:N0}.");
            return false;
        }

        if (normalized.AsSpan().IndexOfAny('<', '>') >= 0)
        {
            error = "The description can't contain < or >.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private async Task<PublishMetadata> AskPublishAsync(PrivacyStatus? defaultPrivacy, CancellationToken cancellationToken)
    {
        var baseChoices = new (PrivacyStatus? Status, string Label)[]
        {
            (PrivacyStatus.Private, PrivateChoice),
            (PrivacyStatus.Unlisted, UnlistedChoice),
            (PrivacyStatus.Public, PublicChoice),
            (null, ScheduledChoice),
        };

        var ordered = defaultPrivacy is null
            ? baseChoices.Select(item => (item.Status, item.Label)).ToList()
            : baseChoices
                .OrderByDescending(item => item.Status == defaultPrivacy)
                .Select(item => (item.Status, Label: item.Status == defaultPrivacy ? $"{item.Label} (profile default)" : item.Label))
                .ToList();

        var choice = await Console.PromptAsync(
            new SelectionPrompt<string>()
                .Title("Visibility after the upload (it's uploaded as private first):")
                .AddChoices(ordered.Select(item => item.Label)),
            cancellationToken).ConfigureAwait(false);

        var selected = ordered.First(item => item.Label == choice);
        return selected.Status switch
        {
            PrivacyStatus.Unlisted => new PublishMetadata { Privacy = PrivacyStatus.Unlisted },
            PrivacyStatus.Public => new PublishMetadata { Privacy = PrivacyStatus.Public },
            null => new PublishMetadata { Privacy = PrivacyStatus.Public, At = await AskScheduleAsync(cancellationToken).ConfigureAwait(false) },
            _ => new PublishMetadata { Privacy = PrivacyStatus.Private },
        };
    }

    private async Task<DateTimeOffset> AskScheduleAsync(CancellationToken cancellationToken)
    {
        var offset = TimeZoneInfo.Local.GetUtcOffset(environment.TimeProvider.GetUtcNow());
        var answer = await Console.PromptAsync(
            new TextPrompt<string>($"Publish at (local time is UTC{(offset < TimeSpan.Zero ? "-" : "+")}{offset:hh\\:mm}), for example 2028-01-15 09:00:")
            {
                Validator = value => UploadOptionParser.TryParseDateTime(value, out var at) && at > environment.TimeProvider.GetUtcNow()
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]Enter a future date and time, such as 2028-01-15 09:00 or 2028-01-15T09:00:00+09:00.[/]"),
            },
            cancellationToken).ConfigureAwait(false);

        UploadOptionParser.TryParseDateTime(answer, out var publishAt);
        Console.MarkupLine($"[grey]Scheduled for {publishAt.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture)}.[/]");
        return publishAt;
    }

    private static ValidationResult ValidateTitle(string value)
    {
        var title = value.Trim();
        if (title.Length == 0)
        {
            return ValidationResult.Error("[red]A title is required.[/]");
        }

        if (title.EnumerateRunes().Count() > MetadataLimits.TitleMaxCharacters)
        {
            return ValidationResult.Error($"[red]Use at most {MetadataLimits.TitleMaxCharacters} characters.[/]");
        }

        return title.AsSpan().IndexOfAny('<', '>') >= 0 ? ValidationResult.Error("[red]The title can't contain < or >.[/]") : ValidationResult.Success();
    }

    /// <summary>Terminals wrap dragged-and-dropped paths in quotes.</summary>
    private static string TrimQuotes(string value) => value.Trim().Trim('"', '\'').Trim();

    private string ReadDefaultDescription(ProfileUploadDefaults? profileDefaults, InputFileGuard? guard)
    {
        if (profileDefaults?.Description is { } inline)
        {
            return inline;
        }

        if (profileDefaults?.DescriptionFile is not { } path || guard is null)
        {
            return string.Empty;
        }

        try
        {
            using var file = guard.Open(path, InputFileKind.DescriptionText);
            using var reader = new StreamReader(
                file.Stream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true),
                detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is InputFileRejectedException or DecoderFallbackException or IOException)
        {
            Console.MarkupLine($"[yellow]Couldn't read the profile default description file '{Markup.Escape(path)}'; opening an empty editor.[/]");
            return string.Empty;
        }
    }
}
