using System.CommandLine;
using Spectre.Console;
using YouTubeUpload.Cli.Interactive;
using YouTubeUpload.Cli.Json;
using YouTubeUpload.Cli.Rendering;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Playlists;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Update;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Cli.Commands;

internal static class PlaylistCommands
{
    public static Command Create(CliEnvironment environment, Option<bool> verbose) =>
        new("playlist", "List, inspect, create, and update YouTube playlists and manage their video items.")
        {
            CreateList(environment, verbose),
            CreateShow(environment, verbose),
            CreateCreate(environment, verbose),
            CreateUpdate(environment, verbose),
            CreateAdd(environment, verbose),
            CreateRemove(environment, verbose),
            CreateMove(environment, verbose),
        };

    private static Command CreateList(CliEnvironment environment, Option<bool> verbose)
    {
        var privacy = CreatePrivacyOption("Filter playlists by privacy: private, unlisted, or public.");
        var limit = new Option<int?>("--limit")
        {
            Description = "Maximum number of playlists to return (must be 1 or greater).",
            HelpName = "count",
        };
        var noInput = CreateReadNoInputOption();
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();
        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("list", "List playlists owned by the signed-in channel.")
        {
            privacy, limit, noInput, json, profile, clientSecret,
        };

        command.SetAction((parseResult, cancellationToken) => RunListAsync(
            environment,
            parseResult.GetValue(privacy),
            parseResult.GetValue(limit),
            parseResult.GetValue(profile),
            parseResult.GetValue(clientSecret),
            parseResult.GetValue(noInput),
            parseResult.GetValue(json),
            parseResult.GetValue(verbose),
            cancellationToken));

        return command;
    }

    private static Command CreateShow(CliEnvironment environment, Option<bool> verbose)
    {
        var playlistId = CreatePlaylistIdOption();
        var items = new Option<bool>("--items")
        {
            Description = "Include the playlist's video items (playlistItems.list, 1 quota unit per page of 50).",
        };
        var limit = new Option<int?>("--limit")
        {
            Description = "Maximum number of video items to fetch when --items is set (must be 1 or greater).",
            HelpName = "count",
        };
        var noInput = CreateReadNoInputOption();
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();
        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("show", "Show metadata, localizations, and optionally video items for a playlist.")
        {
            playlistId, items, limit, noInput, json, profile, clientSecret,
        };

        command.SetAction((parseResult, cancellationToken) => RunShowAsync(
            environment,
            parseResult.GetValue(playlistId),
            parseResult.GetValue(items),
            parseResult.GetValue(limit),
            parseResult.GetValue(profile),
            parseResult.GetValue(clientSecret),
            parseResult.GetValue(noInput),
            parseResult.GetValue(json),
            parseResult.GetValue(verbose),
            cancellationToken));

        return command;
    }

    private static Command CreateCreate(CliEnvironment environment, Option<bool> verbose)
    {
        var meta = CreateMetaOption();
        var title = new Option<string?>("--title", "-t") { Description = "Playlist title: 1 to 150 characters, without <, >, or U+2028." };
        var description = new Option<string?>("--description", "-d") { Description = "Playlist description: at most 5,000 characters, without < or >." };
        var descriptionFile = new Option<string?>("--description-file") { Description = "Read the playlist description from a .txt or .md file.", HelpName = "file" };
        var privacy = CreatePrivacyOption("Playlist privacy: private (default), unlisted, or public.");
        var language = new Option<string?>("--language") { Description = "Default language code of the title and description, such as ko or en-US. Required when localizations are set." };
        var localizedTitles = CreateLocalizedTitlesOption();
        var localizedDescriptions = CreateLocalizedDescriptionsOption();
        var localizedDescriptionFiles = CreateLocalizedDescriptionFilesOption();
        var noInput = new Option<bool>("--no-input") { Description = "Never prompt. Requires --title (or --meta with title), plus --yes to create without --dry-run." };
        var yes = new Option<bool>("--yes", "-y") { Description = "Skip the confirmation prompt." };
        var dryRun = new Option<bool>("--dry-run") { Description = "Validate inputs and show the planned creation without signing in or modifying YouTube." };
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();
        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("create", "Create a new YouTube playlist.")
        {
            meta, title, description, descriptionFile, privacy, language,
            localizedTitles, localizedDescriptions, localizedDescriptionFiles,
            noInput, yes, dryRun, json, profile, clientSecret,
        };

        command.SetAction((parseResult, cancellationToken) => RunCreateAsync(
            environment,
            parseResult.GetValue(meta),
            parseResult.GetValue(title),
            parseResult.GetValue(description),
            parseResult.GetValue(descriptionFile),
            parseResult.GetValue(privacy),
            parseResult.GetValue(language),
            parseResult.GetValue(localizedTitles) ?? [],
            parseResult.GetValue(localizedDescriptions) ?? [],
            parseResult.GetValue(localizedDescriptionFiles) ?? [],
            parseResult.GetValue(profile),
            parseResult.GetValue(clientSecret),
            parseResult.GetValue(noInput),
            parseResult.GetValue(yes),
            parseResult.GetValue(dryRun),
            parseResult.GetValue(json),
            parseResult.GetValue(verbose),
            cancellationToken));

        return command;
    }

    private static Command CreateUpdate(CliEnvironment environment, Option<bool> verbose)
    {
        var playlistId = CreatePlaylistIdOption();
        var meta = CreateMetaOption();
        var title = new Option<string?>("--title", "-t") { Description = "Playlist title: 1 to 150 characters, without <, >, or U+2028." };
        var description = new Option<string?>("--description", "-d") { Description = "Playlist description: at most 5,000 characters, without < or >." };
        var descriptionFile = new Option<string?>("--description-file") { Description = "Read the playlist description from a .txt or .md file.", HelpName = "file" };
        var clearDescription = new Option<bool>("--clear-description") { Description = "Clear the existing playlist description." };
        var privacy = CreatePrivacyOption("Playlist privacy: private, unlisted, or public.");
        var language = new Option<string?>("--language") { Description = "Default language code of the title and description, such as ko or en-US." };
        var clearLanguage = new Option<bool>("--clear-language") { Description = "Clear the default language (allowed only when no localizations remain)." };
        var localizedTitles = CreateLocalizedTitlesOption();
        var localizedDescriptions = CreateLocalizedDescriptionsOption();
        var localizedDescriptionFiles = CreateLocalizedDescriptionFilesOption();
        var removeLocalizations = new Option<string[]>("--remove-localization")
        {
            Description = "Remove a localized title and description by BCP-47 language code; repeatable.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang",
        };
        var noInput = new Option<bool>("--no-input") { Description = "Never prompt. Requires --playlist-id and at least one change (or --meta), plus --yes to apply." };
        var yes = new Option<bool>("--yes", "-y") { Description = "Skip the confirmation prompt." };
        var dryRun = new Option<bool>("--dry-run") { Description = "Read current values from YouTube and show the planned diff without modifying anything." };
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();
        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("update", "Edit title, description, privacy, language, or localizations of an existing playlist.")
        {
            playlistId, meta, title, description, descriptionFile, clearDescription, privacy, language, clearLanguage,
            localizedTitles, localizedDescriptions, localizedDescriptionFiles, removeLocalizations,
            noInput, yes, dryRun, json, profile, clientSecret,
        };

        command.SetAction((parseResult, cancellationToken) => RunUpdateAsync(
            environment,
            parseResult.GetValue(playlistId),
            parseResult.GetValue(meta),
            parseResult.GetValue(title),
            parseResult.GetValue(description),
            parseResult.GetValue(descriptionFile),
            parseResult.GetValue(clearDescription),
            parseResult.GetValue(privacy),
            parseResult.GetValue(language),
            parseResult.GetValue(clearLanguage),
            parseResult.GetValue(localizedTitles) ?? [],
            parseResult.GetValue(localizedDescriptions) ?? [],
            parseResult.GetValue(localizedDescriptionFiles) ?? [],
            parseResult.GetValue(removeLocalizations) ?? [],
            parseResult.GetValue(profile),
            parseResult.GetValue(clientSecret),
            parseResult.GetValue(noInput),
            parseResult.GetValue(yes),
            parseResult.GetValue(dryRun),
            parseResult.GetValue(json),
            parseResult.GetValue(verbose),
            cancellationToken));

        return command;
    }

