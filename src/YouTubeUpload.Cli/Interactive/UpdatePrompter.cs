using System.Globalization;
using System.Text;
using Spectre.Console;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Update;
using YouTubeUpload.Core.Upload;
using ValidationResult = Spectre.Console.ValidationResult;

namespace YouTubeUpload.Cli.Interactive;

/// <summary>
/// Displays the video's current metadata on YouTube, lets the user pick which fields to edit, and prompts only for those
/// fields with the current YouTube values pre-filled as defaults. Every prompt uses <c>PromptAsync</c> for cancellation.
/// </summary>
internal sealed class UpdatePrompter(CliEnvironment environment)
{
    private const string FieldTitle = "Title";
    private const string FieldDescription = "Description";
    private const string FieldTags = "Tags";
    private const string FieldCategory = "Category";
    private const string FieldLanguage = "Language";
    private const string FieldLocalizations = "Localizations";
    private const string FieldThumbnail = "Thumbnail";
    private const string FieldCaptions = "Captions";
    private const string FieldPlaylists = "Playlists";
    private const string FieldVisibility = "Visibility & schedule";
    private const string FieldStatusFlags = "Status flags (made for kids, AI, embeddable, stats, license)";

    private const string FlagMadeForKids = "Made for kids";
    private const string FlagSyntheticMedia = "Altered or synthetic content";
    private const string FlagEmbeddable = "Embeddable";
    private const string FlagPublicStats = "Public stats viewable";
    private const string FlagLicense = "License";

    private IAnsiConsole Console => environment.Console;

    public async Task<UpdateInput> PromptAsync(VideoDetails current, InputFileGuard guard, CancellationToken cancellationToken)
    {
        RenderCurrentValues(current);

        var selectedFields = await Console.PromptAsync(
            new MultiSelectionPrompt<string>()
                .Title("Select the fields to edit (Space to toggle, Enter to confirm):")
                .NotRequired()
                .InstructionsText("[grey](Press [blue]<space>[/] to toggle, [green]<enter>[/] to accept)[/]")
                .AddChoices(
                    FieldTitle,
                    FieldDescription,
                    FieldTags,
                    FieldCategory,
                    FieldLanguage,
                    FieldLocalizations,
                    FieldThumbnail,
                    FieldCaptions,
                    FieldPlaylists,
                    FieldVisibility,
                    FieldStatusFlags),
            cancellationToken).ConfigureAwait(false);

        if (selectedFields.Count == 0)
        {
            return new UpdateInput();
        }

        string? title = null;
        string? description = null;
        string? descriptionFile = null;
        var clearDescription = false;
        IReadOnlyList<string>? tags = null;
        var clearTags = false;
        string? category = null;
        string? language = null;
        Dictionary<string, LocalizationMetadata>? localizations = null;
        var removeLocalizations = new List<string>();
        string? thumbnail = null;
        List<CaptionMetadata>? captions = null;
        var addPlaylists = new List<string>();
        var removePlaylists = new List<string>();
        PublishMetadata? publish = null;
        bool? madeForKids = null;
        bool? syntheticMedia = null;
        bool? embeddable = null;
        bool? publicStats = null;
        VideoLicense? license = null;

        if (selectedFields.Contains(FieldTitle))
        {
            title = await Console.PromptAsync(
                new TextPrompt<string>("Title:")
                    .DefaultValue(current.Snippet.Title)
                    .Validate(ValidateTitle),
                cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldDescription))
        {
            (description, descriptionFile, clearDescription) = await AskDescriptionAsync(current.Snippet.Description, guard, cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldTags))
        {
            (tags, clearTags) = await AskTagsAsync(current.Snippet.Tags, cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldCategory))
        {
            category = await Console.PromptAsync(
                new TextPrompt<string>("Category (ID or name):")
                    .DefaultValue(current.Snippet.CategoryId)
                    .Validate(value => VideoCategories.TryResolve(value, out _)
                        ? ValidationResult.Success()
                        : ValidationResult.Error("[red]Enter a numeric category ID or a known category name.[/]")),
                cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldLanguage))
        {
            var prompt = new TextPrompt<string>("Default language (BCP-47 code, e.g. ko or en-US):")
                .Validate(value => MetadataValidator.IsValidLanguageCode(value.Trim())
                    ? ValidationResult.Success()
                    : ValidationResult.Error($"[red]'{Markup.Escape(value.Trim())}' isn't a language code such as ko or en-US.[/]"));
            if (!string.IsNullOrWhiteSpace(current.Snippet.DefaultLanguage))
            {
                prompt.DefaultValue(current.Snippet.DefaultLanguage);
            }

            language = (await Console.PromptAsync(prompt, cancellationToken).ConfigureAwait(false)).Trim();
        }

        if (selectedFields.Contains(FieldLocalizations))
        {
            var effectiveDefaultLanguage = language ?? current.Snippet.DefaultLanguage;
            if (string.IsNullOrWhiteSpace(effectiveDefaultLanguage))
            {
                effectiveDefaultLanguage = (await Console.PromptAsync(
                    new TextPrompt<string>("Default language (required for localizations, e.g. ko or en-US):")
                        .Validate(value => MetadataValidator.IsValidLanguageCode(value.Trim())
                            ? ValidationResult.Success()
                            : ValidationResult.Error($"[red]'{Markup.Escape(value.Trim())}' isn't a language code.[/]")),
                    cancellationToken).ConfigureAwait(false)).Trim();
                language = effectiveDefaultLanguage;
            }

            (localizations, removeLocalizations) = await AskLocalizationsAsync(current, effectiveDefaultLanguage, guard, cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldThumbnail))
        {
            thumbnail = await AskPathAsync("Thumbnail (.jpg or .png, empty to cancel):", InputFileRules.ThumbnailExtensions, optional: true, cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldCaptions))
        {
            captions = await AskCaptionsAsync(cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldPlaylists))
        {
            (addPlaylists, removePlaylists) = await AskPlaylistsAsync(cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldVisibility))
        {
            publish = await AskVisibilityAsync(current.Status, cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldStatusFlags))
        {
            (madeForKids, syntheticMedia, embeddable, publicStats, license) = await AskStatusFlagsAsync(current.Status, cancellationToken).ConfigureAwait(false);
        }

        return new UpdateInput
        {
            FromOptions = new VideoMetadata
            {
                Title = title,
                Description = description,
                DescriptionFile = descriptionFile,
                Tags = tags,
                Category = category,
                Language = language,
                Localizations = localizations is { Count: > 0 } ? localizations : null,
                Thumbnail = thumbnail,
                Captions = captions is { Count: > 0 } ? captions : null,
                SelfDeclaredMadeForKids = madeForKids,
                ContainsSyntheticMedia = syntheticMedia,
                Embeddable = embeddable,
                PublicStatsViewable = publicStats,
                License = license,
                Publish = publish,
            },
            ClearDescription = clearDescription,
            ClearTags = clearTags,
            RemoveLocalizations = removeLocalizations,
            AddPlaylistsFromOptions = addPlaylists,
            RemovePlaylists = removePlaylists,
        };
    }

