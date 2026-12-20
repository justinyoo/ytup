using System.CommandLine;
using Spectre.Console;
using YouTubeUpload.Cli.Interactive;
using YouTubeUpload.Cli.Json;
using YouTubeUpload.Cli.Rendering;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Update;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Cli.Commands;

internal static class UpdateCommand
{
    public static Command Create(CliEnvironment environment, Option<bool> verbose)
    {
        var options = new UpdateOptions();
        var command = new Command("update", "Edit metadata, localizations, thumbnail, captions, playlists, or visibility of an uploaded video.");
        options.AddTo(command);

        command.SetAction(async (parseResult, cancellationToken) =>
            await RunAsync(environment, options, parseResult, parseResult.GetValue(verbose), cancellationToken).ConfigureAwait(false));

        return command;
    }

    private static async Task<int> RunAsync(CliEnvironment environment, UpdateOptions options, ParseResult parseResult, bool verbose, CancellationToken cancellationToken)
    {
        var console = environment.Console;
        var isJson = parseResult.GetValue(options.Json);
        var isDryRun = parseResult.GetValue(options.DryRun);
        var paths = environment.ResolveAppPaths();
        var resolvedProfile = environment.ResolveProfile(paths, parseResult.GetValue(options.Profile));
        var resolvedSecret = environment.ResolveClientSecret(paths, parseResult.GetValue(options.ClientSecret), resolvedProfile.Name);
        var guard = new InputFileGuard(paths, resolvedSecret.Path);
        var stateStore = new ProtectedUploadStateStore(paths, resolvedProfile.Name);
        var interactive = environment.IsInteractive && !parseResult.GetValue(options.NoInput) && !isJson;

        // 1. Parse CLI options and optional --meta JSON file (profile upload defaults are never applied on update).
        var (fromOptions, addPlaylistsFromOptions, removePlaylists, removeLocalizations, optionIssues) = options.ToInputs(parseResult, environment);
        var fromFile = new VideoMetadata();
        var metaPath = parseResult.GetValue(options.Meta);
        if (metaPath is not null)
        {
            var loaded = MetadataLoader.Load(environment.ResolvePath(metaPath), guard);
            if (!loaded.Succeeded)
            {
                var combined = new List<ValidationIssue>([.. optionIssues, .. loaded.Issues]);
                if (isJson)
                {
                    return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, combined[0].Message, issues: combined);
                }

                IssueRenderer.Render(environment.ErrorConsole, combined);
                return ExitCodes.InvalidInput;
            }

            fromFile = loaded.Metadata!;
        }

        if (optionIssues.Count > 0)
        {
            if (isJson)
            {
                return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, optionIssues[0].Message, issues: optionIssues);
            }