    private static Command CreateAdd(CliEnvironment environment, Option<bool> verbose)
    {
        var playlistId = CreatePlaylistIdOption();
        var videoIds = new Option<string[]>("--video-id")
        {
            Description = "YouTube video ID or URL to add; repeatable. Videos already in the playlist are skipped unless --allow-duplicates is set.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "id-or-url",
        };
        var position = new Option<int?>("--position")
        {
            Description = "Optional 1-based target position (1 = first video). Requires Manual ordering in YouTube Studio.",
            HelpName = "number",
        };
        var allowDuplicates = new Option<bool>("--allow-duplicates")
        {
            Description = "Add videos even if they are already in the playlist.",
        };
        var noInput = new Option<bool>("--no-input") { Description = "Never prompt. Requires --playlist-id and --video-id, plus --yes to apply." };
        var yes = new Option<bool>("--yes", "-y") { Description = "Skip the confirmation prompt." };
        var dryRun = new Option<bool>("--dry-run") { Description = "Inspect the playlist and preview additions without modifying YouTube." };
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();
        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("add", "Add one or more videos to a playlist.")
        {
            playlistId, videoIds, position, allowDuplicates, noInput, yes, dryRun, json, profile, clientSecret,
        };

        command.SetAction((parseResult, cancellationToken) => RunAddAsync(
            environment,
            parseResult.GetValue(playlistId),
            parseResult.GetValue(videoIds) ?? [],
            parseResult.GetValue(position),
            parseResult.GetValue(allowDuplicates),
            parseResult.GetValue(profile),
            parseResult.GetValue(clientSecret),
            parseResult.GetValue(noInput),
            parseResult.GetValue(yes),
            parseResult.GetValue(dryRun),
            parseResult.GetValue(json),
            parseResult.GetValue(verbose),
            cancellationToken));

        return command;
    }

    private static Command CreateRemove(CliEnvironment environment, Option<bool> verbose)
    {
        var playlistId = CreatePlaylistIdOption();
        var videoIds = new Option<string[]>("--video-id")
        {
            Description = "YouTube video ID or URL to remove from the playlist; repeatable. Removes only the playlist entry, not the video.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "id-or-url",
        };
        var itemIds = new Option<string[]>("--item-id")
        {
            Description = "Specific playlist item ID (from 'playlist show --items') to remove; repeatable.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "item-id",
        };
        var noInput = new Option<bool>("--no-input") { Description = "Never prompt. Requires --playlist-id and --video-id or --item-id, plus --yes to apply." };
        var yes = new Option<bool>("--yes", "-y") { Description = "Skip the confirmation prompt." };
        var dryRun = new Option<bool>("--dry-run") { Description = "Inspect the playlist and preview removals without modifying YouTube." };
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();
        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("remove", "Remove one or more videos from a playlist (does not delete the video or the playlist).")
        {
            playlistId, videoIds, itemIds, noInput, yes, dryRun, json, profile, clientSecret,
        };

        command.SetAction((parseResult, cancellationToken) => RunRemoveAsync(
            environment,
            parseResult.GetValue(playlistId),
            parseResult.GetValue(videoIds) ?? [],
            parseResult.GetValue(itemIds) ?? [],
            parseResult.GetValue(profile),
            parseResult.GetValue(clientSecret),
            parseResult.GetValue(noInput),
            parseResult.GetValue(yes),
            parseResult.GetValue(dryRun),
            parseResult.GetValue(json),
            parseResult.GetValue(verbose),
            cancellationToken));

        return command;
    }

    private static Command CreateMove(CliEnvironment environment, Option<bool> verbose)
    {
        var playlistId = CreatePlaylistIdOption();
        var videoId = new Option<string?>("--video-id")
        {
            Description = "YouTube video ID or URL in the playlist to move. Don't combine with --item-id.",
            HelpName = "id-or-url",
        };
        var itemId = new Option<string?>("--item-id")
        {
            Description = "Specific playlist item ID (from 'playlist show --items') to move. Required if the video appears multiple times.",
            HelpName = "item-id",
        };
        var position = new Option<int?>("--position")
        {
            Description = "Target 1-based position (1 = first video). Requires Manual ordering in YouTube Studio.",
            HelpName = "number",
        };
        var noInput = new Option<bool>("--no-input") { Description = "Never prompt. Requires --playlist-id, --video-id or --item-id, --position, and --yes to apply." };
        var yes = new Option<bool>("--yes", "-y") { Description = "Skip the confirmation prompt." };
        var dryRun = new Option<bool>("--dry-run") { Description = "Inspect the playlist and preview the position change without modifying YouTube." };
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();
        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("move", "Move a video to a new 1-based position in a manually ordered playlist.")
        {
            playlistId, videoId, itemId, position, noInput, yes, dryRun, json, profile, clientSecret,
        };

        command.SetAction((parseResult, cancellationToken) => RunMoveAsync(
            environment,
            parseResult.GetValue(playlistId),
            parseResult.GetValue(videoId),
            parseResult.GetValue(itemId),
            parseResult.GetValue(position),
            parseResult.GetValue(profile),
            parseResult.GetValue(clientSecret),
            parseResult.GetValue(noInput),
            parseResult.GetValue(yes),
            parseResult.GetValue(dryRun),
            parseResult.GetValue(json),
            parseResult.GetValue(verbose),
            cancellationToken));

        return command;
    }