    private void RenderCurrentValues(VideoDetails current)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .Title("[bold]Current video metadata[/]")
            .AddColumn("Field")
            .AddColumn("Value");

        table.AddRow("Video", $"https://youtu.be/{Markup.Escape(current.VideoId)}");
        table.AddRow("Title", Markup.Escape(current.Snippet.Title));
        table.AddRow("Description", DescribeDescription(current.Snippet.Description));
        table.AddRow("Tags", current.Snippet.Tags.Count == 0
            ? "[grey](none)[/]"
            : Markup.Escape(string.Join(", ", current.Snippet.Tags)));
        table.AddRow("Category", Markup.Escape(VideoCategories.Describe(current.Snippet.CategoryId)));
        table.AddRow("Language", string.IsNullOrWhiteSpace(current.Snippet.DefaultLanguage)
            ? "[grey](not set)[/]"
            : Markup.Escape(current.Snippet.DefaultLanguage));

        var nonDefault = current.Localizations
            .Where(pair => string.IsNullOrWhiteSpace(current.Snippet.DefaultLanguage)
                || !string.Equals(pair.Key, current.Snippet.DefaultLanguage, StringComparison.OrdinalIgnoreCase))
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (nonDefault.Count > 0)
        {
            table.AddRow("Localizations", string.Join("\n", nonDefault.Select(pair => $"{Markup.Escape(pair.Key)}: {Markup.Escape(pair.Value.Title)}")));
        }

