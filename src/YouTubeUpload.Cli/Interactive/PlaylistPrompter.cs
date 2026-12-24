using System.Globalization;
using System.Text;
using Spectre.Console;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Playlists;
using YouTubeUpload.Core.Security;
using ValidationResult = Spectre.Console.ValidationResult;

namespace YouTubeUpload.Cli.Interactive;

/// <summary>
/// Interactive prompts for <c>ytup playlist</c> commands. Every prompt uses <c>PromptAsync</c> so Ctrl+C cancels cleanly.
/// </summary>
internal sealed class PlaylistPrompter(CliEnvironment environment)
{
    private const string FieldTitle = "Title";
    private const string FieldDescription = "Description";
    private const string FieldPrivacy = "Privacy";
    private const string FieldLanguage = "Language";
    private const string FieldLocalizations = "Localizations";

    private const string PrivateChoice = "Private: only you can view";
    private const string UnlistedChoice = "Unlisted: anyone with the link can view";
    private const string PublicChoice = "Public: anyone can search and view";

    private IAnsiConsole Console => environment.Console;

    public async Task<string> PromptPlaylistIdAsync(CancellationToken cancellationToken)
    {
        var answer = await Console.PromptAsync(
            new TextPrompt<string>("Playlist ID or URL:")
                .Validate(value => PlaylistReference.TryParse(value, out _)
                    ? ValidationResult.Success()
                    : ValidationResult.Error("[red]Enter a YouTube playlist ID or URL (such as youtube.com/playlist?list=<id>).[/]")),
            cancellationToken).ConfigureAwait(false);

        PlaylistReference.TryParse(answer, out var playlistId);
        return playlistId!;
    }

    public async Task<PlaylistCreateInput> PromptCreateAsync(
        PlaylistCreateInput current,
        bool guided,
        InputFileGuard guard,
        CancellationToken cancellationToken)
    {
        var title = current.Title;
        var description = current.Description;
        var privacy = current.Privacy;
        var language = current.Language;
        var localizations = current.Localizations;

        if (guided)
        {
            Console.MarkupLine("[grey]Answer the prompts below. Optional ones accept an empty answer.[/]");
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            title = await Console.PromptAsync(
                new TextPrompt<string>("Title:") { Validator = ValidateTitle },
                cancellationToken).ConfigureAwait(false);
        }

        if (!guided && localizations is { Count: > 0 } && string.IsNullOrWhiteSpace(language))
        {
            language = await AskDefaultLanguageAsync(cancellationToken).ConfigureAwait(false);
        }

        if (guided)
        {
            if (description is null && current.DescriptionFile is null
                && await Console.PromptAsync(ConfirmationPrompts.Create("Write a description in your editor?", defaultValue: false), cancellationToken).ConfigureAwait(false))
            {
                description = await environment.DescriptionEditor.EditAsync(string.Empty, cancellationToken).ConfigureAwait(false);
                if (description is null)
                {
                    Console.MarkupLine("[yellow]The editor didn't finish; continuing without a description.[/]");
                }
            }

            if (privacy is null)
            {
                privacy = await AskPrivacyAsync(PrivacyStatus.Private, cancellationToken).ConfigureAwait(false);
            }

            if (localizations is null
                && await Console.PromptAsync(ConfirmationPrompts.Create("Add localized titles and descriptions?", defaultValue: false), cancellationToken).ConfigureAwait(false))
            {
                var effectiveDefaultLanguage = language?.Trim();
                if (string.IsNullOrEmpty(effectiveDefaultLanguage))
                {
                    language = await AskDefaultLanguageAsync(cancellationToken).ConfigureAwait(false);
                    effectiveDefaultLanguage = language;
                }

                localizations = await AskCreateLocalizationsAsync(effectiveDefaultLanguage, guard, cancellationToken).ConfigureAwait(false);
            }
        }

        return current with
        {
            Title = title,
            Description = description,
            Privacy = privacy,
            Language = language,
            Localizations = localizations is { Count: > 0 } ? localizations : null,
        };
    }

