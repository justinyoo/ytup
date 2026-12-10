using System.CommandLine;
using Spectre.Console;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;
using YouTubeUpload.Cli.Interactive;
using YouTubeUpload.Cli.Rendering;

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
        var paths = environment.ResolveAppPaths();
        var clientSecretPath = environment.ResolveClientSecretPath(paths, parseResult.GetValue(options.ClientSecret));
        var guard = new InputFileGuard(paths, clientSecretPath);
        var interactive = environment.IsInteractive && !parseResult.GetValue(options.NoInput);

        // 1. Options, then the metadata file; options win.
        var (fromOptions, optionIssues) = options.ToMetadata(parseResult, environment);
        var fromFile = new VideoMetadata();
        var metaPath = parseResult.GetValue(options.Meta);
        if (metaPath is not null)
        {
            var loaded = MetadataLoader.Load(environment.ResolvePath(metaPath), guard);
            if (!loaded.Succeeded)
            {
                IssueRenderer.Render(environment.ErrorConsole, [.. optionIssues, .. loaded.Issues]);
                return ExitCodes.InvalidInput;
            }

            fromFile = loaded.Metadata!;
        }

        if (optionIssues.Count > 0)
        {
            IssueRenderer.Render(environment.ErrorConsole, optionIssues);
            return ExitCodes.InvalidInput;
        }

        var metadata = MetadataMerger.Merge(fromOptions, fromFile);

        // 2. Prompts fill what's still missing.
        if (interactive)
        {
            var guided = metaPath is null && !MetadataMerger.HasAnyValue(fromOptions with { Video = null });
            var prompted = await new MetadataPrompter(environment).PromptAsync(metadata, guided, cancellationToken).ConfigureAwait(false);
            metadata = MetadataMerger.Merge(metadata, prompted);
        }

        // 3. Validate everything before anything is uploaded.
        var validation = new MetadataValidator(guard, environment.TimeProvider).Validate(metadata, ValidationMode.Upload);
        if (validation.HasErrors)
        {
            IssueRenderer.Render(environment.ErrorConsole, validation.Issues);
            if (!interactive && validation.Issues.Any(issue => issue.Field is "video" or "title" && issue.Message.StartsWith("No ", StringComparison.Ordinal)))
            {
                environment.ErrorConsole.MarkupLine("[grey]Prompts are off (--no-input or no interactive terminal), so required values must come from options or --meta.[/]");
            }

            return ExitCodes.InvalidInput;
        }

        IssueRenderer.Render(console, validation.Issues);
        var request = validation.Request!;

        // 4. Plan against saved progress. With --restart, saved progress is ignored now and discarded only right before the upload,
        //    so a dry run or a declined confirmation keeps it.
        var stateStore = new ProtectedUploadStateStore(paths);
        var stateKey = UploadState.KeyFor(request.Video);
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

        var plan = UploadPlanner.Create(request, restart ? null : savedState);
        if (verbose)
        {
            console.MarkupLine($"[grey]Progress file: {Markup.Escape(stateStore.Describe(stateKey))}[/]");
        }

        if (plan.IsComplete)
        {
            var done = new UploadResult(plan.ExistingVideoId!, request.Privacy, request.PublishAt);
            console.MarkupLine($"[green]Nothing to do:[/] this file was already uploaded as {Markup.Escape(done.WatchUrl)} " +
                $"({Markup.Escape(UploadPlanner.DescribeVisibility(done.Privacy, done.PublishAt, asAction: false))}).");
            console.MarkupLine("[grey]Use --restart to upload it again as a new video.[/]");
            return ExitCodes.Success;
        }

        // 5. Summary and confirmation.
        var connector = environment.ConnectorFactory(paths, clientSecretPath);
        AuthStatus? authStatus = null;
        try
        {
            authStatus = await connector.GetStatusAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is CredentialStoreException or ClientSecretsException)
        {
            // Reported when connecting.
        }

        SummaryRenderer.Render(console, plan, authStatus);
        if (restart && savedState is not null)
        {
            console.MarkupLine(savedState.VideoId is { } earlierVideoId
                ? $"[yellow]--restart:[/] saved progress is discarded and the file is uploaded as a new video. The earlier video ({Markup.Escape(earlierVideoId)}) stays on YouTube."
                : "[yellow]--restart:[/] saved progress is discarded and the upload starts over.");
        }

        if (parseResult.GetValue(options.DryRun))
        {
            console.MarkupLine("[blue]Dry run:[/] nothing was uploaded.");
            return ExitCodes.Success;
        }

        if (!parseResult.GetValue(options.Yes))
        {
            if (!interactive)
            {
                environment.ErrorConsole.MarkupLine("[red]error:[/] Refusing to upload without confirmation because prompts are off. Review the summary, then run again with --yes.");
                return ExitCodes.InvalidInput;
            }

            var confirmed = await console.PromptAsync(new ConfirmationPrompt("Upload with these settings?") { DefaultValue = false }, cancellationToken).ConfigureAwait(false);
            if (!confirmed)
            {
                console.MarkupLine("Aborted. Nothing was uploaded.");
                return ExitCodes.Error;
            }
        }

        // 6. Sign in with exactly the scopes the remaining steps need.
        var login = interactive ? AuthCommands.CreateLoginInteraction(environment, LoginInteraction.DefaultTimeout) : null;
        var client = await connector.ConnectAsync(plan.RequiredScopes, login, cancellationToken).ConfigureAwait(false);
        if (restart)
        {
            stateStore.Delete(stateKey);
        }

        // 7. Run the steps.
        UploadResult result;
        try
        {
            if (console.Profile.Capabilities.Interactive)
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
            // Not an error: CliApplication ends the run quietly. Say how to continue, since steps may have finished.
            console.MarkupLine("[grey]Stopped. Progress is saved; run the same command again to resume.[/]");
            throw;
        }

        console.MarkupLine($"[green]Done.[/] Visibility: [bold]{Markup.Escape(UploadPlanner.DescribeVisibility(result.Privacy, result.PublishAt, asAction: false))}[/]");
        console.MarkupLine($"Watch:  {Markup.Escape(result.WatchUrl)}");
        console.MarkupLine($"Studio: {Markup.Escape(result.StudioUrl)}");
        return ExitCodes.Success;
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

        public Option<string?> Thumbnail { get; } = new("--thumbnail")
        {
            Description = "Custom thumbnail: .jpg, .jpeg, or .png, at most 50 MB (2 MB for the Movies category). Needs a verified channel.",
            HelpName = "file",
        };

        public Option<string[]> Captions { get; } = new("--caption")
        {
            Description = "Caption tracks as lang=file, such as ko=ko.srt en=en.vtt; repeatable. Replaces the metadata file's track for that language.",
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
            Description = "Schedule a public release at this future time, such as 2026-12-01T09:00:00+09:00 (local time if no offset).",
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

        public Option<string?> ClientSecret { get; } = AuthCommands.CreateClientSecretOption();

        public void AddTo(Command command)
        {
            foreach (var option in new Option[]
            {
                Video, Meta, Title, Description, DescriptionFile, Tags, Category, Language, Thumbnail, Captions, Playlist, Privacy, PublishAt,
                MadeForKids, SyntheticMedia, Embeddable, PublicStatsViewable, License, NoInput, Yes, DryRun, Restart, ClientSecret,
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

            DateTimeOffset? publishAt = null;
            if (parseResult.GetValue(PublishAt) is { } publishAtText)
            {
                if (UploadOptionParser.TryParseDateTime(publishAtText, out var parsed))
                {
                    publishAt = parsed;
                }
                else
                {
                    issues.Add(ValidationIssue.Error("--publish-at", $"'{publishAtText}' isn't a date and time such as 2026-12-01T09:00:00+09:00."));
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