        var currentPrivacy = current.Status.PrivacyStatus.ToLowerInvariant() switch
        {
            "public" => PrivacyStatus.Public,
            "unlisted" => PrivacyStatus.Unlisted,
            _ => PrivacyStatus.Private,
        };
        table.AddRow("Visibility", Markup.Escape(UploadPlanner.DescribeVisibility(currentPrivacy, current.Status.PublishAt, asAction: false)));
        table.AddRow("Made for kids", FormatFlag(current.Status.SelfDeclaredMadeForKids));
        table.AddRow("Altered or synthetic content", FormatFlag(current.Status.ContainsSyntheticMedia));
        table.AddRow("Embeddable", FormatFlag(current.Status.Embeddable));
        table.AddRow("Public stats", FormatFlag(current.Status.PublicStatsViewable));
        table.AddRow("License", string.IsNullOrWhiteSpace(current.Status.License) ? "[grey](not set)[/]" : Markup.Escape(current.Status.License));

        Console.Write(table);
    }

    private async Task<(string? Description, string? DescriptionFile, bool Clear)> AskDescriptionAsync(
        string? currentDescription,
        InputFileGuard guard,
        CancellationToken cancellationToken)
    {
        const string editInEditor = "Edit in editor (pre-filled with current description)";
        const string useFile = "Use a .txt or .md file";
        const string clear = "Clear description";
        const string keep = "Keep current";

        var choice = await Console.PromptAsync(
            new SelectionPrompt<string>()
                .Title("Description:")
                .AddChoices(editInEditor, useFile, clear, keep),
            cancellationToken).ConfigureAwait(false);

        if (choice == keep)
        {
            return (null, null, false);
        }

        if (choice == clear)
        {
            return (null, null, true);
        }

        if (choice == useFile)
        {
            var path = await AskPathAsync("Description file (.txt or .md):", InputFileRules.DescriptionExtensions, optional: true, cancellationToken).ConfigureAwait(false);
            return (null, path, false);
        }

        var edited = await environment.DescriptionEditor.EditAsync(currentDescription ?? string.Empty, cancellationToken).ConfigureAwait(false);
        if (edited is null)
        {
            Console.MarkupLine("[yellow]The editor didn't finish; keeping the current description.[/]");
            return (null, null, false);
        }

        var normalized = MetadataValidator.NormalizeText(edited);
        return normalized.Length == 0 ? (null, null, true) : (normalized, null, false);
    }

    private async Task<(IReadOnlyList<string>? Tags, bool Clear)> AskTagsAsync(IReadOnlyList<string> currentTags, CancellationToken cancellationToken)
    {
        const string replace = "Edit tags";
        const string clear = "Clear all tags";
        const string keep = "Keep current";

        var choice = await Console.PromptAsync(
            new SelectionPrompt<string>()
                .Title("Tags:")
                .AddChoices(replace, clear, keep),
            cancellationToken).ConfigureAwait(false);

        if (choice == keep)
        {
            return (null, false);
        }

        if (choice == clear)
        {
            return (null, true);
        }

        var prompt = new TextPrompt<string>("Tags (comma-separated):") { AllowEmpty = true };
        if (currentTags.Count > 0)
        {
            prompt.DefaultValue(string.Join(", ", currentTags));
        }

        var answer = await Console.PromptAsync(prompt, cancellationToken).ConfigureAwait(false);
        var parsed = UploadOptionParser.SplitTags([answer]);
        return parsed.Count == 0 ? (null, true) : (parsed, false);
    }

    private async Task<(Dictionary<string, LocalizationMetadata> Updated, List<string> Removed)> AskLocalizationsAsync(
        VideoDetails current,
        string defaultLanguage,
        InputFileGuard guard,
        CancellationToken cancellationToken)
    {
        var updated = new Dictionary<string, LocalizationMetadata>(StringComparer.OrdinalIgnoreCase);
        var removed = new List<string>();
        var existingByLang = current.Localizations
            .Where(pair => !string.Equals(pair.Key, defaultLanguage, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

        const string addOrUpdate = "Add or update a language";
        const string remove = "Remove a language";
        const string done = "Done editing localizations";

        while (true)
        {
            var removable = existingByLang.Keys
                .Where(lang => !removed.Contains(lang, StringComparer.OrdinalIgnoreCase))
                .OrderBy(lang => lang, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var menu = new SelectionPrompt<string>().Title("Localizations:").AddChoices(addOrUpdate);
            if (removable.Count > 0)
            {
                menu.AddChoice(remove);
            }

            menu.AddChoice(done);
            var action = await Console.PromptAsync(menu, cancellationToken).ConfigureAwait(false);
            if (action == done)
            {
                return (updated, removed);
            }

            if (action == remove)
            {
                var toRemove = await Console.PromptAsync(
                    new SelectionPrompt<string>()
                        .Title("Which localization language should be removed?")
                        .AddChoices(removable),
                    cancellationToken).ConfigureAwait(false);
                removed.Add(toRemove);
                updated.Remove(toRemove);
                continue;
            }

            var rawLang = await Console.PromptAsync(
                new TextPrompt<string>("Localized language code (e.g. ko or ja):")
                    .Validate(value =>
                    {
                        var lang = value.Trim();
                        if (!MetadataValidator.IsValidLanguageCode(lang))
                        {
                            return ValidationResult.Error($"[red]'{Markup.Escape(lang)}' isn't a language code.[/] ");
                        }

                        if (string.Equals(lang, defaultLanguage, StringComparison.OrdinalIgnoreCase))
                        {
                            return ValidationResult.Error($"[red]'{Markup.Escape(lang)}' is the default language; edit the top-level title/description instead.[/]");
                        }

                        return ValidationResult.Success();
                    }),
                cancellationToken).ConfigureAwait(false);
            var lang = rawLang.Trim();
            removed.RemoveAll(item => string.Equals(item, lang, StringComparison.OrdinalIgnoreCase));

            existingByLang.TryGetValue(lang, out var existing);
            var titlePrompt = new TextPrompt<string>($"Title ({Markup.Escape(lang)}):").Validate(ValidateTitle);
            if (existing is not null)
            {
                titlePrompt.DefaultValue(existing.Title);
            }

            var locTitle = (await Console.PromptAsync(titlePrompt, cancellationToken).ConfigureAwait(false)).Trim();

            var (locDescription, locDescriptionFile, cancelled) = await AskLocalizedDescriptionAsync(lang, existing?.Description, guard, cancellationToken).ConfigureAwait(false);
            if (cancelled)
            {
                Console.MarkupLine($"[grey]Skipped '{Markup.Escape(lang)}'.[/]");
                continue;
            }

            updated[existing?.Language ?? lang] = new LocalizationMetadata
            {
                Title = locTitle,
                Description = locDescription,
                DescriptionFile = locDescriptionFile,
            };
        }
    }

    private async Task<(string? Description, string? DescriptionFile, bool Cancelled)> AskLocalizedDescriptionAsync(
        string lang,
        string? existingDescription,
        InputFileGuard guard,
        CancellationToken cancellationToken)
    {
        const string keep = "Keep current description";
        const string editInEditor = "Edit in editor";
        const string useFile = "Use a .txt or .md file";
        const string cancel = "Cancel this language";

        while (true)
        {
            var prompt = new SelectionPrompt<string>().Title($"Description ({Markup.Escape(lang)}):");
            if (existingDescription is not null)
            {
                prompt.AddChoice(keep);
            }

            prompt.AddChoices(editInEditor, useFile, cancel);
            var choice = await Console.PromptAsync(prompt, cancellationToken).ConfigureAwait(false);
            if (choice == cancel)
            {
                return (null, null, true);
            }

            if (choice == keep)
            {
                return (null, null, false);
            }

            if (choice == editInEditor)
            {
                var edited = await environment.DescriptionEditor.EditAsync(existingDescription ?? string.Empty, cancellationToken).ConfigureAwait(false);
                if (edited is null)
                {
                    Console.MarkupLine("[yellow]The editor didn't finish; a localized description is required.[/]");
                    continue;
                }

                var normalized = MetadataValidator.NormalizeText(edited);
                if (string.IsNullOrWhiteSpace(normalized))
                {
                    Console.MarkupLine("[red]A localized description can't be empty.[/]");
                    continue;
                }

                return (normalized, null, false);
            }

            var path = await AskPathAsync($"Description file ({Markup.Escape(lang)}, .txt or .md):", InputFileRules.DescriptionExtensions, optional: false, cancellationToken).ConfigureAwait(false);
            if (path is null)
            {
                continue;
            }

            try
            {
                using var file = guard.Open(path, InputFileKind.DescriptionText);
                using var reader = new StreamReader(file.Stream, new UTF8Encoding(false, throwOnInvalidBytes: true), detectEncodingFromByteOrderMarks: true);
                var text = MetadataValidator.NormalizeText(reader.ReadToEnd());
                if (string.IsNullOrWhiteSpace(text))
                {
                    Console.MarkupLine("[red]The description file can't be empty.[/]");
                    continue;
                }
            }
            catch (Exception ex) when (ex is InputFileRejectedException or DecoderFallbackException)
            {
                Console.MarkupLine($"[red]{Markup.Escape(ex.Message)}[/]");
                continue;
            }

            return (null, path, false);
        }
    }

    private async Task<List<CaptionMetadata>> AskCaptionsAsync(CancellationToken cancellationToken)
    {
        var captions = new List<CaptionMetadata>();
        while (true)
        {
            var answer = await Console.PromptAsync(
                new TextPrompt<string>("Caption to add or replace as [blue]lang=file[/], e.g. en=en.srt (empty to finish):")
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

                        return File.Exists(caption.File)
                            ? ValidationResult.Success()
                            : ValidationResult.Error($"[red]{Markup.Escape(caption.File)} doesn't exist.[/]");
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

    private async Task<(List<string> Add, List<string> Remove)> AskPlaylistsAsync(CancellationToken cancellationToken)
    {
        var add = new List<string>();
        var remove = new List<string>();
        const string addChoice = "Add to a playlist";
        const string removeChoice = "Remove from a playlist";
        const string doneChoice = "Done editing playlists";

        while (true)
        {
            var choice = await Console.PromptAsync(
                new SelectionPrompt<string>()
                    .Title("Playlists:")
                    .AddChoices(addChoice, removeChoice, doneChoice),
                cancellationToken).ConfigureAwait(false);

            if (choice == doneChoice)
            {
                return (add, remove);
            }

            var promptLabel = choice == addChoice ? "Playlist ID or URL to add to:" : "Playlist ID or URL to remove from:";
            var answer = await Console.PromptAsync(
                new TextPrompt<string>(promptLabel)
                    .Validate(value => PlaylistReference.TryParse(value, out _)
                        ? ValidationResult.Success()
                        : ValidationResult.Error("[red]Enter a playlist ID or a playlist URL with list=.[/]")),
                cancellationToken).ConfigureAwait(false);

            if (choice == addChoice)
            {
                add.Add(answer.Trim());
            }
            else
            {
                remove.Add(answer.Trim());
            }
        }
    }

    private async Task<PublishMetadata?> AskVisibilityAsync(VideoStatusSettings current, CancellationToken cancellationToken)
    {
        const string privateChoice = "Private";
        const string unlistedChoice = "Unlisted";
        const string publicChoice = "Public";
        const string scheduledChoice = "Public at a scheduled time";
        const string keepChoice = "Keep current";

        var currentPrivacy = current.PublishAt is not null
            ? (PrivacyStatus?)null
            : current.PrivacyStatus.ToLowerInvariant() switch
            {
                "public" => PrivacyStatus.Public,
                "unlisted" => PrivacyStatus.Unlisted,
                _ => PrivacyStatus.Private,
            };

        var items = new (PrivacyStatus? Status, string Label)[]
        {
            (PrivacyStatus.Private, privateChoice),
            (PrivacyStatus.Unlisted, unlistedChoice),
            (PrivacyStatus.Public, publicChoice),
            (null, scheduledChoice),
        };

        var ordered = items
            .OrderByDescending(item => item.Status == currentPrivacy)
            .Select(item => (item.Status, Label: item.Status == currentPrivacy ? $"{item.Label} (current)" : item.Label))
            .ToList();

        var choice = await Console.PromptAsync(
            new SelectionPrompt<string>()
                .Title("Visibility:")
                .AddChoices(ordered.Select(item => item.Label).Append(keepChoice)),
            cancellationToken).ConfigureAwait(false);

        if (choice == keepChoice)
        {
            return null;
        }

        var selected = ordered.First(item => item.Label == choice);
        return selected.Status switch
        {
            PrivacyStatus.Private => new PublishMetadata { Privacy = PrivacyStatus.Private },
            PrivacyStatus.Unlisted => new PublishMetadata { Privacy = PrivacyStatus.Unlisted },
            PrivacyStatus.Public => new PublishMetadata { Privacy = PrivacyStatus.Public },
            null => new PublishMetadata { Privacy = PrivacyStatus.Public, At = await AskScheduleAsync(cancellationToken).ConfigureAwait(false) },
            _ => null,
        };
    }

    private async Task<DateTimeOffset> AskScheduleAsync(CancellationToken cancellationToken)
    {
        var offset = TimeZoneInfo.Local.GetUtcOffset(environment.TimeProvider.GetUtcNow());
        var answer = await Console.PromptAsync(
            new TextPrompt<string>($"Publish at (local time is UTC{(offset < TimeSpan.Zero ? "-" : "+")}{offset:hh\\:mm}), e.g. 2028-01-15 09:00:")
                .Validate(value => UploadOptionParser.TryParseDateTime(value, out var at) && at > environment.TimeProvider.GetUtcNow()
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]Enter a future date and time.[/]")),
            cancellationToken).ConfigureAwait(false);

        UploadOptionParser.TryParseDateTime(answer, out var publishAt);
        return publishAt;
    }

    private async Task<(bool? MadeForKids, bool? SyntheticMedia, bool? Embeddable, bool? PublicStats, VideoLicense? License)> AskStatusFlagsAsync(
        VideoStatusSettings current,
        CancellationToken cancellationToken)
    {
        var chosen = await Console.PromptAsync(
            new MultiSelectionPrompt<string>()
                .Title("Select the status flags to edit:")
                .NotRequired()
                .AddChoices(FlagMadeForKids, FlagSyntheticMedia, FlagEmbeddable, FlagPublicStats, FlagLicense),
            cancellationToken).ConfigureAwait(false);

        bool? madeForKids = null;
        bool? syntheticMedia = null;
        bool? embeddable = null;
        bool? publicStats = null;
        VideoLicense? license = null;

        if (chosen.Contains(FlagMadeForKids))
        {
            madeForKids = await Console.PromptAsync(
                ConfirmationPrompts.Create("Made for kids?", current.SelfDeclaredMadeForKids ?? false),
                cancellationToken).ConfigureAwait(false);
        }

        if (chosen.Contains(FlagSyntheticMedia))
        {
            syntheticMedia = await Console.PromptAsync(
                ConfirmationPrompts.Create("Contains realistic altered or synthetic (AI-generated) content?", current.ContainsSyntheticMedia ?? false),
                cancellationToken).ConfigureAwait(false);
        }

        if (chosen.Contains(FlagEmbeddable))
        {
            embeddable = await Console.PromptAsync(
                ConfirmationPrompts.Create("Allow embedding on other websites?", current.Embeddable ?? true),
                cancellationToken).ConfigureAwait(false);
        }

        if (chosen.Contains(FlagPublicStats))
        {
            publicStats = await Console.PromptAsync(
                ConfirmationPrompts.Create("Show extended statistics publicly?", current.PublicStatsViewable ?? true),
                cancellationToken).ConfigureAwait(false);
        }

        if (chosen.Contains(FlagLicense))
        {
            var licenseChoice = await Console.PromptAsync(
                new SelectionPrompt<string>()
                    .Title("License:")
                    .AddChoices("youtube", "creativeCommon"),
                cancellationToken).ConfigureAwait(false);
            license = UploadOptionParser.ParseLicense(licenseChoice);
        }

        return (madeForKids, syntheticMedia, embeddable, publicStats, license);
    }

    private async Task<string?> AskPathAsync(string prompt, IReadOnlySet<string> extensions, bool optional, CancellationToken cancellationToken)
    {
        var answer = await Console.PromptAsync(
            new TextPrompt<string>(prompt)
            {
                AllowEmpty = optional,
                Validator = value =>
                {
                    var trimmed = value.Trim().Trim('"', '\'').Trim();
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

        var path = answer.Trim().Trim('"', '\'').Trim();
        return path.Length == 0 ? null : environment.ResolvePath(path);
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

    private static string DescribeDescription(string? description)
    {
        if (string.IsNullOrEmpty(description))
        {
            return "[grey](empty)[/]";
        }

        var lines = description.Split('\n');
        var first = lines[0].Length > 60 ? lines[0][..60] + "…" : lines[0];
        var chars = description.EnumerateRunes().Count();
        return $"{Markup.Escape(first)} [grey]({lines.Length} line{(lines.Length == 1 ? string.Empty : "s")}, {chars.ToString("N0", CultureInfo.InvariantCulture)} chars)[/]";
    }

    private static string FormatFlag(bool? value) => value switch
    {
        true => "yes",
        false => "no",
        null => "[grey](not set)[/]",
    };
}
