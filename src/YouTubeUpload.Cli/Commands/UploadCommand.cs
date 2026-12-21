using System.CommandLine;
using Spectre.Console;
using YouTubeUpload.Cli.Interactive;
using YouTubeUpload.Cli.Json;
using YouTubeUpload.Cli.Rendering;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Cli.Commands;

internal static class UploadCommand
{
    public static Command Create(CliEnvironment environment, Option<bool> verbose)
    {
        var options = new UploadOptions();
        var command = new Command("upload", "Validate, confirm, upload as private, add the thumbnail, captions, and playlist, then publish or schedule.");
        options.AddTo(command);

        command.SetAction(async (parseResult, cancellationToken) =>
            await RunAsync(environment, options, parseResult, parseResult.GetValue(verbose), cancellationToken).ConfigureAwait(false));

        return command;
    }

    private static async Task<int> RunAsync(CliEnvironment environment, UploadOptions options, ParseResult parseResult, bool verbose, CancellationToken cancellationToken)
    {
        var console = environment.Console;
        var isJson = parseResult.GetValue(options.Json);
        var isDryRun = parseResult.GetValue(options.DryRun);
        var paths = environment.ResolveAppPaths();
        var profileStore = new ProfileStore(paths);
        var resolvedProfile = environment.ResolveProfile(paths, parseResult.GetValue(options.Profile));
        var resolvedSecret = environment.ResolveClientSecret(paths, parseResult.GetValue(options.ClientSecret), resolvedProfile.Name);
        var guard = new InputFileGuard(paths, resolvedSecret.Path);
        var interactive = environment.IsInteractive && !parseResult.GetValue(options.NoInput) && !isJson;

        // 1. Options, then the metadata file; options win.
        var (fromOptions, optionIssues) = options.ToMetadata(parseResult, environment);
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
                    return CliJsonWriter.WriteError(environment, "upload", ExitCodes.InvalidInput, combined[0].Message, issues: combined);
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
                return CliJsonWriter.WriteError(environment, "upload", ExitCodes.InvalidInput, optionIssues[0].Message, issues: optionIssues);
            }