            IssueRenderer.Render(environment.ErrorConsole, optionIssues);
            return ExitCodes.InvalidInput;
        }

        // 2. Resolve target video ID (from --video-id, --video, --meta.video, or prompt).
        var rawVideoId = parseResult.GetValue(options.VideoId);
        var rawCliVideo = parseResult.GetValue(options.Video);
        if (!string.IsNullOrWhiteSpace(rawVideoId) && !string.IsNullOrWhiteSpace(rawCliVideo))
        {
            const string bothMsg = "Specify either --video-id or --video, not both.";
            if (isJson)
            {
                return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, bothMsg);
            }

            environment.ErrorConsole.MarkupLine($"[red]error:[/] {bothMsg}");
            return ExitCodes.InvalidInput;
        }

        string videoId;
        StoredUploadState? storedState = null;

        if (!string.IsNullOrWhiteSpace(rawVideoId))
        {
            if (!VideoReference.TryParse(rawVideoId, out var parsedVideoId))
            {
                var badRef = $"'{rawVideoId}' isn't a YouTube video ID or URL (such as youtu.be/<id>, youtube.com/watch?v=<id>, or studio.youtube.com/video/<id>/edit).";
                if (isJson)
                {
                    return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, badRef);
                }

                environment.ErrorConsole.MarkupLine($"[red]error:[/] {Markup.Escape(badRef)}");
                return ExitCodes.InvalidInput;
            }

            videoId = parsedVideoId;
            storedState = TryFindStateForVideoId(videoId, fromFile.Video, guard, stateStore, resolvedProfile.Name);
        }
        else if (!string.IsNullOrWhiteSpace(rawCliVideo) || !string.IsNullOrWhiteSpace(fromFile.Video))
        {
            var videoPath = !string.IsNullOrWhiteSpace(rawCliVideo) ? environment.ResolvePath(rawCliVideo) : fromFile.Video!;
            InputFileSnapshot videoSnapshot;
            try
            {
                videoSnapshot = guard.Inspect(videoPath, InputFileKind.Video);
            }
            catch (InputFileRejectedException ex)
            {
                if (isJson)
                {
                    return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, ex.Message);
                }

                environment.ErrorConsole.MarkupLine($"[red]error:[/] {Markup.Escape(ex.Message)}");
                return ExitCodes.InvalidInput;
            }

            var stateKey = UploadState.KeyFor(videoSnapshot, resolvedProfile.Name);
            var saved = stateStore.Load(stateKey);
            if (saved?.VideoId is null)
            {
                var missingUpload =
                    $"No completed upload was found for '{videoSnapshot.DisplayPath}' in profile '{resolvedProfile.Name}'. " +
                    "Pass --video-id <id or URL> instead.";
                if (isJson)
                {
                    return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, missingUpload);
                }

                environment.ErrorConsole.MarkupLine($"[red]error:[/] {Markup.Escape(missingUpload)}");
                return ExitCodes.InvalidInput;
            }

            videoId = saved.VideoId;
            storedState = new StoredUploadState(stateKey, saved);
        }
        else if (interactive)
        {
            var answer = await console.PromptAsync(
                new TextPrompt<string>("Video ID or URL:")
                    .Validate(value => VideoReference.TryParse(value, out _)
                        ? Spectre.Console.ValidationResult.Success()
                        : Spectre.Console.ValidationResult.Error("[red]Enter a YouTube video ID or URL.[/]")),
                cancellationToken).ConfigureAwait(false);
            VideoReference.TryParse(answer, out var parsedVideoId);
            videoId = parsedVideoId!;
            storedState = stateStore.FindByVideoId(videoId);
        }
        else
        {
            const string missingTarget = "Specify the video with --video-id <id or URL> or --video <file>.";
            if (isJson)
            {
                return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, missingTarget);
            }

            environment.ErrorConsole.MarkupLine($"[red]error:[/] {missingTarget}");
            return ExitCodes.InvalidInput;
        }

        if (verbose)
        {
            var diagConsole = isJson ? environment.ErrorConsole : console;
            diagConsole.MarkupLine($"[grey]Profile: {Markup.Escape(resolvedProfile.Name)}[/]");
            diagConsole.MarkupLine($"[grey]Target video ID: {Markup.Escape(videoId)}[/]");
            if (storedState is not null)
            {
                diagConsole.MarkupLine($"[grey]Matched upload state: {Markup.Escape(stateStore.Describe(storedState.Key))}[/]");
            }
        }

        // 3. Validate local inputs before contacting YouTube.
        var initialInput = new UpdateInput
        {
            FromOptions = fromOptions,
            FromFile = fromFile,
            ClearDescription = parseResult.GetValue(options.ClearDescription),
            ClearTags = parseResult.GetValue(options.ClearTags),
            ForceThumbnail = parseResult.GetValue(options.ForceThumbnail),
            RemoveLocalizations = removeLocalizations,
            AddPlaylistsFromOptions = addPlaylistsFromOptions,
            RemovePlaylists = removePlaylists,
        };

        var validator = new UpdateValidator(guard, environment.TimeProvider);
        var validation = validator.Validate(initialInput);
        if (validation.HasErrors)
        {
            if (isJson)
            {
                var firstError = validation.Issues.First(issue => issue.Severity == IssueSeverity.Error);
                return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, firstError.Message, issues: validation.Issues, videoId: videoId);
            }

            IssueRenderer.Render(environment.ErrorConsole, validation.Issues);
            return ExitCodes.InvalidInput;
        }

        var collectedIssues = new List<ValidationIssue>(validation.Issues);
        if (!isJson)
        {
            IssueRenderer.Render(console, validation.Issues);
        }

        var patch = validation.Patch!;

        if (!patch.HasAnyChange && !interactive)
        {
            const string noChanges = "No changes were specified. Pass at least one option (such as --title) or --meta <file>.";
            if (isJson)
            {
                return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, noChanges, videoId: videoId);
            }

            environment.ErrorConsole.MarkupLine($"[red]error:[/] {noChanges}");
            return ExitCodes.InvalidInput;
        }

        // 4. Phase 1 (Read): connect with minimum read scopes (youtube.readonly, plus youtube.force-ssl only if captions.list is needed).
        var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, resolvedProfile.Name);
        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout, resolvedProfile.Name) : null;

        var readScopes = new HashSet<string>(StringComparer.Ordinal) { YouTubeScopes.ReadOnly };
        if (patch.NeedsCaptionsRead(storedState?.State))
        {
            readScopes.Add(YouTubeScopes.ForceSsl);
        }

        var connectedScopes = new HashSet<string>(readScopes, StringComparer.Ordinal);
        var client = await connector.ConnectAsync(readScopes, login, cancellationToken).ConfigureAwait(false);
        var current = await client.GetVideoAsync(videoId, cancellationToken).ConfigureAwait(false);

        AuthStatus? authStatus = null;
        try
        {
            authStatus = await connector.GetStatusAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is CredentialStoreException or ClientSecretsException)
        {
        }

        var jsonWarnings = new List<string>();
        var channelMismatch = !string.IsNullOrWhiteSpace(authStatus?.Identity?.ChannelId)
            && !string.IsNullOrWhiteSpace(current.ChannelId)
            && !string.Equals(authStatus.Identity.ChannelId, current.ChannelId, StringComparison.Ordinal);
        if (channelMismatch)
        {
            var mismatchWarning =
                $"This video belongs to channel '{current.ChannelTitle ?? current.ChannelId}', " +
                $"but profile '{resolvedProfile.Name}' is signed into a different channel. Updating it may fail with 403.";
            if (isJson)
            {
                jsonWarnings.Add(mismatchWarning);
            }
            else
            {
                console.MarkupLine(
                    $"[yellow]warning:[/] This video belongs to channel '[bold]{Markup.Escape(current.ChannelTitle ?? current.ChannelId!)}[/]', " +
                    $"but profile '[bold]{Markup.Escape(resolvedProfile.Name)}[/]' is signed into a different channel. Updating it may fail with 403.");
            }
        }

        // 5. Interactive field selection if no edits were passed on the command line or --meta.
        if (!patch.HasAnyChange)
        {
            var promptedInput = await new UpdatePrompter(environment).PromptAsync(current, guard, cancellationToken).ConfigureAwait(false);
            var promptedValidation = validator.Validate(promptedInput);
            if (promptedValidation.HasErrors)
            {
                IssueRenderer.Render(environment.ErrorConsole, promptedValidation.Issues);
                return ExitCodes.InvalidInput;
            }

            IssueRenderer.Render(console, promptedValidation.Issues);
            patch = promptedValidation.Patch!;
            if (!patch.HasAnyChange)
            {
                console.MarkupLine("No fields selected. Nothing was updated.");
                return ExitCodes.Success;
            }
        }

        // 6. Lazy reads for captions / playlists only when the final patch needs them.
        IReadOnlyList<ExistingCaptionTrack>? existingCaptions = null;
        if (patch.NeedsCaptionsRead(storedState?.State))
        {
            if (!YouTubeScopes.Satisfies(connectedScopes, YouTubeScopes.ForceSsl))
            {
                client = await connector.ConnectAsync(new HashSet<string>(StringComparer.Ordinal) { YouTubeScopes.ForceSsl }, login, cancellationToken).ConfigureAwait(false);
                connectedScopes.Add(YouTubeScopes.ForceSsl);
                authStatus = await TryGetStatusAsync(connector).ConfigureAwait(false) ?? authStatus;
            }

            existingCaptions = await client.ListCaptionsAsync(videoId, cancellationToken).ConfigureAwait(false);
        }

        Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>? existingPlaylistItems = null;
        var playlistsToInspect = patch.PlaylistsToInspect();
        if (playlistsToInspect.Count > 0)
        {
            existingPlaylistItems = new Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>(StringComparer.Ordinal);
            foreach (var playlistId in playlistsToInspect)
            {
                existingPlaylistItems[playlistId] = await client.ListPlaylistItemsAsync(playlistId, videoId, cancellationToken).ConfigureAwait(false);
            }
        }

        // 7. Compute diff and write plan.
        var planResult = UpdatePlanner.Create(current, patch, storedState?.State, existingCaptions, existingPlaylistItems);
        if (planResult.HasErrors)
        {
            if (isJson)
            {
                var firstError = planResult.Issues.First(issue => issue.Severity == IssueSeverity.Error);
                return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, firstError.Message, issues: planResult.Issues, videoId: videoId);
            }

            IssueRenderer.Render(environment.ErrorConsole, planResult.Issues);
            return ExitCodes.InvalidInput;
        }

        collectedIssues.AddRange(planResult.Issues);
        if (!isJson)
        {
            IssueRenderer.Render(console, planResult.Issues);
        }

        var plan = planResult.Plan!;
        var watchUrl = $"https://youtu.be/{videoId}";
        var studioUrl = $"https://studio.youtube.com/video/{videoId}/edit";
        var readCallsJson = plan.ReadCalls.Select(call => new UpdateReadCallJson(call.ApiCall, call.QuotaUnits, YouTubeScopes.ShortName(call.Scope))).ToList();
        var changesJson = plan.Changes.Select(change => new UpdateChangeJson(change.Field, change.Current, change.New)).ToList();
        var quotaJson = new UpdateQuotaJson(plan.ReadQuotaUnits, plan.WriteQuotaUnits, plan.TotalQuotaUnits, CliJsonMapper.DailyQuotaUnits);

        if (plan.IsNoOp)
        {
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new UpdateJsonResponse(
                        Command: "update",
                        Ok: true,
                        DryRun: isDryRun,
                        Profile: resolvedProfile.Name,
                        Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                        VideoId: videoId,
                        WatchUrl: watchUrl,
                        StudioUrl: studioUrl,
                        VideoTitle: current.Snippet.Title,
                        VideoChannel: current.ChannelTitle,
                        ChannelMismatch: channelMismatch,
                        IsNoOp: true,
                        AppliedStepCount: isDryRun ? null : 0,
                        Changes: changesJson,
                        Notes: plan.Notes,
                        ReadCalls: readCallsJson,
                        Steps: [],
                        Quota: quotaJson,
                        Authorization: CliJsonMapper.ToUpdateAuth(plan, authStatus),
                        Issues: collectedIssues.Count > 0 ? CliJsonMapper.ToIssues(collectedIssues) : null,
                        Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                    CliJsonContext.Default.UpdateJsonResponse);
                return ExitCodes.Success;
            }

            foreach (var note in plan.Notes)
            {
                console.MarkupLine($"[grey]Note: {Markup.Escape(note)}[/]");
            }

            console.MarkupLine("[green]Nothing to change:[/] the video already matches the requested settings.");
            return ExitCodes.Success;
        }

        // 8. Summary, dry-run, and confirmation.
        if (!isJson)
        {
            UpdateSummaryRenderer.Render(console, plan, authStatus, resolvedProfile.Name);
        }

        if (isDryRun)
        {
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new UpdateJsonResponse(
                        Command: "update",
                        Ok: true,
                        DryRun: true,
                        Profile: resolvedProfile.Name,
                        Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                        VideoId: videoId,
                        WatchUrl: watchUrl,
                        StudioUrl: studioUrl,
                        VideoTitle: current.Snippet.Title,
                        VideoChannel: current.ChannelTitle,
                        ChannelMismatch: channelMismatch,
                        IsNoOp: false,
                        Changes: changesJson,
                        Notes: plan.Notes,
                        ReadCalls: readCallsJson,
                        Steps: CliJsonMapper.ToUpdateSteps(plan.Steps),
                        Quota: quotaJson,
                        Authorization: CliJsonMapper.ToUpdateAuth(plan, authStatus),
                        Issues: collectedIssues.Count > 0 ? CliJsonMapper.ToIssues(collectedIssues) : null,
                        Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                    CliJsonContext.Default.UpdateJsonResponse);
                return ExitCodes.Success;
            }

            console.MarkupLine("[blue]Dry run:[/] nothing was updated.");
            return ExitCodes.Success;
        }

        if (!parseResult.GetValue(options.Yes))
        {
            if (!interactive)
            {
                const string refuseMsg = "Refusing to update without confirmation because prompts are off. Review the summary, then run again with --yes.";
                if (isJson)
                {
                    return CliJsonWriter.WriteError(environment, "update", ExitCodes.InvalidInput, refuseMsg, videoId: videoId);
                }

                environment.ErrorConsole.MarkupLine($"[red]error:[/] {refuseMsg}");
                return ExitCodes.InvalidInput;
            }

            var channelLabel = authStatus is { SignedIn: true } ? authStatus.Identity?.FormatChannel() : null;
            var confirmPrompt = channelLabel is null
                ? $"Update video '{Markup.Escape(videoId)}' on profile '{Markup.Escape(resolvedProfile.Name)}' with these changes?"
                : $"Update video '{Markup.Escape(videoId)}' on '{Markup.Escape(resolvedProfile.Name)}' ({Markup.Escape(channelLabel)}) with these changes?";
            var confirmed = await console.PromptAsync(ConfirmationPrompts.Create(confirmPrompt, defaultValue: false), cancellationToken).ConfigureAwait(false);
            if (!confirmed)
            {
                console.MarkupLine("Aborted. Nothing was updated.");
                return ExitCodes.Error;
            }
        }

        // 9. Phase 2 (Write): escalate scopes only if the write steps need permissions beyond the read client.
        var writeScopes = plan.WriteRequiredScopes;
        if (writeScopes.Any(scope => !YouTubeScopes.Satisfies(connectedScopes, scope)))
        {
            client = await connector.ConnectAsync(writeScopes, login, cancellationToken).ConfigureAwait(false);
        }

        // 10. Execute update steps.
        UpdateResult result;
        CollectingUpdateObserver? jsonObserver = null;
        try
        {
            if (isJson)
            {
                jsonObserver = new CollectingUpdateObserver(verbose ? environment.ErrorConsole : null);
                var orchestrator = new UpdateOrchestrator(client, stateStore, guard, environment.TimeProvider, jsonObserver);
                result = await orchestrator.ExecuteAsync(plan, storedState, cancellationToken).ConfigureAwait(false);
            }
            else if (console.Profile.Capabilities.Interactive)
            {
                var live = new LiveUpdateObserver(console);
                var orchestrator = new UpdateOrchestrator(client, stateStore, guard, environment.TimeProvider, live);
                result = await live.RunAsync(() => orchestrator.ExecuteAsync(plan, storedState, cancellationToken)).ConfigureAwait(false);
            }
            else
            {
                var orchestrator = new UpdateOrchestrator(client, stateStore, guard, environment.TimeProvider, new PlainUpdateObserver(console));
                result = await orchestrator.ExecuteAsync(plan, storedState, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            (isJson ? environment.ErrorConsole : console).MarkupLine("[grey]Stopped. Earlier steps may have already been applied on YouTube.[/]");
            throw;
        }

        if (isJson)
        {
            if (jsonObserver is not null)
            {
                jsonWarnings.AddRange(jsonObserver.Warnings);
            }

            CliJsonWriter.Write(
                environment,
                new UpdateJsonResponse(
                    Command: "update",
                    Ok: true,
                    DryRun: false,
                    Profile: resolvedProfile.Name,
                    Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                    VideoId: result.VideoId,
                    WatchUrl: result.WatchUrl,
                    StudioUrl: result.StudioUrl,
                    VideoTitle: current.Snippet.Title,
                    VideoChannel: current.ChannelTitle,
                    ChannelMismatch: channelMismatch,
                    IsNoOp: false,
                    AppliedStepCount: result.AppliedStepCount,
                    Changes: changesJson,
                    Notes: plan.Notes,
                    ReadCalls: readCallsJson,
                    Steps: CliJsonMapper.ToUpdateSteps(plan.Steps),
                    Quota: quotaJson,
                    Authorization: CliJsonMapper.ToUpdateAuth(plan, authStatus),
                    Issues: collectedIssues.Count > 0 ? CliJsonMapper.ToIssues(collectedIssues) : null,
                    Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                CliJsonContext.Default.UpdateJsonResponse);
            return ExitCodes.Success;
        }

        console.MarkupLine($"[green]Done.[/] Updated {result.AppliedStepCount} step{(result.AppliedStepCount == 1 ? string.Empty : "s")}.");
        console.MarkupLine($"Watch:  {Markup.Escape(result.WatchUrl)}");
        console.MarkupLine($"Studio: {Markup.Escape(result.StudioUrl)}");
        return ExitCodes.Success;
    }

    private static StoredUploadState? TryFindStateForVideoId(
        string videoId,
        string? metaVideoPath,
        InputFileGuard guard,
        IUploadStateStore stateStore,
        string profile)
    {
        if (!string.IsNullOrWhiteSpace(metaVideoPath))
        {
            try
            {
                var snapshot = guard.Inspect(metaVideoPath, InputFileKind.Video);
                var key = UploadState.KeyFor(snapshot, profile);
                var state = stateStore.Load(key);
                if (state is not null && string.Equals(state.VideoId, videoId, StringComparison.Ordinal))
                {
                    return new StoredUploadState(key, state);
                }
            }
            catch (Exception ex) when (ex is InputFileRejectedException or UploadStateException)
            {
            }
        }

        return stateStore.FindByVideoId(videoId);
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

    internal sealed class UpdateOptions
    {
        public Option<string?> VideoId { get; } = new("--video-id")
        {
            Description = "YouTube video ID or URL (youtu.be, watch?v=, shorts/, live/, embed/, or Studio URL).",
            HelpName = "id-or-url",
        };

        public Option<string?> Video { get; } = new("--video", "-v")
        {
            Description = "Local video file previously uploaded with ytup; resolves the video ID from saved progress.",
            HelpName = "file",
        };

        public Option<string?> Meta { get; } = new("--meta", "-m")
        {
            Description = "JSON metadata file. Relative paths resolve against its folder. Options override its values.",
            HelpName = "file",
        };

        public Option<string?> Title { get; } = new("--title", "-t") { Description = "Title: 1 to 100 characters, without < or >." };

        public Option<string?> Description { get; } = new("--description", "-d") { Description = "Description: at most 5,000 characters, without < or >." };

        public Option<string?> DescriptionFile { get; } = new("--description-file")
        {
            Description = "Read the description from a .txt or .md file.",
            HelpName = "file",
        };

        public Option<bool> ClearDescription { get; } = new("--clear-description")
        {
            Description = "Clear the existing video description.",
        };

        public Option<string[]> Tags { get; } = new("--tags")
        {
            Description = "Tags, separated by commas or spaces (quote a tag that contains a space); repeatable. Replaces the video's tags.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "tags",
        };

        public Option<bool> ClearTags { get; } = new("--clear-tags")
        {
            Description = "Clear all existing tags on the video.",
        };

        public Option<string?> Category { get; } = new("--category")
        {
            Description = "Category ID (such as 28) or a well-known name (such as \"Science & Technology\").",
        };

        public Option<string?> Language { get; } = new("--language")
        {
            Description = "Default language code of the title, description, and audio, such as ko or en-US.",
        };

        public Option<string[]> LocalizedTitles { get; } = new("--localized-title")
        {
            Description = "Localized title as lang=title; repeatable. Merges with existing localizations on YouTube by language.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang=title",
        };

        public Option<string[]> LocalizedDescriptions { get; } = new("--localized-description")
        {
            Description = "Localized description as lang=text; repeatable. Merges with existing localizations on YouTube by language.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang=text",
        };

        public Option<string[]> LocalizedDescriptionFiles { get; } = new("--localized-description-file")
        {
            Description = "Read a localized description from a .txt or .md file as lang=file; repeatable. Merges by language.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang=file",
        };

        public Option<string[]> RemoveLocalizations { get; } = new("--remove-localization")
        {
            Description = "Remove a localized title and description by BCP-47 language code; repeatable.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang",
        };

        public Option<string?> Thumbnail { get; } = new("--thumbnail")
        {
            Description = "Custom thumbnail: .jpg, .jpeg, or .png, at most 50 MB (2 MB for the Movies category). Needs a verified channel.",
            HelpName = "file",
        };

        public Option<bool> ForceThumbnail { get; } = new("--force-thumbnail")
        {
            Description = "Re-upload the thumbnail from --meta even when it matches the saved upload fingerprint.",
        };

        public Option<string[]> Captions { get; } = new("--caption")
        {
            Description = "Caption tracks as lang=file; repeatable. Replaces an existing non-ASR track with the same language, or adds a new one.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang=file",
        };

        public Option<string[]> Playlists { get; } = new("--playlist")
        {
            Description = "Playlist ID or URL to add the video to; repeatable. Skips playlists the video is already in.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "playlist",
        };

        public Option<string[]> RemovePlaylists { get; } = new("--remove-playlist")
        {
            Description = "Playlist ID or URL to remove the video from; repeatable.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "playlist",
        };

        public Option<string?> Privacy { get; } = CreatePrivacyOption();

        public Option<string?> PublishAt { get; } = new("--publish-at")
        {
            Description = "Schedule a public release at this future time, such as 2028-01-15T09:00:00+09:00 (local time if no offset).",
            HelpName = "datetime",
        };

        public Option<bool?> MadeForKids { get; } = new("--made-for-kids")
        {
            Description = "Declare whether the video is made for kids (true or false).",
        };

        public Option<bool?> SyntheticMedia { get; } = new("--synthetic-media")
        {
            Description = "Disclose realistic altered or synthetic (AI-generated) content (true or false).",
        };

        public Option<bool?> Embeddable { get; } = new("--embeddable")
        {
            Description = "Whether other sites can embed the video (true or false).",
        };

        public Option<bool?> PublicStatsViewable { get; } = new("--public-stats-viewable")
        {
            Description = "Whether extended statistics are public (true or false).",
        };

        public Option<string?> License { get; } = CreateLicenseOption();

        public Option<bool> NoInput { get; } = new("--no-input")
        {
            Description = "Never prompt. Requires --video-id (or --video) and at least one change, plus --yes to apply.",
        };

        public Option<bool> Yes { get; } = new("--yes", "-y")
        {
            Description = "Skip the confirmation prompt.",
        };

        public Option<bool> DryRun { get; } = new("--dry-run")
        {
            Description = "Read current values from YouTube and show the planned diff without modifying anything.",
        };

        public Option<bool> Json { get; } = CliJsonWriter.CreateOption();

        public Option<string?> Profile { get; } = AuthCommands.CreateProfileOption();

        public Option<string?> ClientSecret { get; } = AuthCommands.CreateClientSecretOption();

        public void AddTo(Command command)
        {
            foreach (var option in new Option[]
            {
                VideoId, Video, Meta,
                Title, Description, DescriptionFile, ClearDescription, Tags, ClearTags, Category, Language,
                LocalizedTitles, LocalizedDescriptions, LocalizedDescriptionFiles, RemoveLocalizations,
                Thumbnail, ForceThumbnail, Captions, Playlists, RemovePlaylists,
                Privacy, PublishAt, MadeForKids, SyntheticMedia, Embeddable, PublicStatsViewable, License,
                NoInput, Yes, DryRun, Json, Profile, ClientSecret,
            })
            {
                command.Add(option);
            }
        }

        public (
            VideoMetadata Metadata,
            IReadOnlyList<string> AddPlaylists,
            IReadOnlyList<string> RemovePlaylists,
            IReadOnlyList<string> RemoveLocalizations,
            IReadOnlyList<ValidationIssue> Issues)
            ToInputs(ParseResult parseResult, CliEnvironment environment)
        {
            var issues = new List<ValidationIssue>();

            List<CaptionMetadata>? captions = null;
            if (parseResult.GetResult(Captions) is not null)
            {
                captions = [];
                foreach (var value in parseResult.GetValue(Captions) ?? [])
                {
                    if (UploadOptionParser.TryParseCaption(value, environment.CurrentDirectory, out var caption, out var error))
                    {
                        captions.Add(caption);
                    }
                    else
                    {
                        issues.Add(ValidationIssue.Error("--caption", error));
                    }
                }
            }

            var localizations = ParseLocalizations(parseResult, environment, issues);

            DateTimeOffset? publishAt = null;
            if (parseResult.GetValue(PublishAt) is { } publishAtText)
            {
                if (UploadOptionParser.TryParseDateTime(publishAtText, out var parsed))
                {
                    publishAt = parsed;
                }
                else
                {
                    issues.Add(ValidationIssue.Error("--publish-at", $"'{publishAtText}' isn't a date and time such as 2028-01-15T09:00:00+09:00."));
                }
            }

            var privacy = UploadOptionParser.ParsePrivacy(parseResult.GetValue(Privacy));
            var descriptionFile = parseResult.GetValue(DescriptionFile);
            var thumbnail = parseResult.GetValue(Thumbnail);

            var metadata = new VideoMetadata
            {
                Title = parseResult.GetValue(Title),
                Description = parseResult.GetValue(Description),
                DescriptionFile = string.IsNullOrWhiteSpace(descriptionFile) ? null : environment.ResolvePath(descriptionFile),
                Tags = parseResult.GetResult(Tags) is null ? null : UploadOptionParser.SplitTags(parseResult.GetValue(Tags) ?? []),
                Category = parseResult.GetValue(Category),
                Language = parseResult.GetValue(Language),
                Localizations = localizations,
                Thumbnail = string.IsNullOrWhiteSpace(thumbnail) ? null : environment.ResolvePath(thumbnail),
                Captions = captions,
                SelfDeclaredMadeForKids = parseResult.GetValue(MadeForKids),
                ContainsSyntheticMedia = parseResult.GetValue(SyntheticMedia),
                Embeddable = parseResult.GetValue(Embeddable),
                PublicStatsViewable = parseResult.GetValue(PublicStatsViewable),
                License = UploadOptionParser.ParseLicense(parseResult.GetValue(License)),
                Publish = privacy is null && publishAt is null ? null : new PublishMetadata { Privacy = privacy, At = publishAt },
            };

            var addPlaylists = (parseResult.GetValue(Playlists) ?? []).ToList();
            var removePlaylists = (parseResult.GetValue(RemovePlaylists) ?? []).ToList();
            var removeLocalizations = (parseResult.GetValue(RemoveLocalizations) ?? []).ToList();

            return (metadata, addPlaylists, removePlaylists, removeLocalizations, issues);
        }

        private IReadOnlyDictionary<string, LocalizationMetadata>? ParseLocalizations(
            ParseResult parseResult,
            CliEnvironment environment,
            List<ValidationIssue> issues)
        {
            var hasTitles = parseResult.GetResult(LocalizedTitles) is not null;
            var hasDescriptions = parseResult.GetResult(LocalizedDescriptions) is not null;
            var hasDescriptionFiles = parseResult.GetResult(LocalizedDescriptionFiles) is not null;
            if (!hasTitles && !hasDescriptions && !hasDescriptionFiles)
            {
                return null;
            }

            var entries = new Dictionary<string, (string Key, LocalizationMetadata Value)>(StringComparer.OrdinalIgnoreCase);

            void UpdateEntry(string lang, Func<LocalizationMetadata, LocalizationMetadata> update)
            {
                if (entries.TryGetValue(lang, out var existing))
                {
                    entries[lang] = (existing.Key, update(existing.Value));
                }
                else
                {
                    entries[lang] = (lang, update(new LocalizationMetadata()));
                }
            }

            if (hasTitles)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var raw in parseResult.GetValue(LocalizedTitles) ?? [])
                {
                    if (!UploadOptionParser.TryParseLocalizedText(raw, "ko=\"한국어 제목\"", out var lang, out var title, out var error))
                    {
                        issues.Add(ValidationIssue.Error("--localized-title", error));
                        continue;
                    }

                    if (!seen.Add(lang))
                    {
                        issues.Add(ValidationIssue.Error("--localized-title", $"There is more than one '{lang}' entry in --localized-title."));
                        continue;
                    }

                    UpdateEntry(lang, existing => existing with { Title = title });
                }
            }

            if (hasDescriptions)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var raw in parseResult.GetValue(LocalizedDescriptions) ?? [])
                {
                    if (!UploadOptionParser.TryParseLocalizedText(raw, "ko=\"한국어 설명\"", out var lang, out var description, out var error))
                    {
                        issues.Add(ValidationIssue.Error("--localized-description", error));
                        continue;
                    }

                    if (!seen.Add(lang))
                    {
                        issues.Add(ValidationIssue.Error("--localized-description", $"There is more than one '{lang}' entry in --localized-description."));
                        continue;
                    }

                    UpdateEntry(lang, existing => existing with { Description = description });
                }
            }

            if (hasDescriptionFiles)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var raw in parseResult.GetValue(LocalizedDescriptionFiles) ?? [])
                {
                    if (!UploadOptionParser.TryParseLocalizedFile(raw, environment.CurrentDirectory, out var lang, out var path, out var error))
                    {
                        issues.Add(ValidationIssue.Error("--localized-description-file", error));
                        continue;
                    }

                    if (!seen.Add(lang))
                    {
                        issues.Add(ValidationIssue.Error("--localized-description-file", $"There is more than one '{lang}' entry in --localized-description-file."));
                        continue;
                    }

                    UpdateEntry(lang, existing => existing with { DescriptionFile = path });
                }
            }

            return entries.Count == 0
                ? null
                : entries.Values.ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);
        }

        private static Option<string?> CreatePrivacyOption()
        {
            var option = new Option<string?>("--privacy")
            {
                Description = "Visibility: private, unlisted, or public. Clears any existing publish schedule unless --publish-at is also set.",
            };
            option.AcceptOnlyFromAmong(StringComparer.OrdinalIgnoreCase, "private", "unlisted", "public");
            return option;
        }

        private static Option<string?> CreateLicenseOption()
        {
            var option = new Option<string?>("--license")
            {
                Description = "License: youtube or creativeCommon.",
            };
            option.AcceptOnlyFromAmong(StringComparer.OrdinalIgnoreCase, "youtube", "creativeCommon");
            return option;
        }
    }
}