    public async Task<PlaylistUpdateInput> PromptUpdateAsync(
        PlaylistDetails current,
        InputFileGuard guard,
        CancellationToken cancellationToken)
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
                    FieldPrivacy,
                    FieldLanguage,
                    FieldLocalizations),
            cancellationToken).ConfigureAwait(false);

        if (selectedFields.Count == 0)
        {
            return new PlaylistUpdateInput();
        }

        string? title = null;
        string? description = null;
        string? descriptionFile = null;
        var clearDescription = false;
        PrivacyStatus? privacy = null;
        string? language = null;
        var clearLanguage = false;
        Dictionary<string, LocalizationMetadata>? localizations = null;
        var removeLocalizations = new List<string>();

        if (selectedFields.Contains(FieldTitle))
        {
            title = await Console.PromptAsync(
                new TextPrompt<string>("Title:")
                    .DefaultValue(current.Title)
                    .Validate(ValidateTitle),
                cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldDescription))
        {
            (description, descriptionFile, clearDescription) = await AskUpdateDescriptionAsync(current.Description, guard, cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldPrivacy))
        {
            var currentPrivacy = UploadOptionParser.ParsePrivacy(current.PrivacyStatus) ?? PrivacyStatus.Private;
            privacy = await AskPrivacyAsync(currentPrivacy, cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldLanguage))
        {
            (language, clearLanguage) = await AskUpdateLanguageAsync(current.DefaultLanguage, cancellationToken).ConfigureAwait(false);
        }

        if (selectedFields.Contains(FieldLocalizations))
        {
            var effectiveDefaultLanguage = clearLanguage ? null : (language ?? current.DefaultLanguage);
            if (string.IsNullOrWhiteSpace(effectiveDefaultLanguage))
            {
                effectiveDefaultLanguage = await AskDefaultLanguageAsync(cancellationToken).ConfigureAwait(false);
                language = effectiveDefaultLanguage;
                clearLanguage = false;
            }

            (localizations, removeLocalizations) = await AskUpdateLocalizationsAsync(current, effectiveDefaultLanguage, guard, cancellationToken).ConfigureAwait(false);
        }

        return new PlaylistUpdateInput
        {
            Title = title,
            Description = description,
            DescriptionFile = descriptionFile,
            ClearDescription = clearDescription,
            Privacy = privacy,
            Language = language,
            ClearLanguage = clearLanguage,
            Localizations = localizations is { Count: > 0 } ? localizations : null,
            RemoveLocalizations = removeLocalizations,
        };
    }

    public async Task<List<string>> PromptVideoIdsAsync(string verb, CancellationToken cancellationToken)
    {
        var videos = new List<string>();
        while (true)
        {
            var promptText = videos.Count == 0
                ? $"Video ID or URL to {verb}:"
                : $"Another video ID or URL to {verb} (empty to continue):";
            var answer = await Console.PromptAsync(
                new TextPrompt<string>(promptText)
                {
                    AllowEmpty = videos.Count > 0,
                    Validator = value =>
                    {
                        var trimmed = value.Trim();
                        if (trimmed.Length == 0 && videos.Count > 0)
                        {
                            return ValidationResult.Success();
                        }

                        return VideoReference.TryParse(trimmed, out _)
                            ? ValidationResult.Success()
                            : ValidationResult.Error("[red]Enter a YouTube video ID or URL.[/]");
                    },
                },
                cancellationToken).ConfigureAwait(false);

            if (string.IsNullOrWhiteSpace(answer))
            {
                break;
            }

            videos.Add(answer.Trim());
        }

        return videos;
    }

    public async Task<(string? VideoId, string? ItemId, int Position)> PromptMoveAsync(
        IReadOnlyList<PlaylistItemDetails> items,
        string? currentVideoId,
        string? currentItemId,
        int? currentPosition,
        CancellationToken cancellationToken)
    {
        var videoId = currentVideoId;
        var itemId = currentItemId;

        if (string.IsNullOrWhiteSpace(videoId) && string.IsNullOrWhiteSpace(itemId))
        {
            var choices = items.Select(item =>
            {
                var label = string.IsNullOrWhiteSpace(item.Title)
                    ? $"#{item.Position}  {item.VideoId} ({item.ItemId})"
                    : $"#{item.Position}  {item.Title} [{item.VideoId}]";
                return (Label: label, Item: item);
            }).ToList();

            var selected = await Console.PromptAsync(
                new SelectionPrompt<string>()
                    .Title("Select the video to move:")
                    .AddChoices(choices.Select(choice => choice.Label)),
                cancellationToken).ConfigureAwait(false);

            var picked = choices.First(choice => choice.Label == selected).Item;
            itemId = picked.ItemId;
        }

        var position = currentPosition ?? await Console.PromptAsync(
            new TextPrompt<int>($"New 1-based position (1 to {items.Count.ToString(CultureInfo.InvariantCulture)}):")
                .Validate(value => value >= 1 && value <= items.Count
                    ? ValidationResult.Success()
                    : ValidationResult.Error($"[red]Enter a position from 1 to {items.Count.ToString(CultureInfo.InvariantCulture)}.[/]")),
            cancellationToken).ConfigureAwait(false);

        return (videoId, itemId, position);
    }

    private void RenderCurrentValues(PlaylistDetails current)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .Title("[bold]Current playlist metadata[/]")
            .AddColumn("Field")
            .AddColumn("Current value");

        table.AddRow("Title", Markup.Escape(current.Title));
        table.AddRow("Playlist ID", Markup.Escape(current.PlaylistId));
        table.AddRow("Privacy", Markup.Escape(current.PrivacyStatus));
        table.AddRow("Description", string.IsNullOrEmpty(current.Description)
            ? "[grey](empty)[/]"
            : $"{current.Description.EnumerateRunes().Count().ToString("N0", CultureInfo.InvariantCulture)} chars");
        table.AddRow("Default language", string.IsNullOrWhiteSpace(current.DefaultLanguage)
            ? "[grey](not set)[/]"
            : Markup.Escape(current.DefaultLanguage));

        var nonDefault = current.Localizations.Values
            .Where(entry => string.IsNullOrWhiteSpace(current.DefaultLanguage)
                || !string.Equals(entry.Language, current.DefaultLanguage, StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => entry.Language, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (nonDefault.Count > 0)
        {
            table.AddRow("Localizations", Markup.Escape(string.Join(", ", nonDefault.Select(entry => entry.Language))));
        }

        Console.Write(table);
    }

    private async Task<PrivacyStatus> AskPrivacyAsync(PrivacyStatus defaultPrivacy, CancellationToken cancellationToken)
    {
        var choices = defaultPrivacy switch
        {
            PrivacyStatus.Unlisted => new[] { UnlistedChoice, PrivateChoice, PublicChoice },
            PrivacyStatus.Public => new[] { PublicChoice, PrivateChoice, UnlistedChoice },
            _ => new[] { PrivateChoice, UnlistedChoice, PublicChoice },
        };

        var choice = await Console.PromptAsync(
            new SelectionPrompt<string>()
                .Title("Privacy:")
                .AddChoices(choices),
            cancellationToken).ConfigureAwait(false);

        return choice switch
        {
            UnlistedChoice => PrivacyStatus.Unlisted,
            PublicChoice => PrivacyStatus.Public,
            _ => PrivacyStatus.Private,
        };
    }

    private async Task<string> AskDefaultLanguageAsync(CancellationToken cancellationToken) =>
        (await Console.PromptAsync(
            new TextPrompt<string>("Default language (BCP-47 code, e.g. ko or en-US):")
                .Validate(value => MetadataValidator.IsValidLanguageCode(value.Trim())
                    ? ValidationResult.Success()
                    : ValidationResult.Error($"[red]'{Markup.Escape(value.Trim())}' isn't a language code such as ko or en-US.[/]")),
            cancellationToken).ConfigureAwait(false)).Trim();

    private async Task<(string? Description, string? DescriptionFile, bool Clear)> AskUpdateDescriptionAsync(
        string? currentDescription,
        InputFileGuard guard,
        CancellationToken cancellationToken)
    {
        const string editInEditor = "Edit in your editor";
        const string fromFile = "Use a .txt or .md file";
        const string clear = "Clear description";
        const string cancel = "Keep current";

        var choice = await Console.PromptAsync(
            new SelectionPrompt<string>()
                .Title("Description:")
                .AddChoices(editInEditor, fromFile, clear, cancel),
            cancellationToken).ConfigureAwait(false);

        if (choice == clear)
        {
            return (null, null, true);
        }

        if (choice == fromFile)
        {
            var path = await AskDescriptionFilePathAsync(guard, cancellationToken).ConfigureAwait(false);
            return (null, path, false);
        }

        if (choice == editInEditor)
        {
            var edited = await environment.DescriptionEditor.EditAsync(currentDescription ?? string.Empty, cancellationToken).ConfigureAwait(false);
            if (edited is null)
            {
                Console.MarkupLine("[yellow]The editor didn't finish; keeping the current description.[/]");
                return (null, null, false);
            }

            if (MetadataValidator.NormalizeText(edited).Length == 0)
            {
                return (null, null, true);
            }

            return (edited, null, false);
        }

        return (null, null, false);
    }

    private async Task<(string? Language, bool Clear)> AskUpdateLanguageAsync(string? currentLanguage, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(currentLanguage))
        {
            const string change = "Set default language";
            const string clear = "Clear default language";
            var action = await Console.PromptAsync(
                new SelectionPrompt<string>()
                    .Title("Default language:")
                    .AddChoices(change, clear),
                cancellationToken).ConfigureAwait(false);
            if (action == clear)
            {
                return (null, true);
            }
        }

        var prompt = new TextPrompt<string>("Default language (BCP-47 code, e.g. ko or en-US):")
            .Validate(value => MetadataValidator.IsValidLanguageCode(value.Trim())
                ? ValidationResult.Success()
                : ValidationResult.Error($"[red]'{Markup.Escape(value.Trim())}' isn't a language code such as ko or en-US.[/]"));
        if (!string.IsNullOrWhiteSpace(currentLanguage))
        {
            prompt.DefaultValue(currentLanguage);
        }

        return ((await Console.PromptAsync(prompt, cancellationToken).ConfigureAwait(false)).Trim(), false);
    }

    private async Task<Dictionary<string, LocalizationMetadata>> AskCreateLocalizationsAsync(
        string defaultLanguage,
        InputFileGuard guard,
        CancellationToken cancellationToken)
    {
        var entries = new Dictionary<string, LocalizationMetadata>(StringComparer.OrdinalIgnoreCase);

        while (true)
        {
            var lang = (await Console.PromptAsync(
                new TextPrompt<string>("Localization language code (empty to finish, e.g. en or ja):")
                {
                    AllowEmpty = true,
                    Validator = value =>
                    {
                        var trimmed = value.Trim();
                        if (trimmed.Length == 0)
                        {
                            return ValidationResult.Success();
                        }

                        if (!MetadataValidator.IsValidLanguageCode(trimmed))
                        {
                            return ValidationResult.Error($"[red]'{Markup.Escape(trimmed)}' isn't a language code such as en or ja.[/]");
                        }

                        if (string.Equals(trimmed, defaultLanguage, StringComparison.OrdinalIgnoreCase))
                        {
                            return ValidationResult.Error($"[red]'{Markup.Escape(trimmed)}' is the default language; enter a different language.[/]");
                        }

                        return ValidationResult.Success();
                    },
                },
                cancellationToken).ConfigureAwait(false)).Trim();

            if (lang.Length == 0)
            {
                break;
            }

            var locTitle = await Console.PromptAsync(
                new TextPrompt<string>($"Localized title ({Markup.Escape(lang)}):") { Validator = ValidateTitle },
                cancellationToken).ConfigureAwait(false);

            var (locDescription, locDescriptionFile, cancelled) = await AskOptionalLocalizedDescriptionAsync(lang, null, guard, cancellationToken).ConfigureAwait(false);
            if (!cancelled)
            {
                entries[lang] = new LocalizationMetadata
                {
                    Title = locTitle,
                    Description = locDescription,
                    DescriptionFile = locDescriptionFile,
                };
            }
        }

        return entries;
    }

    private async Task<(Dictionary<string, LocalizationMetadata> Updates, List<string> Removals)> AskUpdateLocalizationsAsync(
        PlaylistDetails current,
        string defaultLanguage,
        InputFileGuard guard,
        CancellationToken cancellationToken)
    {
        const string addOrEdit = "Add or update a language";
        const string remove = "Remove a language";
        const string done = "Done editing localizations";

        var updates = new Dictionary<string, LocalizationMetadata>(StringComparer.OrdinalIgnoreCase);
        var removals = new List<string>();

        while (true)
        {
            var action = await Console.PromptAsync(
                new SelectionPrompt<string>()
                    .Title("Localizations:")
                    .AddChoices(addOrEdit, remove, done),
                cancellationToken).ConfigureAwait(false);

            if (action == done)
            {
                break;
            }

            if (action == remove)
            {
                var existingLangs = current.Localizations.Keys
                    .Where(lang => !string.Equals(lang, defaultLanguage, StringComparison.OrdinalIgnoreCase)
                        && !removals.Contains(lang, StringComparer.OrdinalIgnoreCase))
                    .OrderBy(lang => lang, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (existingLangs.Count == 0)
                {
                    Console.MarkupLine("[grey]No localizations to remove.[/]");
                    continue;
                }

                var toRemove = await Console.PromptAsync(
                    new SelectionPrompt<string>()
                        .Title("Language to remove:")
                        .AddChoices(existingLangs),
                    cancellationToken).ConfigureAwait(false);
                removals.Add(toRemove);
                updates.Remove(toRemove);
                continue;
            }

            var lang = (await Console.PromptAsync(
                new TextPrompt<string>("Language code (BCP-47, e.g. en or ko):")
                    .Validate(value =>
                    {
                        var trimmed = value.Trim();
                        if (!MetadataValidator.IsValidLanguageCode(trimmed))
                        {
                            return ValidationResult.Error($"[red]'{Markup.Escape(trimmed)}' isn't a language code.[/]");
                        }

                        if (string.Equals(trimmed, defaultLanguage, StringComparison.OrdinalIgnoreCase))
                        {
                            return ValidationResult.Error($"[red]'{Markup.Escape(trimmed)}' matches the default language.[/]");
                        }

                        return ValidationResult.Success();
                    }),
                cancellationToken).ConfigureAwait(false)).Trim();

            current.Localizations.TryGetValue(lang, out var existing);
            var titlePrompt = new TextPrompt<string>($"Localized title ({Markup.Escape(lang)}):") { Validator = ValidateTitle };
            if (existing is not null)
            {
                titlePrompt.DefaultValue(existing.Title);
            }

            var locTitle = await Console.PromptAsync(titlePrompt, cancellationToken).ConfigureAwait(false);
            var (locDescription, locDescriptionFile, cancelled) = await AskOptionalLocalizedDescriptionAsync(lang, existing?.Description, guard, cancellationToken).ConfigureAwait(false);
            if (!cancelled)
            {
                removals.RemoveAll(item => string.Equals(item, lang, StringComparison.OrdinalIgnoreCase));
                updates[lang] = new LocalizationMetadata
                {
                    Title = locTitle,
                    Description = locDescription,
                    DescriptionFile = locDescriptionFile,
                };
            }
        }

        return (updates, removals);
    }

    private async Task<(string? Description, string? DescriptionFile, bool Cancelled)> AskOptionalLocalizedDescriptionAsync(
        string lang,
        string? initialText,
        InputFileGuard guard,
        CancellationToken cancellationToken)
    {
        const string skip = "No description / keep current";
        const string editor = "Write in editor";
        const string file = "Use a .txt or .md file";
        const string cancel = "Cancel this language";

        var choice = await Console.PromptAsync(
            new SelectionPrompt<string>()
                .Title($"Localized description ({Markup.Escape(lang)}):")
                .AddChoices(skip, editor, file, cancel),
            cancellationToken).ConfigureAwait(false);

        if (choice == cancel)
        {
            return (null, null, true);
        }

        if (choice == skip)
        {
            return (null, null, false);
        }

        if (choice == file)
        {
            var path = await AskDescriptionFilePathAsync(guard, cancellationToken).ConfigureAwait(false);
            return path is null ? (null, null, true) : (null, path, false);
        }

        var edited = await environment.DescriptionEditor.EditAsync(initialText ?? string.Empty, cancellationToken).ConfigureAwait(false);
        if (edited is null)
        {
            Console.MarkupLine("[yellow]The editor didn't finish; keeping no description change for this language.[/]");
            return (null, null, false);
        }

        return (edited, null, false);
    }

    private async Task<string?> AskDescriptionFilePathAsync(InputFileGuard guard, CancellationToken cancellationToken)
    {
        var answer = await Console.PromptAsync(
            new TextPrompt<string>("Description file (.txt or .md, empty to cancel):")
            {
                AllowEmpty = true,
                Validator = value =>
                {
                    var trimmed = value.Trim().Trim('"', '\'');
                    if (trimmed.Length == 0)
                    {
                        return ValidationResult.Success();
                    }

                    var resolved = environment.ResolvePath(trimmed);
                    try
                    {
                        using var opened = guard.Open(resolved, InputFileKind.DescriptionText);
                        using var reader = new StreamReader(opened.Stream, new UTF8Encoding(false, true), true);
                        var content = MetadataValidator.NormalizeText(reader.ReadToEnd());
                        if (content.EnumerateRunes().Count() > MetadataLimits.DescriptionMaxCharacters)
                        {
                            return ValidationResult.Error($"[red]Description exceeds {MetadataLimits.DescriptionMaxCharacters:N0} characters.[/]");
                        }

                        if (content.AsSpan().IndexOfAny('<', '>') >= 0)
                        {
                            return ValidationResult.Error("[red]Description can't contain < or >.[/]");
                        }

                        return ValidationResult.Success();
                    }
                    catch (Exception ex) when (ex is InputFileRejectedException or DecoderFallbackException)
                    {
                        return ValidationResult.Error($"[red]{Markup.Escape(ex.Message)}[/]");
                    }
                },
            },
            cancellationToken).ConfigureAwait(false);

        var cleaned = answer.Trim().Trim('"', '\'');
        return cleaned.Length == 0 ? null : environment.ResolvePath(cleaned);
    }

    private static ValidationResult ValidateTitle(string value) =>
        PlaylistValidator.IsValidTitle(value, out var error)
            ? ValidationResult.Success()
            : ValidationResult.Error($"[red]{Markup.Escape(error!)}[/]");
}