    private static async Task<int> RunListAsync(
        CliEnvironment environment,
        string? rawPrivacy,
        int? limit,
        string? profileOption,
        string? clientSecretOption,
        bool noInput,
        bool isJson,
        bool verbose,
        CancellationToken cancellationToken)
    {
        if (limit is <= 0)
        {
            return WriteInvalidInput(environment, "playlist list", isJson, "--limit must be 1 or greater.");
        }

        var paths = environment.ResolveAppPaths();
        var resolvedProfile = environment.ResolveProfile(paths, profileOption);
        var resolvedSecret = environment.ResolveClientSecret(paths, clientSecretOption, resolvedProfile.Name);
        var interactive = environment.IsInteractive && !noInput && !isJson;
        var privacyFilter = rawPrivacy?.ToLowerInvariant();

        if (verbose)
        {
            (isJson ? environment.ErrorConsole : environment.Console).MarkupLine($"[grey]Profile: {Markup.Escape(resolvedProfile.Name)}[/]");
        }

        var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, resolvedProfile.Name);
        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout, resolvedProfile.Name) : null;
        var client = await connector.ConnectAsync(new HashSet<string>(StringComparer.Ordinal) { YouTubeScopes.ReadOnly }, login, cancellationToken).ConfigureAwait(false);
        var authStatus = await TryGetStatusAsync(connector).ConfigureAwait(false);

        // When filtering client-side by privacy, fetch all pages before applying --limit so matching playlists aren't cut off early.
        var result = await client.ListMyPlaylistsAsync(privacyFilter is null ? limit : null, cancellationToken).ConfigureAwait(false);
        IEnumerable<PlaylistDetails> filtered = result.Items;
        if (privacyFilter is not null)
        {
            filtered = filtered.Where(item => string.Equals(item.PrivacyStatus, privacyFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (limit is { } cap)
        {
            filtered = filtered.Take(cap);
        }

        var playlists = filtered.ToList();
        var readCalls = Enumerable.Range(0, result.ApiCallCount)
            .Select(_ => new UpdateReadCall("playlists.list", PlaylistPlanner.PlaylistListQuota, YouTubeScopes.ReadOnly))
            .ToList();
        var readUnits = readCalls.Sum(call => call.QuotaUnits);

        if (isJson)
        {
            CliJsonWriter.Write(
                environment,
                new PlaylistListJsonResponse(
                    Command: "playlist list",
                    Ok: true,
                    Profile: resolvedProfile.Name,
                    Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                    PrivacyFilter: privacyFilter,
                    Limit: limit,
                    TotalCount: playlists.Count,
                    Playlists: [.. playlists.Select(CliJsonMapper.ToPlaylistSummary)],
                    ReadCalls: CliJsonMapper.ToReadCalls(readCalls),
                    Quota: new UpdateQuotaJson(readUnits, 0, readUnits, CliJsonMapper.DailyQuotaUnits)),
                CliJsonContext.Default.PlaylistListJsonResponse);
            return ExitCodes.Success;
        }

        PlaylistRenderer.RenderList(environment.Console, playlists, authStatus, resolvedProfile.Name, readUnits, privacyFilter);
        return ExitCodes.Success;
    }

    private static async Task<int> RunShowAsync(
        CliEnvironment environment,
        string? rawPlaylistId,
        bool includeItems,
        int? limit,
        string? profileOption,
        string? clientSecretOption,
        bool noInput,
        bool isJson,
        bool verbose,
        CancellationToken cancellationToken)
    {
        if (limit is not null && !includeItems)
        {
            return WriteInvalidInput(environment, "playlist show", isJson, "--limit can only be used together with --items.");
        }

        if (limit is <= 0)
        {
            return WriteInvalidInput(environment, "playlist show", isJson, "--limit must be 1 or greater.");
        }

        var paths = environment.ResolveAppPaths();
        var resolvedProfile = environment.ResolveProfile(paths, profileOption);
        var resolvedSecret = environment.ResolveClientSecret(paths, clientSecretOption, resolvedProfile.Name);
        var interactive = environment.IsInteractive && !noInput && !isJson;

        var (playlistId, targetError) = await ResolvePlaylistIdAsync(environment, "playlist show", rawPlaylistId, interactive, isJson, cancellationToken).ConfigureAwait(false);
        if (targetError is { } exitCode)
        {
            return exitCode;
        }

        if (verbose)
        {
            var diagConsole = isJson ? environment.ErrorConsole : environment.Console;
            diagConsole.MarkupLine($"[grey]Profile: {Markup.Escape(resolvedProfile.Name)}[/]");
            diagConsole.MarkupLine($"[grey]Target playlist ID: {Markup.Escape(playlistId!)}[/]");
        }

        var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, resolvedProfile.Name);
        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout, resolvedProfile.Name) : null;
        var client = await connector.ConnectAsync(new HashSet<string>(StringComparer.Ordinal) { YouTubeScopes.ReadOnly }, login, cancellationToken).ConfigureAwait(false);
        var authStatus = await TryGetStatusAsync(connector).ConfigureAwait(false);

        var playlist = await client.GetPlaylistAsync(playlistId!, cancellationToken).ConfigureAwait(false);
        var readCalls = new List<UpdateReadCall> { new("playlists.list", PlaylistPlanner.PlaylistListQuota, YouTubeScopes.ReadOnly) };

        IReadOnlyList<PlaylistItemDetails>? items = null;
        if (includeItems)
        {
            var itemsResult = await client.ListAllPlaylistItemsAsync(playlist.PlaylistId, limit, cancellationToken).ConfigureAwait(false);
            items = itemsResult.Items;
            for (var i = 0; i < itemsResult.ApiCallCount; i++)
            {
                readCalls.Add(new UpdateReadCall("playlistItems.list", PlaylistPlanner.PlaylistItemListQuota, YouTubeScopes.ReadOnly));
            }
        }

        var readUnits = readCalls.Sum(call => call.QuotaUnits);

        if (isJson)
        {
            CliJsonWriter.Write(
                environment,
                new PlaylistShowJsonResponse(
                    Command: "playlist show",
                    Ok: true,
                    Profile: resolvedProfile.Name,
                    Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                    PlaylistId: playlist.PlaylistId,
                    Url: playlist.Url,
                    ChannelId: playlist.ChannelId,
                    ChannelTitle: playlist.ChannelTitle,
                    Title: playlist.Title,
                    Description: playlist.Description,
                    Privacy: playlist.PrivacyStatus,
                    DefaultLanguage: playlist.DefaultLanguage,
                    ItemCount: playlist.ItemCount,
                    PublishedAt: playlist.PublishedAt,
                    Localizations: CliJsonMapper.ToPlaylistLocalizedDetails(playlist),
                    ItemsIncluded: includeItems,
                    Items: items is null ? null : [.. items.Select(CliJsonMapper.ToPlaylistItem)],
                    ReadCalls: CliJsonMapper.ToReadCalls(readCalls),
                    Quota: new UpdateQuotaJson(readUnits, 0, readUnits, CliJsonMapper.DailyQuotaUnits)),
                CliJsonContext.Default.PlaylistShowJsonResponse);
            return ExitCodes.Success;
        }

        PlaylistRenderer.RenderShow(environment.Console, playlist, items, authStatus, resolvedProfile.Name, readUnits);
        return ExitCodes.Success;
    }

    private static async Task<int> RunCreateAsync(
        CliEnvironment environment,
        string? metaPath,
        string? title,
        string? description,
        string? descriptionFile,
        string? rawPrivacy,
        string? language,
        string[] rawLocalizedTitles,
        string[] rawLocalizedDescriptions,
        string[] rawLocalizedDescriptionFiles,
        string? profileOption,
        string? clientSecretOption,
        bool noInput,
        bool yes,
        bool isDryRun,
        bool isJson,
        bool verbose,
        CancellationToken cancellationToken)
    {
        var console = environment.Console;
        var paths = environment.ResolveAppPaths();
        var resolvedProfile = environment.ResolveProfile(paths, profileOption);
        var resolvedSecret = environment.ResolveClientSecret(paths, clientSecretOption, resolvedProfile.Name);
        var guard = new InputFileGuard(paths, resolvedSecret.Path);
        var interactive = environment.IsInteractive && !noInput && !isJson;

        var (localizations, optionIssues) = ParseLocalizations(
            rawLocalizedTitles,
            rawLocalizedDescriptions,
            rawLocalizedDescriptionFiles,
            environment);

        var fromFile = new PlaylistMetadata();
        if (metaPath is not null)
        {
            var loaded = MetadataLoader.LoadPlaylist(environment.ResolvePath(metaPath), guard);
            if (!loaded.Succeeded)
            {
                var combined = new List<ValidationIssue>([.. optionIssues, .. loaded.Issues]);
                return WriteValidationIssues(environment, "playlist create", isJson, combined);
            }

            fromFile = loaded.Metadata!;
        }

        if (optionIssues.Count > 0)
        {
            return WriteValidationIssues(environment, "playlist create", isJson, optionIssues);
        }

        var fromOptions = new PlaylistMetadata
        {
            Title = title,
            Description = description,
            DescriptionFile = descriptionFile is null ? null : environment.ResolvePath(descriptionFile),
            Privacy = UploadOptionParser.ParsePrivacy(rawPrivacy),
            Language = language,
            Localizations = PlaylistMetadataMerger.FromLocalizationMetadataMap(localizations),
        };

        var merged = PlaylistMetadataMerger.Merge(fromOptions, fromFile);
        var input = new PlaylistCreateInput
        {
            Title = merged.Title,
            Description = merged.Description,
            DescriptionFile = merged.DescriptionFile,
            Privacy = merged.Privacy,
            Language = merged.Language,
            Localizations = PlaylistMetadataMerger.ToLocalizationMetadataMap(merged.Localizations),
        };

        var hasAnyOption = title is not null
            || description is not null
            || descriptionFile is not null
            || rawPrivacy is not null
            || language is not null
            || localizations is { Count: > 0 };

        if (interactive)
        {
            input = await new PlaylistPrompter(environment).PromptCreateAsync(
                input,
                guided: metaPath is null && !hasAnyOption,
                guard,
                cancellationToken).ConfigureAwait(false);
        }

        var validation = new PlaylistValidator(guard).ValidateCreate(input);
        if (validation.HasErrors)
        {
            var hint = !interactive && validation.Issues.Any(issue => issue.Field is "title" or "language" && issue.Message.StartsWith("No ", StringComparison.Ordinal))
                ? "Prompts are off (--no-input, --json, or no interactive terminal), so required values must come from options or --meta."
                : null;
            return WriteValidationIssues(environment, "playlist create", isJson, validation.Issues, hint: hint);
        }

        if (!isJson)
        {
            IssueRenderer.Render(console, validation.Issues);
        }

        if (verbose)
        {
            (isJson ? environment.ErrorConsole : console).MarkupLine($"[grey]Profile: {Markup.Escape(resolvedProfile.Name)}[/]");
        }

        var plan = PlaylistPlanner.PlanCreate(validation.Request!);
        var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, resolvedProfile.Name);
        var authStatus = await TryGetStatusAsync(connector).ConfigureAwait(false);

        if (!isJson)
        {
            PlaylistRenderer.RenderCreateSummary(console, plan, authStatus, resolvedProfile.Name);
        }

        if (isDryRun)
        {
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new PlaylistCreateJsonResponse(
                        Command: "playlist create",
                        Ok: true,
                        DryRun: true,
                        Profile: resolvedProfile.Name,
                        Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                        PlaylistId: null,
                        Url: null,
                        ChannelId: null,
                        ChannelTitle: null,
                        Metadata: CliJsonMapper.ToPlaylistCreateMetadata(plan.Request),
                        Steps: CliJsonMapper.ToPlaylistSteps(plan.Steps),
                        Quota: new UpdateQuotaJson(0, plan.QuotaUnits, plan.QuotaUnits, CliJsonMapper.DailyQuotaUnits),
                        Authorization: CliJsonMapper.ToPlaylistCreateAuth(plan.RequiredScopes, authStatus),
                        Issues: validation.Issues.Count > 0 ? CliJsonMapper.ToIssues(validation.Issues) : null),
                    CliJsonContext.Default.PlaylistCreateJsonResponse);
                return ExitCodes.Success;
            }

            console.MarkupLine("[blue]Dry run:[/] nothing was created.");
            return ExitCodes.Success;
        }

        if (!yes)
        {
            if (!interactive)
            {
                return WriteInvalidInput(
                    environment,
                    "playlist create",
                    isJson,
                    "Refusing to create a playlist without confirmation because prompts are off. Review the summary, then run again with --yes.");
            }

            var channelLabel = authStatus is { SignedIn: true } ? authStatus.Identity?.FormatChannel() : null;
            var confirmPrompt = channelLabel is null
                ? $"Create playlist '{Markup.Escape(plan.Request.Title)}' on profile '{Markup.Escape(resolvedProfile.Name)}'?"
                : $"Create playlist '{Markup.Escape(plan.Request.Title)}' on '{Markup.Escape(resolvedProfile.Name)}' ({Markup.Escape(channelLabel)})?";
            var confirmed = await console.PromptAsync(ConfirmationPrompts.Create(confirmPrompt, defaultValue: false), cancellationToken).ConfigureAwait(false);
            if (!confirmed)
            {
                console.MarkupLine("Aborted. Nothing was created.");
                return ExitCodes.Error;
            }
        }

        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout, resolvedProfile.Name) : null;
        var client = await connector.ConnectAsync(plan.RequiredScopes, login, cancellationToken).ConfigureAwait(false);
        authStatus = await TryGetStatusAsync(connector).ConfigureAwait(false) ?? authStatus;

        PlaylistDetails created;
        CollectingPlaylistObserver? jsonObserver = null;
        if (isJson)
        {
            jsonObserver = new CollectingPlaylistObserver(verbose ? environment.ErrorConsole : null);
            created = await new PlaylistOrchestrator(client, jsonObserver).ExecuteCreateAsync(plan, cancellationToken).ConfigureAwait(false);
        }
        else if (console.Profile.Capabilities.Interactive)
        {
            var live = new LivePlaylistObserver(console);
            var orchestrator = new PlaylistOrchestrator(client, live);
            created = await live.RunAsync(() => orchestrator.ExecuteCreateAsync(plan, cancellationToken)).ConfigureAwait(false);
        }
        else
        {
            created = await new PlaylistOrchestrator(client, new PlainPlaylistObserver(console)).ExecuteCreateAsync(plan, cancellationToken).ConfigureAwait(false);
        }

        if (isJson)
        {
            CliJsonWriter.Write(
                environment,
                new PlaylistCreateJsonResponse(
                    Command: "playlist create",
                    Ok: true,
                    DryRun: false,
                    Profile: resolvedProfile.Name,
                    Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                    PlaylistId: created.PlaylistId,
                    Url: created.Url,
                    ChannelId: created.ChannelId,
                    ChannelTitle: created.ChannelTitle,
                    Metadata: CliJsonMapper.ToPlaylistCreateMetadata(plan.Request),
                    Steps: CliJsonMapper.ToPlaylistSteps(plan.Steps),
                    Quota: new UpdateQuotaJson(0, plan.QuotaUnits, plan.QuotaUnits, CliJsonMapper.DailyQuotaUnits),
                    Authorization: CliJsonMapper.ToPlaylistCreateAuth(plan.RequiredScopes, authStatus),
                    Issues: validation.Issues.Count > 0 ? CliJsonMapper.ToIssues(validation.Issues) : null,
                    Warnings: jsonObserver is { Warnings.Count: > 0 } ? jsonObserver.Warnings : null),
                CliJsonContext.Default.PlaylistCreateJsonResponse);
            return ExitCodes.Success;
        }

        console.MarkupLine($"[green]Done.[/] Created playlist [bold]{Markup.Escape(created.Title)}[/].");
        console.MarkupLine($"Playlist ID: {Markup.Escape(created.PlaylistId)}");
        console.MarkupLine($"URL:         {Markup.Escape(created.Url)}");
        return ExitCodes.Success;
    }

    private static async Task<int> RunUpdateAsync(
        CliEnvironment environment,
        string? rawPlaylistId,
        string? metaPath,
        string? title,
        string? description,
        string? descriptionFile,
        bool clearDescription,
        string? rawPrivacy,
        string? language,
        bool clearLanguage,
        string[] rawLocalizedTitles,
        string[] rawLocalizedDescriptions,
        string[] rawLocalizedDescriptionFiles,
        string[] removeLocalizations,
        string? profileOption,
        string? clientSecretOption,
        bool noInput,
        bool yes,
        bool isDryRun,
        bool isJson,
        bool verbose,
        CancellationToken cancellationToken)
    {
        var console = environment.Console;
        var paths = environment.ResolveAppPaths();
        var resolvedProfile = environment.ResolveProfile(paths, profileOption);
        var resolvedSecret = environment.ResolveClientSecret(paths, clientSecretOption, resolvedProfile.Name);
        var guard = new InputFileGuard(paths, resolvedSecret.Path);
        var interactive = environment.IsInteractive && !noInput && !isJson;

        var (localizations, optionIssues) = ParseLocalizations(
            rawLocalizedTitles,
            rawLocalizedDescriptions,
            rawLocalizedDescriptionFiles,
            environment);

        var fromFile = new PlaylistMetadata();
        if (metaPath is not null)
        {
            var loaded = MetadataLoader.LoadPlaylist(environment.ResolvePath(metaPath), guard);
            if (!loaded.Succeeded)
            {
                var combined = new List<ValidationIssue>([.. optionIssues, .. loaded.Issues]);
                return WriteValidationIssues(environment, "playlist update", isJson, combined);
            }

            fromFile = loaded.Metadata!;
        }

        if (optionIssues.Count > 0)
        {
            return WriteValidationIssues(environment, "playlist update", isJson, optionIssues);
        }

        var (playlistId, targetError) = await ResolvePlaylistIdAsync(environment, "playlist update", rawPlaylistId, interactive, isJson, cancellationToken).ConfigureAwait(false);
        if (targetError is { } exitCode)
        {
            return exitCode;
        }

        if (verbose)
        {
            var diagConsole = isJson ? environment.ErrorConsole : console;
            diagConsole.MarkupLine($"[grey]Profile: {Markup.Escape(resolvedProfile.Name)}[/]");
            diagConsole.MarkupLine($"[grey]Target playlist ID: {Markup.Escape(playlistId!)}[/]");
        }

        var initialInput = new PlaylistUpdateInput
        {
            FromFile = fromFile,
            Title = title,
            Description = description,
            DescriptionFile = descriptionFile is null ? null : environment.ResolvePath(descriptionFile),
            ClearDescription = clearDescription,
            Privacy = UploadOptionParser.ParsePrivacy(rawPrivacy),
            Language = language,
            ClearLanguage = clearLanguage,
            Localizations = localizations,
            RemoveLocalizations = removeLocalizations,
        };

        var validator = new PlaylistValidator(guard);
        var validation = validator.ValidateUpdate(initialInput);
        if (validation.HasErrors)
        {
            return WriteValidationIssues(environment, "playlist update", isJson, validation.Issues, playlistId: playlistId);
        }

        var collectedIssues = new List<ValidationIssue>(validation.Issues);
        if (!isJson)
        {
            IssueRenderer.Render(console, validation.Issues);
        }

        var patch = validation.Patch!;
        if (!patch.HasAnyChange && !interactive)
        {
            return WriteInvalidInput(
                environment,
                "playlist update",
                isJson,
                "No changes were specified. Pass at least one option (such as --title, --description, or --privacy) or --meta <file>.",
                playlistId: playlistId);
        }

        // Phase 1 (Read): minimum youtube.readonly scope.
        var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, resolvedProfile.Name);
        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout, resolvedProfile.Name) : null;
        var connectedScopes = new HashSet<string>(StringComparer.Ordinal) { YouTubeScopes.ReadOnly };
        var client = await connector.ConnectAsync(connectedScopes, login, cancellationToken).ConfigureAwait(false);
        var current = await client.GetPlaylistAsync(playlistId!, cancellationToken).ConfigureAwait(false);
        var authStatus = await TryGetStatusAsync(connector).ConfigureAwait(false);

        var jsonWarnings = new List<string>();
        var channelMismatch = CheckAndReportChannelMismatch(console, authStatus, current, resolvedProfile.Name, isJson, jsonWarnings);

        if (!patch.HasAnyChange)
        {
            var promptedInput = await new PlaylistPrompter(environment).PromptUpdateAsync(current, guard, cancellationToken).ConfigureAwait(false);
            var promptedValidation = validator.ValidateUpdate(promptedInput);
            if (promptedValidation.HasErrors)
            {
                IssueRenderer.Render(environment.ErrorConsole, promptedValidation.Issues);
                return ExitCodes.InvalidInput;
            }

            IssueRenderer.Render(console, promptedValidation.Issues);
            collectedIssues.AddRange(promptedValidation.Issues);
            patch = promptedValidation.Patch!;
            if (!patch.HasAnyChange)
            {
                console.MarkupLine("No fields selected. Nothing was updated.");
                return ExitCodes.Success;
            }
        }

        var planResult = PlaylistPlanner.PlanUpdate(current, patch);
        if (planResult.HasErrors)
        {
            return WriteValidationIssues(environment, "playlist update", isJson, planResult.Issues, playlistId: current.PlaylistId);
        }

        collectedIssues.AddRange(planResult.Issues);
        if (!isJson)
        {
            IssueRenderer.Render(console, planResult.Issues);
        }

        var plan = planResult.Plan!;
        var readCallsJson = CliJsonMapper.ToReadCalls(plan.ReadCalls);
        var changesJson = CliJsonMapper.ToChanges(plan.Changes);
        var quotaJson = new UpdateQuotaJson(plan.ReadQuotaUnits, plan.WriteQuotaUnits, plan.TotalQuotaUnits, CliJsonMapper.DailyQuotaUnits);

        if (plan.IsNoOp)
        {
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new PlaylistUpdateJsonResponse(
                        Command: "playlist update",
                        Ok: true,
                        DryRun: isDryRun,
                        Profile: resolvedProfile.Name,
                        Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                        PlaylistId: current.PlaylistId,
                        Url: current.Url,
                        PlaylistTitle: current.Title,
                        PlaylistChannel: current.ChannelTitle,
                        ChannelMismatch: channelMismatch,
                        IsNoOp: true,
                        AppliedStepCount: isDryRun ? null : 0,
                        Changes: changesJson,
                        Notes: plan.Notes,
                        ReadCalls: readCallsJson,
                        Steps: [],
                        Quota: quotaJson,
                        Authorization: CliJsonMapper.ToPlaylistWriteAuth(plan.WriteRequiredScopes, authStatus),
                        Issues: collectedIssues.Count > 0 ? CliJsonMapper.ToIssues(collectedIssues) : null,
                        Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                    CliJsonContext.Default.PlaylistUpdateJsonResponse);
                return ExitCodes.Success;
            }

            foreach (var note in plan.Notes)
            {
                console.MarkupLine($"[grey]Note: {Markup.Escape(note)}[/]");
            }

            console.MarkupLine("[green]Nothing to change:[/] the playlist already matches the requested settings.");
            return ExitCodes.Success;
        }

        if (!isJson)
        {
            PlaylistRenderer.RenderMutationSummary(
                console,
                "Update playlist summary",
                current,
                plan.Changes,
                plan.Notes,
                plan.ReadCalls,
                plan.Steps,
                plan.ReadQuotaUnits,
                plan.WriteQuotaUnits,
                plan.TotalQuotaUnits,
                plan.WriteRequiredScopes,
                authStatus,
                resolvedProfile.Name);
        }

        if (isDryRun)
        {
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new PlaylistUpdateJsonResponse(
                        Command: "playlist update",
                        Ok: true,
                        DryRun: true,
                        Profile: resolvedProfile.Name,
                        Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                        PlaylistId: current.PlaylistId,
                        Url: current.Url,
                        PlaylistTitle: current.Title,
                        PlaylistChannel: current.ChannelTitle,
                        ChannelMismatch: channelMismatch,
                        IsNoOp: false,
                        Changes: changesJson,
                        Notes: plan.Notes,
                        ReadCalls: readCallsJson,
                        Steps: CliJsonMapper.ToPlaylistSteps(plan.Steps),
                        Quota: quotaJson,
                        Authorization: CliJsonMapper.ToPlaylistWriteAuth(plan.WriteRequiredScopes, authStatus),
                        Issues: collectedIssues.Count > 0 ? CliJsonMapper.ToIssues(collectedIssues) : null,
                        Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                    CliJsonContext.Default.PlaylistUpdateJsonResponse);
                return ExitCodes.Success;
            }

            console.MarkupLine("[blue]Dry run:[/] nothing was updated.");
            return ExitCodes.Success;
        }

        if (!yes)
        {
            if (!interactive)
            {
                return WriteInvalidInput(
                    environment,
                    "playlist update",
                    isJson,
                    "Refusing to update without confirmation because prompts are off. Review the summary, then run again with --yes.",
                    playlistId: current.PlaylistId);
            }

            if (!await ConfirmPlaylistMutationAsync(console, "Update", current.PlaylistId, resolvedProfile.Name, authStatus, cancellationToken).ConfigureAwait(false))
            {
                console.MarkupLine("Aborted. Nothing was updated.");
                return ExitCodes.Error;
            }
        }

        // Phase 2 (Write): escalate to youtube.force-ssl.
        if (plan.WriteRequiredScopes.Any(scope => !YouTubeScopes.Satisfies(connectedScopes, scope)))
        {
            client = await connector.ConnectAsync(plan.WriteRequiredScopes, login, cancellationToken).ConfigureAwait(false);
        }

        PlaylistDetails updated;
        CollectingPlaylistObserver? jsonObserver = null;
        if (isJson)
        {
            jsonObserver = new CollectingPlaylistObserver(verbose ? environment.ErrorConsole : null);
            updated = await new PlaylistOrchestrator(client, jsonObserver).ExecuteUpdateAsync(plan, cancellationToken).ConfigureAwait(false);
            jsonWarnings.AddRange(jsonObserver.Warnings);
        }
        else if (console.Profile.Capabilities.Interactive)
        {
            var live = new LivePlaylistObserver(console);
            var orchestrator = new PlaylistOrchestrator(client, live);
            updated = await live.RunAsync(() => orchestrator.ExecuteUpdateAsync(plan, cancellationToken)).ConfigureAwait(false);
        }
        else
        {
            updated = await new PlaylistOrchestrator(client, new PlainPlaylistObserver(console)).ExecuteUpdateAsync(plan, cancellationToken).ConfigureAwait(false);
        }

        if (isJson)
        {
            CliJsonWriter.Write(
                environment,
                new PlaylistUpdateJsonResponse(
                    Command: "playlist update",
                    Ok: true,
                    DryRun: false,
                    Profile: resolvedProfile.Name,
                    Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                    PlaylistId: updated.PlaylistId,
                    Url: updated.Url,
                    PlaylistTitle: updated.Title,
                    PlaylistChannel: updated.ChannelTitle ?? current.ChannelTitle,
                    ChannelMismatch: channelMismatch,
                    IsNoOp: false,
                    AppliedStepCount: plan.Steps.Count,
                    Changes: changesJson,
                    Notes: plan.Notes,
                    ReadCalls: readCallsJson,
                    Steps: CliJsonMapper.ToPlaylistSteps(plan.Steps),
                    Quota: quotaJson,
                    Authorization: CliJsonMapper.ToPlaylistWriteAuth(plan.WriteRequiredScopes, authStatus),
                    Issues: collectedIssues.Count > 0 ? CliJsonMapper.ToIssues(collectedIssues) : null,
                    Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                CliJsonContext.Default.PlaylistUpdateJsonResponse);
            return ExitCodes.Success;
        }

        console.MarkupLine($"[green]Done.[/] Updated playlist [bold]{Markup.Escape(updated.Title)}[/].");
        console.MarkupLine($"URL: {Markup.Escape(updated.Url)}");
        return ExitCodes.Success;
    }

    private static async Task<int> RunAddAsync(
        CliEnvironment environment,
        string? rawPlaylistId,
        string[] rawVideos,
        int? position,
        bool allowDuplicates,
        string? profileOption,
        string? clientSecretOption,
        bool noInput,
        bool yes,
        bool isDryRun,
        bool isJson,
        bool verbose,
        CancellationToken cancellationToken)
    {
        var paths = environment.ResolveAppPaths();
        var resolvedProfile = environment.ResolveProfile(paths, profileOption);
        var resolvedSecret = environment.ResolveClientSecret(paths, clientSecretOption, resolvedProfile.Name);
        var guard = new InputFileGuard(paths, resolvedSecret.Path);
        var interactive = environment.IsInteractive && !noInput && !isJson;

        var (playlistId, targetError) = await ResolvePlaylistIdAsync(environment, "playlist add", rawPlaylistId, interactive, isJson, cancellationToken).ConfigureAwait(false);
        if (targetError is { } exitCode)
        {
            return exitCode;
        }

        IReadOnlyList<string> videos = rawVideos;
        if (videos.Count == 0 && interactive)
        {
            videos = await new PlaylistPrompter(environment).PromptVideoIdsAsync("add", cancellationToken).ConfigureAwait(false);
        }

        var validation = new PlaylistValidator(guard).ValidateAddItems(new PlaylistAddItemsInput
        {
            Videos = videos,
            Position = position,
            AllowDuplicates = allowDuplicates,
        });
        if (validation.HasErrors)
        {
            return WriteValidationIssues(environment, "playlist add", isJson, validation.Issues, playlistId: playlistId);
        }

        var collectedIssues = new List<ValidationIssue>(validation.Issues);
        if (!isJson)
        {
            IssueRenderer.Render(environment.Console, validation.Issues);
        }

        var request = validation.Request!;
        var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, resolvedProfile.Name);
        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout, resolvedProfile.Name) : null;
        var connectedScopes = new HashSet<string>(StringComparer.Ordinal) { YouTubeScopes.ReadOnly };
        var client = await connector.ConnectAsync(connectedScopes, login, cancellationToken).ConfigureAwait(false);
        var current = await client.GetPlaylistAsync(playlistId!, cancellationToken).ConfigureAwait(false);
        var authStatus = await TryGetStatusAsync(connector).ConfigureAwait(false);

        Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>? existingByVideo = null;
        var itemListCalls = 0;
        if (!request.AllowDuplicates)
        {
            existingByVideo = new Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>(StringComparer.Ordinal);
            foreach (var videoId in request.VideoIds.Distinct(StringComparer.Ordinal))
            {
                existingByVideo[videoId] = await client.ListPlaylistItemsAsync(current.PlaylistId, videoId, cancellationToken).ConfigureAwait(false);
                itemListCalls++;
            }
        }

        var planResult = PlaylistPlanner.PlanAddItems(current, request, existingByVideo, itemListCalls);
        return await ExecuteItemsMutationAsync(
            environment,
            "playlist add",
            "Add videos to playlist summary",
            "Add videos to",
            planResult,
            collectedIssues,
            connector,
            client,
            connectedScopes,
            authStatus,
            login,
            resolvedProfile.Name,
            interactive,
            yes,
            isDryRun,
            isJson,
            verbose,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> RunRemoveAsync(
        CliEnvironment environment,
        string? rawPlaylistId,
        string[] rawVideos,
        string[] rawItemIds,
        string? profileOption,
        string? clientSecretOption,
        bool noInput,
        bool yes,
        bool isDryRun,
        bool isJson,
        bool verbose,
        CancellationToken cancellationToken)
    {
        var paths = environment.ResolveAppPaths();
        var resolvedProfile = environment.ResolveProfile(paths, profileOption);
        var resolvedSecret = environment.ResolveClientSecret(paths, clientSecretOption, resolvedProfile.Name);
        var guard = new InputFileGuard(paths, resolvedSecret.Path);
        var interactive = environment.IsInteractive && !noInput && !isJson;

        var (playlistId, targetError) = await ResolvePlaylistIdAsync(environment, "playlist remove", rawPlaylistId, interactive, isJson, cancellationToken).ConfigureAwait(false);
        if (targetError is { } exitCode)
        {
            return exitCode;
        }

        IReadOnlyList<string> videos = rawVideos;
        if (videos.Count == 0 && rawItemIds.Length == 0 && interactive)
        {
            videos = await new PlaylistPrompter(environment).PromptVideoIdsAsync("remove", cancellationToken).ConfigureAwait(false);
        }

        var validation = new PlaylistValidator(guard).ValidateRemoveItems(new PlaylistRemoveItemsInput
        {
            Videos = videos,
            ItemIds = rawItemIds,
        });
        if (validation.HasErrors)
        {
            return WriteValidationIssues(environment, "playlist remove", isJson, validation.Issues, playlistId: playlistId);
        }

        var collectedIssues = new List<ValidationIssue>(validation.Issues);
        if (!isJson)
        {
            IssueRenderer.Render(environment.Console, validation.Issues);
        }

        var request = validation.Request!;
        var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, resolvedProfile.Name);
        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout, resolvedProfile.Name) : null;
        var connectedScopes = new HashSet<string>(StringComparer.Ordinal) { YouTubeScopes.ReadOnly };
        var client = await connector.ConnectAsync(connectedScopes, login, cancellationToken).ConfigureAwait(false);
        var current = await client.GetPlaylistAsync(playlistId!, cancellationToken).ConfigureAwait(false);
        var authStatus = await TryGetStatusAsync(connector).ConfigureAwait(false);

        var existingByVideo = new Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>(StringComparer.Ordinal);
        var itemListCalls = 0;
        foreach (var videoId in request.VideoIds)
        {
            existingByVideo[videoId] = await client.ListPlaylistItemsAsync(current.PlaylistId, videoId, cancellationToken).ConfigureAwait(false);
            itemListCalls++;
        }

        IReadOnlyList<PlaylistItemDetails> fetchedByItemId = [];
        if (request.ItemIds.Count > 0)
        {
            var fetched = await client.GetPlaylistItemsByIdAsync(request.ItemIds, cancellationToken).ConfigureAwait(false);
            fetchedByItemId = fetched.Items;
            itemListCalls += fetched.ApiCallCount;
        }

        var planResult = PlaylistPlanner.PlanRemoveItems(current, request, existingByVideo, fetchedByItemId, itemListCalls);
        return await ExecuteItemsMutationAsync(
            environment,
            "playlist remove",
            "Remove videos from playlist summary",
            "Remove videos from",
            planResult,
            collectedIssues,
            connector,
            client,
            connectedScopes,
            authStatus,
            login,
            resolvedProfile.Name,
            interactive,
            yes,
            isDryRun,
            isJson,
            verbose,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> RunMoveAsync(
        CliEnvironment environment,
        string? rawPlaylistId,
        string? rawVideoId,
        string? rawItemId,
        int? position,
        string? profileOption,
        string? clientSecretOption,
        bool noInput,
        bool yes,
        bool isDryRun,
        bool isJson,
        bool verbose,
        CancellationToken cancellationToken)
    {
        var paths = environment.ResolveAppPaths();
        var resolvedProfile = environment.ResolveProfile(paths, profileOption);
        var resolvedSecret = environment.ResolveClientSecret(paths, clientSecretOption, resolvedProfile.Name);
        var guard = new InputFileGuard(paths, resolvedSecret.Path);
        var interactive = environment.IsInteractive && !noInput && !isJson;

        var (playlistId, targetError) = await ResolvePlaylistIdAsync(environment, "playlist move", rawPlaylistId, interactive, isJson, cancellationToken).ConfigureAwait(false);
        if (targetError is { } exitCode)
        {
            return exitCode;
        }

        var validator = new PlaylistValidator(guard);
        PlaylistMoveItemRequest? request = null;
        var collectedIssues = new List<ValidationIssue>();

        var needsInteractiveMovePrompt = interactive
            && ((string.IsNullOrWhiteSpace(rawVideoId) && string.IsNullOrWhiteSpace(rawItemId)) || position is null);
        if (!needsInteractiveMovePrompt)
        {
            var validation = validator.ValidateMoveItem(new PlaylistMoveItemInput
            {
                Video = rawVideoId,
                ItemId = rawItemId,
                Position = position,
            });
            if (validation.HasErrors)
            {
                return WriteValidationIssues(environment, "playlist move", isJson, validation.Issues, playlistId: playlistId);
            }

            collectedIssues.AddRange(validation.Issues);
            request = validation.Request!;
        }

        var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, resolvedProfile.Name);
        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout, resolvedProfile.Name) : null;
        var connectedScopes = new HashSet<string>(StringComparer.Ordinal) { YouTubeScopes.ReadOnly };
        var client = await connector.ConnectAsync(connectedScopes, login, cancellationToken).ConfigureAwait(false);
        var current = await client.GetPlaylistAsync(playlistId!, cancellationToken).ConfigureAwait(false);
        var authStatus = await TryGetStatusAsync(connector).ConfigureAwait(false);

        var itemsResult = await client.ListAllPlaylistItemsAsync(current.PlaylistId, maxItems: null, cancellationToken).ConfigureAwait(false);

        if (request is null)
        {
            if (itemsResult.Items.Count == 0)
            {
                environment.ErrorConsole.MarkupLine("[red]error:[/] This playlist has no videos to move.");
                return ExitCodes.InvalidInput;
            }

            var (pickedVideo, pickedItem, pickedPosition) = await new PlaylistPrompter(environment).PromptMoveAsync(
                itemsResult.Items,
                rawVideoId,
                rawItemId,
                position,
                cancellationToken).ConfigureAwait(false);

            var promptedValidation = validator.ValidateMoveItem(new PlaylistMoveItemInput
            {
                Video = pickedVideo,
                ItemId = pickedItem,
                Position = pickedPosition,
            });
            if (promptedValidation.HasErrors)
            {
                IssueRenderer.Render(environment.ErrorConsole, promptedValidation.Issues);
                return ExitCodes.InvalidInput;
            }

            collectedIssues.AddRange(promptedValidation.Issues);
            request = promptedValidation.Request!;
        }

        var planResult = PlaylistPlanner.PlanMoveItem(current, request, itemsResult.Items, itemsResult.ApiCallCount);
        return await ExecuteItemsMutationAsync(
            environment,
            "playlist move",
            "Move video in playlist summary",
            "Reorder",
            planResult,
            collectedIssues,
            connector,
            client,
            connectedScopes,
            authStatus,
            login,
            resolvedProfile.Name,
            interactive,
            yes,
            isDryRun,
            isJson,
            verbose,
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task<int> ExecuteItemsMutationAsync(
        CliEnvironment environment,
        string commandName,
        string summaryTitle,
        string confirmVerb,
        PlaylistItemsPlanResult planResult,
        List<ValidationIssue> collectedIssues,
        IYouTubeConnector connector,
        IYouTubeClient client,
        HashSet<string> connectedScopes,
        AuthStatus? authStatus,
        LoginInteraction? login,
        string profileName,
        bool interactive,
        bool yes,
        bool isDryRun,
        bool isJson,
        bool verbose,
        CancellationToken cancellationToken)
    {
        var console = environment.Console;
        if (planResult.HasErrors)
        {
            return WriteValidationIssues(environment, commandName, isJson, planResult.Issues, playlistId: planResult.Plan?.Current.PlaylistId);
        }

        collectedIssues.AddRange(planResult.Issues);
        if (!isJson)
        {
            IssueRenderer.Render(console, planResult.Issues);
        }

        var plan = planResult.Plan!;
        var current = plan.Current;
        var jsonWarnings = new List<string>();
        var channelMismatch = CheckAndReportChannelMismatch(console, authStatus, current, profileName, isJson, jsonWarnings);

        var readCallsJson = CliJsonMapper.ToReadCalls(plan.ReadCalls);
        var changesJson = CliJsonMapper.ToChanges(plan.Changes);
        var quotaJson = new UpdateQuotaJson(plan.ReadQuotaUnits, plan.WriteQuotaUnits, plan.TotalQuotaUnits, CliJsonMapper.DailyQuotaUnits);

        if (plan.IsNoOp)
        {
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new PlaylistItemsMutationJsonResponse(
                        Command: commandName,
                        Ok: true,
                        DryRun: isDryRun,
                        Profile: profileName,
                        Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                        PlaylistId: current.PlaylistId,
                        Url: current.Url,
                        PlaylistTitle: current.Title,
                        PlaylistChannel: current.ChannelTitle,
                        ChannelMismatch: channelMismatch,
                        IsNoOp: true,
                        AppliedStepCount: isDryRun ? null : 0,
                        Changes: changesJson,
                        Notes: plan.Notes,
                        ReadCalls: readCallsJson,
                        Steps: [],
                        Quota: quotaJson,
                        Authorization: CliJsonMapper.ToPlaylistWriteAuth(plan.WriteRequiredScopes, authStatus),
                        Issues: collectedIssues.Count > 0 ? CliJsonMapper.ToIssues(collectedIssues) : null,
                        Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                    CliJsonContext.Default.PlaylistItemsMutationJsonResponse);
                return ExitCodes.Success;
            }

            foreach (var note in plan.Notes)
            {
                console.MarkupLine($"[grey]Note: {Markup.Escape(note)}[/]");
            }

            console.MarkupLine("[green]Nothing to change:[/] the playlist already matches the requested items.");
            return ExitCodes.Success;
        }

        if (!isJson)
        {
            PlaylistRenderer.RenderMutationSummary(
                console,
                summaryTitle,
                current,
                plan.Changes,
                plan.Notes,
                plan.ReadCalls,
                plan.Steps,
                plan.ReadQuotaUnits,
                plan.WriteQuotaUnits,
                plan.TotalQuotaUnits,
                plan.WriteRequiredScopes,
                authStatus,
                profileName);
        }

        if (isDryRun)
        {
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new PlaylistItemsMutationJsonResponse(
                        Command: commandName,
                        Ok: true,
                        DryRun: true,
                        Profile: profileName,
                        Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                        PlaylistId: current.PlaylistId,
                        Url: current.Url,
                        PlaylistTitle: current.Title,
                        PlaylistChannel: current.ChannelTitle,
                        ChannelMismatch: channelMismatch,
                        IsNoOp: false,
                        Changes: changesJson,
                        Notes: plan.Notes,
                        ReadCalls: readCallsJson,
                        Steps: CliJsonMapper.ToPlaylistSteps(plan.Steps),
                        Quota: quotaJson,
                        Authorization: CliJsonMapper.ToPlaylistWriteAuth(plan.WriteRequiredScopes, authStatus),
                        Issues: collectedIssues.Count > 0 ? CliJsonMapper.ToIssues(collectedIssues) : null,
                        Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                    CliJsonContext.Default.PlaylistItemsMutationJsonResponse);
                return ExitCodes.Success;
            }

            console.MarkupLine("[blue]Dry run:[/] nothing was changed.");
            return ExitCodes.Success;
        }

        if (!yes)
        {
            if (!interactive)
            {
                return WriteInvalidInput(
                    environment,
                    commandName,
                    isJson,
                    "Refusing to modify the playlist without confirmation because prompts are off. Review the summary, then run again with --yes.",
                    playlistId: current.PlaylistId);
            }

            if (!await ConfirmPlaylistMutationAsync(console, confirmVerb, current.PlaylistId, profileName, authStatus, cancellationToken).ConfigureAwait(false))
            {
                console.MarkupLine("Aborted. Nothing was changed.");
                return ExitCodes.Error;
            }
        }

        if (plan.WriteRequiredScopes.Any(scope => !YouTubeScopes.Satisfies(connectedScopes, scope)))
        {
            client = await connector.ConnectAsync(plan.WriteRequiredScopes, login, cancellationToken).ConfigureAwait(false);
        }

        PlaylistItemsExecutionResult result;
        CollectingPlaylistObserver? jsonObserver = null;
        try
        {
            if (isJson)
            {
                jsonObserver = new CollectingPlaylistObserver(verbose ? environment.ErrorConsole : null);
                result = await new PlaylistOrchestrator(client, jsonObserver).ExecuteItemsAsync(plan, cancellationToken).ConfigureAwait(false);
                jsonWarnings.AddRange(jsonObserver.Warnings);
            }
            else if (console.Profile.Capabilities.Interactive)
            {
                var live = new LivePlaylistObserver(console);
                var orchestrator = new PlaylistOrchestrator(client, live);
                result = await live.RunAsync(() => orchestrator.ExecuteItemsAsync(plan, cancellationToken)).ConfigureAwait(false);
            }
            else
            {
                result = await new PlaylistOrchestrator(client, new PlainPlaylistObserver(console)).ExecuteItemsAsync(plan, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            (isJson ? environment.ErrorConsole : console).MarkupLine("[grey]Stopped. Earlier steps may have already been applied on YouTube.[/]");
            throw;
        }

        if (isJson)
        {
            CliJsonWriter.Write(
                environment,
                new PlaylistItemsMutationJsonResponse(
                    Command: commandName,
                    Ok: true,
                    DryRun: false,
                    Profile: profileName,
                    Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                    PlaylistId: result.PlaylistId,
                    Url: result.Url,
                    PlaylistTitle: current.Title,
                    PlaylistChannel: current.ChannelTitle,
                    ChannelMismatch: channelMismatch,
                    IsNoOp: false,
                    AppliedStepCount: result.AppliedStepCount,
                    Changes: changesJson,
                    Notes: plan.Notes,
                    ReadCalls: readCallsJson,
                    Steps: CliJsonMapper.ToPlaylistSteps(plan.Steps),
                    Quota: quotaJson,
                    Authorization: CliJsonMapper.ToPlaylistWriteAuth(plan.WriteRequiredScopes, authStatus),
                    Issues: collectedIssues.Count > 0 ? CliJsonMapper.ToIssues(collectedIssues) : null,
                    Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                CliJsonContext.Default.PlaylistItemsMutationJsonResponse);
            return ExitCodes.Success;
        }

        console.MarkupLine($"[green]Done.[/] Applied {result.AppliedStepCount} step{(result.AppliedStepCount == 1 ? string.Empty : "s")}.");
        console.MarkupLine($"URL: {Markup.Escape(result.Url)}");
        return ExitCodes.Success;
    }

    private static async Task<(string? PlaylistId, int? ErrorExitCode)> ResolvePlaylistIdAsync(
        CliEnvironment environment,
        string commandName,
        string? rawPlaylistId,
        bool interactive,
        bool isJson,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(rawPlaylistId))
        {
            if (PlaylistReference.TryParse(rawPlaylistId, out var parsed))
            {
                return (parsed, null);
            }

            var message = $"'{rawPlaylistId}' isn't a YouTube playlist ID or URL (such as youtube.com/playlist?list=<id> or studio.youtube.com/playlist/<id>/videos).";
            return (null, WriteInvalidInput(environment, commandName, isJson, message));
        }

        if (interactive)
        {
            var prompted = await new PlaylistPrompter(environment).PromptPlaylistIdAsync(cancellationToken).ConfigureAwait(false);
            return (prompted, null);
        }

        return (null, WriteInvalidInput(environment, commandName, isJson, "Specify the playlist with --playlist-id <id or URL>."));
    }

    private static bool CheckAndReportChannelMismatch(
        IAnsiConsole console,
        AuthStatus? authStatus,
        PlaylistDetails current,
        string profileName,
        bool isJson,
        List<string> jsonWarnings)
    {
        var mismatch = !string.IsNullOrWhiteSpace(authStatus?.Identity?.ChannelId)
            && !string.IsNullOrWhiteSpace(current.ChannelId)
            && !string.Equals(authStatus.Identity.ChannelId, current.ChannelId, StringComparison.Ordinal);

        if (mismatch)
        {
            var warning =
                $"This playlist belongs to channel '{current.ChannelTitle ?? current.ChannelId}', " +
                $"but profile '{profileName}' is signed into a different channel. Modifying it may fail with 403.";
            if (isJson)
            {
                jsonWarnings.Add(warning);
            }
            else
            {
                console.MarkupLine(
                    $"[yellow]warning:[/] This playlist belongs to channel '[bold]{Markup.Escape(current.ChannelTitle ?? current.ChannelId!)}[/]', " +
                    $"but profile '[bold]{Markup.Escape(profileName)}[/]' is signed into a different channel. Modifying it may fail with 403.");
            }
        }

        return mismatch;
    }

    private static async Task<bool> ConfirmPlaylistMutationAsync(
        IAnsiConsole console,
        string verb,
        string playlistId,
        string profileName,
        AuthStatus? authStatus,
        CancellationToken cancellationToken)
    {
        var channelLabel = authStatus is { SignedIn: true } ? authStatus.Identity?.FormatChannel() : null;
        var prompt = channelLabel is null
            ? $"{verb} playlist '{Markup.Escape(playlistId)}' on profile '{Markup.Escape(profileName)}'?"
            : $"{verb} playlist '{Markup.Escape(playlistId)}' on '{Markup.Escape(profileName)}' ({Markup.Escape(channelLabel)})?";
        return await console.PromptAsync(ConfirmationPrompts.Create(prompt, defaultValue: false), cancellationToken).ConfigureAwait(false);
    }

    private static (Dictionary<string, LocalizationMetadata>? Localizations, List<ValidationIssue> Issues) ParseLocalizations(
        string[] rawTitles,
        string[] rawDescriptions,
        string[] rawDescriptionFiles,
        CliEnvironment environment)
    {
        var issues = new List<ValidationIssue>();
        if (rawTitles.Length == 0 && rawDescriptions.Length == 0 && rawDescriptionFiles.Length == 0)
        {
            return (null, issues);
        }

        var map = new Dictionary<string, LocalizationMetadata>(StringComparer.OrdinalIgnoreCase);

        foreach (var raw in rawTitles)
        {
            if (!UploadOptionParser.TryParseLocalizedText(raw, "en=\"My playlist\"", out var lang, out var text, out var error))
            {
                issues.Add(ValidationIssue.Error("--localized-title", error));
                continue;
            }

            if (map.TryGetValue(lang, out var existing))
            {
                if (existing.Title is not null)
                {
                    issues.Add(ValidationIssue.Error($"localizations.{lang}.title", $"More than one --localized-title was given for '{lang}'."));
                    continue;
                }

                map[lang] = existing with { Title = text };
            }
            else
            {
                map[lang] = new LocalizationMetadata { Title = text };
            }
        }

        foreach (var raw in rawDescriptions)
        {
            if (!UploadOptionParser.TryParseLocalizedText(raw, "en=\"Playlist description\"", out var lang, out var text, out var error))
            {
                issues.Add(ValidationIssue.Error("--localized-description", error));
                continue;
            }

            if (map.TryGetValue(lang, out var existing))
            {
                if (existing.Description is not null)
                {
                    issues.Add(ValidationIssue.Error($"localizations.{lang}.description", $"More than one --localized-description was given for '{lang}'."));
                    continue;
                }

                map[lang] = existing with { Description = text };
            }
            else
            {
                map[lang] = new LocalizationMetadata { Description = text };
            }
        }

        foreach (var raw in rawDescriptionFiles)
        {
            if (!UploadOptionParser.TryParseLocalizedFile(raw, environment.CurrentDirectory, out var lang, out var path, out var error))
            {
                issues.Add(ValidationIssue.Error("--localized-description-file", error));
                continue;
            }

            if (map.TryGetValue(lang, out var existing))
            {
                if (existing.DescriptionFile is not null)
                {
                    issues.Add(ValidationIssue.Error($"localizations.{lang}.descriptionFile", $"More than one --localized-description-file was given for '{lang}'."));
                    continue;
                }

                map[lang] = existing with { DescriptionFile = path };
            }
            else
            {
                map[lang] = new LocalizationMetadata { DescriptionFile = path };
            }
        }

        return (map.Count > 0 ? map : null, issues);
    }

    private static int WriteInvalidInput(
        CliEnvironment environment,
        string command,
        bool isJson,
        string message,
        string? playlistId = null)
    {
        if (isJson)
        {
            return CliJsonWriter.WriteError(environment, command, ExitCodes.InvalidInput, message, playlistId: playlistId);
        }

        environment.ErrorConsole.MarkupLine($"[red]error:[/] {Markup.Escape(message)}");
        return ExitCodes.InvalidInput;
    }

    private static int WriteValidationIssues(
        CliEnvironment environment,
        string command,
        bool isJson,
        IReadOnlyList<ValidationIssue> issues,
        string? hint = null,
        string? playlistId = null)
    {
        if (isJson)
        {
            var firstError = issues.FirstOrDefault(issue => issue.Severity == IssueSeverity.Error) ?? issues[0];
            return CliJsonWriter.WriteError(environment, command, ExitCodes.InvalidInput, firstError.Message, hint: hint, issues: issues, playlistId: playlistId);
        }

        IssueRenderer.Render(environment.ErrorConsole, issues);
        if (hint is not null)
        {
            environment.ErrorConsole.MarkupLine($"[grey]{Markup.Escape(hint)}[/]");
        }

        return ExitCodes.InvalidInput;
    }

    private static async Task<AuthStatus?> TryGetStatusAsync(IYouTubeConnector connector)
    {
        try
        {
            return await connector.GetStatusAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is CredentialStoreException or ClientSecretsException)
        {
            return null;
        }
    }

    private static Option<string?> CreateMetaOption() => new("--meta", "-m")
    {
        Description = $"JSON playlist metadata file ({AppInfo.PlaylistSchemaFileName}). Relative paths resolve against its folder. Options override its values.",
        HelpName = "file",
    };

    private static Option<string?> CreatePlaylistIdOption() => new("--playlist-id")
    {
        Description = "YouTube playlist ID or URL (youtube.com/playlist?list=<id> or studio.youtube.com/playlist/<id>/videos).",
        HelpName = "id-or-url",
    };

    private static Option<string?> CreatePrivacyOption(string description)
    {
        var option = new Option<string?>("--privacy")
        {
            Description = description,
        };
        option.AcceptOnlyFromAmong("private", "unlisted", "public");
        return option;
    }

    private static Option<bool> CreateReadNoInputOption() => new("--no-input")
    {
        Description = "Never prompt or open a browser for sign-in.",
    };

    private static Option<string[]> CreateLocalizedTitlesOption() => new("--localized-title")
    {
        Description = "Localized playlist title as lang=title (1 to 150 characters); repeatable.",
        Arity = ArgumentArity.OneOrMore,
        AllowMultipleArgumentsPerToken = true,
        HelpName = "lang=title",
    };

    private static Option<string[]> CreateLocalizedDescriptionsOption() => new("--localized-description")
    {
        Description = "Localized playlist description as lang=text (at most 5,000 characters); repeatable.",
        Arity = ArgumentArity.OneOrMore,
        AllowMultipleArgumentsPerToken = true,
        HelpName = "lang=text",
    };

    private static Option<string[]> CreateLocalizedDescriptionFilesOption() => new("--localized-description-file")
    {
        Description = "Read a localized playlist description from a .txt or .md file as lang=file; repeatable.",
        Arity = ArgumentArity.OneOrMore,
        AllowMultipleArgumentsPerToken = true,
        HelpName = "lang=file",
    };
}