            IssueRenderer.Render(environment.ErrorConsole, optionIssues);
            return ExitCodes.InvalidInput;
        }

        var profileDefaults = profileStore.LoadProfile(resolvedProfile.Name)?.Defaults;
        var metadata = MetadataMerger.Merge(fromOptions, fromFile);

        // 2. Prompts fill what's still missing; profile upload defaults fill what remains unset.
        if (interactive)
        {
            var guided = metaPath is null && !MetadataMerger.HasAnyValue(fromOptions with { Video = null });
            var prompted = await new MetadataPrompter(environment).PromptAsync(metadata, guided, cancellationToken, profileDefaults, guard).ConfigureAwait(false);
            metadata = MetadataMerger.Merge(metadata, prompted);
        }

        if (profileDefaults is { HasAny: true })
        {
            metadata = MetadataMerger.Merge(metadata, profileDefaults.ToVideoMetadata());
        }

        // 3. Validate everything before anything is uploaded.
        var validation = new MetadataValidator(guard, environment.TimeProvider).Validate(metadata, ValidationMode.Upload);
        if (validation.HasErrors)
        {
            var missingRequiredHint = !interactive && validation.Issues.Any(issue => issue.Field is "video" or "title" or "language" && issue.Message.StartsWith("No ", StringComparison.Ordinal))
                ? "Prompts are off (--no-input, --json, or no interactive terminal), so required values must come from options or --meta."
                : null;
            if (isJson)
            {
                var firstError = validation.Issues.First(issue => issue.Severity == IssueSeverity.Error);
                return CliJsonWriter.WriteError(environment, "upload", ExitCodes.InvalidInput, firstError.Message, missingRequiredHint, validation.Issues);
            }

            IssueRenderer.Render(environment.ErrorConsole, validation.Issues);
            if (missingRequiredHint is not null)
            {
                environment.ErrorConsole.MarkupLine("[grey]Prompts are off (--no-input or no interactive terminal), so required values must come from options or --meta.[/]");
            }

            return ExitCodes.InvalidInput;
        }

        if (!isJson)
        {
            IssueRenderer.Render(console, validation.Issues);
        }

        var request = validation.Request!;

        // 4. Plan against saved progress (isolated per profile). With --restart, saved progress is ignored now and discarded only
        //    right before the upload, so a dry run or a declined confirmation keeps it.
        var stateStore = new ProtectedUploadStateStore(paths, resolvedProfile.Name);
        var stateKey = UploadState.KeyFor(request.Video, resolvedProfile.Name);
        var restart = parseResult.GetValue(options.Restart);
        UploadState? savedState = null;
        try
        {
            savedState = stateStore.Load(stateKey);
        }
        catch (UploadStateException) when (restart)
        {
            // Unreadable progress is discarded anyway.
        }

        var plan = UploadPlanner.Create(request, restart ? null : savedState, resolvedProfile.Name);
        if (verbose)
        {
            var diagConsole = isJson ? environment.ErrorConsole : console;
            diagConsole.MarkupLine($"[grey]Profile: {Markup.Escape(resolvedProfile.Name)}[/]");
            diagConsole.MarkupLine($"[grey]Progress file: {Markup.Escape(stateStore.Describe(stateKey))}[/]");
        }

        IReadOnlyList<string>? changedFieldsSinceUpload = null;
        string? suggestedUpdateCommand = null;
        var jsonWarnings = new List<string>();
        if (!restart && savedState is { VideoId: { } existingVideoId, AppliedMetadata: { } appliedMetadata })
        {
            var publishWillRun = plan.Steps.Any(step => step.Kind == UploadStepKind.Publish);
            var changedFields = AppliedMetadataState.FindChangedFields(appliedMetadata, request, includeStatusFlags: !publishWillRun);
            if (changedFields.Count > 0)
            {
                var profileFlag = resolvedProfile.Source is ProfileSource.Option or ProfileSource.EnvironmentVariable
                    ? $" --profile {resolvedProfile.Name}"
                    : string.Empty;
                var metaFlag = metaPath is null ? string.Empty : $" --meta {QuoteForShellHint(metaPath)}";
                suggestedUpdateCommand = $"{AppInfo.Name} update --video-id {existingVideoId}{profileFlag}{metaFlag}";
                changedFieldsSinceUpload = changedFields;
                var warningText =
                    $"{string.Join(", ", changedFields)} changed since this video was uploaded, " +
                    $"and '{AppInfo.Name} upload' doesn't edit an existing video's metadata. " +
                    $"To apply those changes, run: {suggestedUpdateCommand}";
                if (isJson)
                {
                    jsonWarnings.Add(warningText);
                }
                else
                {
                    console.MarkupLine(
                        $"[yellow]warning:[/] {Markup.Escape(string.Join(", ", changedFields))} changed since this video was uploaded, " +
                        $"and '{Markup.Escape(AppInfo.Name)} upload' doesn't edit an existing video's metadata. " +
                        $"To apply those changes, run: [bold]{Markup.Escape(suggestedUpdateCommand)}[/]");
                }
            }
        }

        var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, resolvedProfile.Name);
        AuthStatus? authStatus = null;
        try
        {
            authStatus = await connector.GetStatusAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is CredentialStoreException or ClientSecretsException)
        {
            // Reported when connecting.
        }

        if (plan.IsComplete)
        {
            var done = new UploadResult(plan.ExistingVideoId!, request.Privacy, request.PublishAt);
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new UploadJsonResponse(
                        Command: "upload",
                        Ok: true,
                        DryRun: isDryRun,
                        Profile: resolvedProfile.Name,
                        Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                        AlreadyUploaded: true,
                        Restart: restart,
                        Resuming: false,
                        VideoId: done.VideoId,
                        WatchUrl: done.WatchUrl,
                        StudioUrl: done.StudioUrl,
                        Privacy: done.Privacy.ToApiValue(),
                        PublishAt: done.PublishAt,
                        Visibility: UploadPlanner.DescribeVisibility(done.Privacy, done.PublishAt, asAction: false),
                        Video: new UploadFileJson(request.Video.DisplayPath, request.Video.Length),
                        Metadata: CliJsonMapper.ToUploadMetadata(request),
                        Steps: [],
                        Quota: new UploadQuotaJson(0, CliJsonMapper.DailyQuotaUnits, 0, CliJsonMapper.DailyVideoInsertLimit),
                        Authorization: CliJsonMapper.ToUploadAuth(plan, authStatus),
                        ChangedFieldsSinceUpload: changedFieldsSinceUpload,
                        SuggestedUpdateCommand: suggestedUpdateCommand,
                        Issues: validation.Issues.Count > 0 ? CliJsonMapper.ToIssues(validation.Issues) : null,
                        Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                    CliJsonContext.Default.UploadJsonResponse);
                return ExitCodes.Success;
            }

            console.MarkupLine($"[green]Nothing to do:[/] this file was already uploaded to profile '[bold]{Markup.Escape(resolvedProfile.Name)}[/]' as {Markup.Escape(done.WatchUrl)} " +
                $"({Markup.Escape(UploadPlanner.DescribeVisibility(done.Privacy, done.PublishAt, asAction: false))}).");
            console.MarkupLine("[grey]Use --restart to upload it again as a new video.[/]");
            return ExitCodes.Success;
        }

        // 5. Summary and confirmation.
        if (!isJson)
        {
            SummaryRenderer.Render(console, plan, authStatus, resolvedProfile.Name);
            if (restart && savedState is not null)
            {
                console.MarkupLine(savedState.VideoId is { } earlierVideoId
                    ? $"[yellow]--restart:[/] saved progress is discarded and the file is uploaded as a new video. The earlier video ({Markup.Escape(earlierVideoId)}) stays on YouTube."
                    : "[yellow]--restart:[/] saved progress is discarded and the upload starts over.");
            }
        }
        else if (restart && savedState is not null)
        {
            jsonWarnings.Add(savedState.VideoId is { } earlierVideoId
                ? $"--restart: saved progress is discarded and the file is uploaded as a new video. The earlier video ({earlierVideoId}) stays on YouTube."
                : "--restart: saved progress is discarded and the upload starts over.");
        }

        if (isDryRun)
        {
            if (isJson)
            {
                var resuming = plan.ExistingVideoId is not null || plan.ExistingState?.UploadSessionUri is not null;
                CliJsonWriter.Write(
                    environment,
                    new UploadJsonResponse(
                        Command: "upload",
                        Ok: true,
                        DryRun: true,
                        Profile: resolvedProfile.Name,
                        Identity: CliJsonMapper.ToIdentity(authStatus?.Identity),
                        AlreadyUploaded: false,
                        Restart: restart,
                        Resuming: resuming,
                        VideoId: plan.ExistingVideoId,
                        WatchUrl: plan.ExistingVideoId is null ? null : $"https://youtu.be/{plan.ExistingVideoId}",
                        StudioUrl: plan.ExistingVideoId is null ? null : $"https://studio.youtube.com/video/{plan.ExistingVideoId}/edit",
                        Privacy: request.Privacy.ToApiValue(),
                        PublishAt: request.PublishAt,
                        Visibility: UploadPlanner.DescribeVisibility(request.Privacy, request.PublishAt, asAction: false),
                        Video: new UploadFileJson(request.Video.DisplayPath, request.Video.Length),
                        Metadata: CliJsonMapper.ToUploadMetadata(request),
                        Steps: CliJsonMapper.ToUploadSteps(plan.Steps),
                        Quota: new UploadQuotaJson(plan.QuotaUnits, CliJsonMapper.DailyQuotaUnits, plan.VideoInsertCalls, CliJsonMapper.DailyVideoInsertLimit),
                        Authorization: CliJsonMapper.ToUploadAuth(plan, authStatus),
                        ChangedFieldsSinceUpload: changedFieldsSinceUpload,
                        SuggestedUpdateCommand: suggestedUpdateCommand,
                        Issues: validation.Issues.Count > 0 ? CliJsonMapper.ToIssues(validation.Issues) : null,
                        Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                    CliJsonContext.Default.UploadJsonResponse);
                return ExitCodes.Success;
            }

            console.MarkupLine("[blue]Dry run:[/] nothing was uploaded.");
            return ExitCodes.Success;
        }

        if (!parseResult.GetValue(options.Yes))
        {
            if (!interactive)
            {
                const string refuseMessage = "Refusing to upload without confirmation because prompts are off. Review the summary, then run again with --yes.";
                if (isJson)
                {
                    return CliJsonWriter.WriteError(environment, "upload", ExitCodes.InvalidInput, refuseMessage);
                }

                environment.ErrorConsole.MarkupLine($"[red]error:[/] {refuseMessage}");
                return ExitCodes.InvalidInput;
            }

            var channelLabel = authStatus is { SignedIn: true } ? authStatus.Identity?.FormatChannel() : null;
            var confirmPrompt = channelLabel is null
                ? $"Upload to profile '{Markup.Escape(resolvedProfile.Name)}' with these settings?"
                : $"Upload to '{Markup.Escape(resolvedProfile.Name)}' ({Markup.Escape(channelLabel)}) with these settings?";
            var confirmed = await console.PromptAsync(ConfirmationPrompts.Create(confirmPrompt, defaultValue: false), cancellationToken).ConfigureAwait(false);
            if (!confirmed)
            {
                console.MarkupLine("Aborted. Nothing was uploaded.");
                return ExitCodes.Error;
            }
        }

        // 6. Sign in with exactly the scopes the remaining steps need.
        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout, resolvedProfile.Name) : null;
        var client = await connector.ConnectAsync(plan.RequiredScopes, login, cancellationToken).ConfigureAwait(false);
        if (restart)
        {
            stateStore.Delete(stateKey);
        }

        // 7. Run the steps.
        UploadResult result;
        CollectingUploadObserver? jsonObserver = null;
        try
        {
            if (isJson)
            {
                jsonObserver = new CollectingUploadObserver(verbose ? environment.ErrorConsole : null);
                var orchestrator = new UploadOrchestrator(client, stateStore, guard, environment.TimeProvider, jsonObserver);
                result = await orchestrator.ExecuteAsync(plan, cancellationToken).ConfigureAwait(false);
            }
            else if (console.Profile.Capabilities.Interactive)
            {
                var live = new LiveUploadObserver(console);
                var orchestrator = new UploadOrchestrator(client, stateStore, guard, environment.TimeProvider, live);
                result = await live.RunAsync(() => orchestrator.ExecuteAsync(plan, cancellationToken)).ConfigureAwait(false);
            }
            else
            {
                var orchestrator = new UploadOrchestrator(client, stateStore, guard, environment.TimeProvider, new PlainUploadObserver(console));
                result = await orchestrator.ExecuteAsync(plan, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            TryRecordChannelFromState(profileStore, stateStore, stateKey, resolvedProfile.Name);
            // Not an error: CliApplication ends the run quietly. Say how to continue, since steps may have finished.
            (isJson ? environment.ErrorConsole : console).MarkupLine("[grey]Stopped. Progress is saved; run the same command again to resume.[/]");
            throw;
        }
        catch (UploadStepFailedException)
        {
            TryRecordChannelFromState(profileStore, stateStore, stateKey, resolvedProfile.Name);
            throw;
        }

        if (!string.IsNullOrWhiteSpace(result.ChannelId) || !string.IsNullOrWhiteSpace(result.ChannelTitle))
        {
            profileStore.MergeIdentity(resolvedProfile.Name, new ProfileIdentity
            {
                ChannelId = result.ChannelId,
                ChannelTitle = result.ChannelTitle,
            });
        }

        if (isJson)
        {
            if (jsonObserver is not null)
            {
                jsonWarnings.AddRange(jsonObserver.Warnings);
            }

            CliJsonWriter.Write(
                environment,
                new UploadJsonResponse(
                    Command: "upload",
                    Ok: true,
                    DryRun: false,
                    Profile: resolvedProfile.Name,
                    Identity: CliJsonMapper.ToIdentity(profileStore.LoadProfile(resolvedProfile.Name)?.Identity ?? authStatus?.Identity),
                    AlreadyUploaded: false,
                    Restart: restart,
                    Resuming: plan.ExistingVideoId is not null || plan.ExistingState?.UploadSessionUri is not null,
                    VideoId: result.VideoId,
                    WatchUrl: result.WatchUrl,
                    StudioUrl: result.StudioUrl,
                    Privacy: result.Privacy.ToApiValue(),
                    PublishAt: result.PublishAt,
                    Visibility: UploadPlanner.DescribeVisibility(result.Privacy, result.PublishAt, asAction: false),
                    ChannelId: result.ChannelId,
                    ChannelTitle: result.ChannelTitle,
                    Steps: CliJsonMapper.ToUploadSteps(plan.Steps),
                    Quota: new UploadQuotaJson(plan.QuotaUnits, CliJsonMapper.DailyQuotaUnits, plan.VideoInsertCalls, CliJsonMapper.DailyVideoInsertLimit),
                    ChangedFieldsSinceUpload: changedFieldsSinceUpload,
                    SuggestedUpdateCommand: suggestedUpdateCommand,
                    Issues: validation.Issues.Count > 0 ? CliJsonMapper.ToIssues(validation.Issues) : null,
                    Warnings: jsonWarnings.Count > 0 ? jsonWarnings : null),
                CliJsonContext.Default.UploadJsonResponse);
            return ExitCodes.Success;
        }

        console.MarkupLine($"[green]Done.[/] Visibility: [bold]{Markup.Escape(UploadPlanner.DescribeVisibility(result.Privacy, result.PublishAt, asAction: false))}[/]");
        console.MarkupLine($"Watch:  {Markup.Escape(result.WatchUrl)}");
        console.MarkupLine($"Studio: {Markup.Escape(result.StudioUrl)}");
        return ExitCodes.Success;
    }

    private static string QuoteForShellHint(string value) =>
        value.Any(char.IsWhiteSpace) ? $"\"{value}\"" : value;

    private static void TryRecordChannelFromState(ProfileStore profileStore, ProtectedUploadStateStore stateStore, string stateKey, string profile)
    {
        try
        {
            if (stateStore.Load(stateKey) is { } state
                && (!string.IsNullOrWhiteSpace(state.ChannelId) || !string.IsNullOrWhiteSpace(state.ChannelTitle)))
            {
                profileStore.MergeIdentity(profile, new ProfileIdentity
                {
                    ChannelId = state.ChannelId,
                    ChannelTitle = state.ChannelTitle,
                });
            }
        }
        catch (Exception ex) when (ex is UploadStateException or ProfileException)
        {
            // Best-effort recording; don't mask the original failure or cancellation.
        }
    }

    /// <summary>The upload command's options and how they map to metadata.</summary>
    internal sealed class UploadOptions
    {
        public Option<string?> Video { get; } = new("--video", "-v")
        {
            Description = "The video file. Optional when the metadata file names it or a prompt asks for it.",
            HelpName = "file",
        };

        public Option<string?> Meta { get; } = new("--meta", "-m")
        {
            Description = "JSON metadata file. Relative paths inside it resolve against its folder. Options override its values.",
            HelpName = "file",
        };

        public Option<string?> Title { get; } = new("--title", "-t") { Description = "Title: 1 to 100 characters, without < or >." };

        public Option<string?> Description { get; } = new("--description", "-d") { Description = "Description: at most 5,000 characters, without < or >." };

        public Option<string?> DescriptionFile { get; } = new("--description-file")
        {
            Description = "Read the description from a .txt or .md file.",
            HelpName = "file",
        };

        public Option<string[]> Tags { get; } = new("--tags")
        {
            Description = "Tags, separated by commas or spaces (quote a tag that contains a space); repeatable. Replaces the metadata file's tags.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "tags",
        };

        public Option<string?> Category { get; } = new("--category")
        {
            Description = "Category ID (such as 28) or a well-known name (such as \"Science & Technology\").",
        };

        public Option<string?> Language { get; } = new("--language")
        {
            Description = "Language code of the title, description, and audio, such as ko or en-US.",
        };

        public Option<string[]> LocalizedTitles { get; } = new("--localized-title")
        {
            Description = "Localized title as lang=title, such as \"ko=한국어 제목\"; repeatable. Merges with --meta by language.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang=title",
        };

        public Option<string[]> LocalizedDescriptions { get; } = new("--localized-description")
        {
            Description = "Localized description as lang=text; repeatable. Merges with --meta by language. Don't combine with --localized-description-file for the same language.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang=text",
        };

        public Option<string[]> LocalizedDescriptionFiles { get; } = new("--localized-description-file")
        {
            Description = "Read a localized description from a .txt or .md file as lang=file, such as ko=description-ko.md; repeatable. Merges with --meta by language.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang=file",
        };

        public Option<string?> Thumbnail { get; } = new("--thumbnail")
        {
            Description = "Custom thumbnail: .jpg, .jpeg, or .png, at most 50 MB (2 MB for the Movies category). Needs a verified channel.",
            HelpName = "file",
        };

        public Option<string[]> Captions { get; } = new("--caption")
        {
            Description = "Caption tracks as lang=file, such as en=en.srt ko=ko.vtt; repeatable. Replaces the metadata file's track for that language.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "lang=file",
        };

        public Option<string?> Playlist { get; } = new("--playlist")
        {
            Description = "Playlist ID or URL to add the video to.",
        };

        public Option<string?> Privacy { get; } = CreatePrivacyOption();

        public Option<string?> PublishAt { get; } = new("--publish-at")
        {
            Description = "Schedule a public release at this future time, such as 2028-01-15T09:00:00+09:00 (local time if no offset).",
            HelpName = "datetime",
        };

        public Option<bool?> MadeForKids { get; } = new("--made-for-kids")
        {
            Description = "Declare whether the video is made for kids (true or false). Not sent unless given.",
        };

        public Option<bool?> SyntheticMedia { get; } = new("--synthetic-media")
        {
            Description = "Disclose realistic altered or synthetic (AI-generated) content (true or false). Not sent unless given.",
        };

        public Option<bool?> Embeddable { get; } = new("--embeddable")
        {
            Description = "Whether other sites can embed the video (true or false). Not sent unless given.",
        };

        public Option<bool?> PublicStatsViewable { get; } = new("--public-stats-viewable")
        {
            Description = "Whether extended statistics are public (true or false). Not sent unless given.",
        };

        public Option<string?> License { get; } = CreateLicenseOption();

        public Option<bool> NoInput { get; } = new("--no-input")
        {
            Description = "Never prompt. Missing required values are errors.",
        };

        public Option<bool> Yes { get; } = new("--yes", "-y")
        {
            Description = "Skip the confirmation prompt.",
        };

        public Option<bool> DryRun { get; } = new("--dry-run")
        {
            Description = "Validate and show the plan without signing in or uploading.",
        };

        public Option<bool> Restart { get; } = new("--restart")
        {
            Description = "Discard saved progress for this video file and upload it as a new video.",
        };

        public Option<bool> Json { get; } = CliJsonWriter.CreateOption();

        public Option<string?> Profile { get; } = AuthCommands.CreateProfileOption();

        public Option<string?> ClientSecret { get; } = AuthCommands.CreateClientSecretOption();

        public void AddTo(Command command)
        {
            foreach (var option in new Option[]
            {
                Video, Meta, Title, Description, DescriptionFile, Tags, Category, Language, LocalizedTitles, LocalizedDescriptions, LocalizedDescriptionFiles,
                Thumbnail, Captions, Playlist, Privacy, PublishAt,
                MadeForKids, SyntheticMedia, Embeddable, PublicStatsViewable, License, NoInput, Yes, DryRun, Restart, Json, Profile, ClientSecret,
            })
            {
                command.Add(option);
            }
        }

        public (VideoMetadata Metadata, IReadOnlyList<ValidationIssue> Issues) ToMetadata(ParseResult parseResult, CliEnvironment environment)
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
            var video = parseResult.GetValue(Video);
            var descriptionFile = parseResult.GetValue(DescriptionFile);
            var thumbnail = parseResult.GetValue(Thumbnail);

            var metadata = new VideoMetadata
            {
                Video = string.IsNullOrWhiteSpace(video) ? null : environment.ResolvePath(video),
                Title = parseResult.GetValue(Title),
                Description = parseResult.GetValue(Description),
                DescriptionFile = string.IsNullOrWhiteSpace(descriptionFile) ? null : environment.ResolvePath(descriptionFile),
                Tags = parseResult.GetResult(Tags) is null ? null : UploadOptionParser.SplitTags(parseResult.GetValue(Tags) ?? []),
                Category = parseResult.GetValue(Category),
                Language = parseResult.GetValue(Language),
                Localizations = localizations,
                Thumbnail = string.IsNullOrWhiteSpace(thumbnail) ? null : environment.ResolvePath(thumbnail),
                Captions = captions,
                Playlist = parseResult.GetValue(Playlist),
                SelfDeclaredMadeForKids = parseResult.GetValue(MadeForKids),
                ContainsSyntheticMedia = parseResult.GetValue(SyntheticMedia),
                Embeddable = parseResult.GetValue(Embeddable),
                PublicStatsViewable = parseResult.GetValue(PublicStatsViewable),
                License = UploadOptionParser.ParseLicense(parseResult.GetValue(License)),
                Publish = privacy is null && publishAt is null ? null : new PublishMetadata { Privacy = privacy, At = publishAt },
            };

            return (metadata, issues);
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
                Description = "Final visibility: private (default; stays private), unlisted, or public. Uploads are always private until the last step.",
            };
            option.AcceptOnlyFromAmong(StringComparer.OrdinalIgnoreCase, "private", "unlisted", "public");
            return option;
        }

        private static Option<string?> CreateLicenseOption()
        {
            var option = new Option<string?>("--license")
            {
                Description = "License: youtube or creativeCommon. Not sent unless given.",
            };
            option.AcceptOnlyFromAmong(StringComparer.OrdinalIgnoreCase, "youtube", "creativeCommon");
            return option;
        }
    }
}
