using System.CommandLine;
using Spectre.Console;
using YouTubeUpload.Cli.Json;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Cli.Rendering;

namespace YouTubeUpload.Cli.Commands;

internal static class DefaultsCommand
{
    public static Command Create(CliEnvironment environment)
    {
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();
        var command = new Command("defaults", "Show, set, or clear per-profile upload defaults.")
        {
            json,
            profile,
            CreateShow(environment),
            CreateSet(environment),
            CreateClear(environment),
        };

        command.SetAction(parseResult => Show(environment, parseResult.GetValue(profile), parseResult.GetValue(json)));
        return command;
    }

    private static Command CreateShow(CliEnvironment environment)
    {
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();
        var command = new Command("show", "Show the upload defaults configured for the active or specified profile.")
        {
            json,
            profile,
        };

        command.SetAction(parseResult => Show(environment, parseResult.GetValue(profile), parseResult.GetValue(json)));
        return command;
    }

    private static int Show(CliEnvironment environment, string? profileOption, bool isJson)
    {
        var paths = environment.ResolveAppPaths();
        var profileStore = new ProfileStore(paths);
        var resolved = environment.TryResolveProfile(paths, profileOption);
        if (resolved is null)
        {
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new DefaultsShowJsonResponse("defaults show", Ok: true, Profile: null, HasDefaults: false, ConfiguredFields: [], Defaults: null),
                    CliJsonContext.Default.DefaultsShowJsonResponse);
                return ExitCodes.Success;
            }

            environment.Console.MarkupLine($"No profiles configured yet. Run '{AppInfo.Name} auth login' first, or pass --profile <name>.");
            return ExitCodes.Success;
        }

        var defaults = profileStore.LoadProfile(resolved.Name)?.Defaults;
        if (isJson)
        {
            var hasDefaults = defaults is { HasAny: true };
            CliJsonWriter.Write(
                environment,
                new DefaultsShowJsonResponse(
                    "defaults show",
                    Ok: true,
                    resolved.Name,
                    hasDefaults,
                    hasDefaults ? defaults!.ConfiguredFields() : [],
                    CliJsonMapper.ToDefaults(defaults)),
                CliJsonContext.Default.DefaultsShowJsonResponse);
            return ExitCodes.Success;
        }

        if (defaults is not { HasAny: true })
        {
            var profileArg = resolved.Source == ProfileSource.Option
                ? $" --profile {resolved.Name}"
                : string.Empty;
            environment.Console.MarkupLine($"No upload defaults configured for profile '[bold]{Markup.Escape(resolved.Name)}[/]'.");
            environment.Console.MarkupLine(
                $"[grey]Set defaults with '{AppInfo.Name} defaults set{Markup.Escape(profileArg)} --privacy unlisted --language ko --category 28'.[/]");
            return ExitCodes.Success;
        }

        RenderDefaultsTable(environment.Console, resolved.Name, defaults);
        return ExitCodes.Success;
    }

    private static Command CreateSet(CliEnvironment environment)
    {
        var description = new Option<string?>("--description", "-d")
        {
            Description = "Default description text (at most 5,000 characters, without < or >). Replaces any saved --description-file.",
        };
        var descriptionFile = new Option<string?>("--description-file")
        {
            Description = "Default .txt or .md description file (stored as an absolute path). Replaces any saved --description.",
            HelpName = "file",
        };
        var tags = new Option<string[]>("--tags")
        {
            Description = "Default tags, separated by commas or spaces; repeatable. Replaces saved default tags.",
            Arity = ArgumentArity.OneOrMore,
            AllowMultipleArgumentsPerToken = true,
            HelpName = "tags",
        };
        var category = new Option<string?>("--category")
        {
            Description = "Default category ID (such as 28) or well-known name (such as \"Science & Technology\").",
        };
        var language = new Option<string?>("--language")
        {
            Description = "Default BCP-47 language code, such as ko or en-US.",
        };
        var playlist = new Option<string?>("--playlist")
        {
            Description = "Default playlist ID or URL.",
        };
        var privacy = new Option<string?>("--privacy")
        {
            Description = "Default final visibility: private, unlisted, or public.",
        };
        privacy.AcceptOnlyFromAmong(StringComparer.OrdinalIgnoreCase, "private", "unlisted", "public");

        var madeForKids = new Option<bool?>("--made-for-kids")
        {
            Description = "Default made-for-kids declaration (true or false).",
        };
        var syntheticMedia = new Option<bool?>("--synthetic-media")
        {
            Description = "Default altered or synthetic content disclosure (true or false).",
        };
        var embeddable = new Option<bool?>("--embeddable")
        {
            Description = "Default embeddable setting (true or false).",
        };
        var publicStatsViewable = new Option<bool?>("--public-stats-viewable")
        {
            Description = "Default public statistics visibility (true or false).",
        };
        var license = new Option<string?>("--license")
        {
            Description = "Default license: youtube or creativeCommon.",
        };
        license.AcceptOnlyFromAmong(StringComparer.OrdinalIgnoreCase, "youtube", "creativeCommon");

        var dryRun = new Option<bool>("--dry-run")
        {
            Description = "Validate and show the resulting defaults without saving them.",
        };
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();

        var command = new Command("set", "Set or update per-profile upload defaults. Omitted fields keep their existing values.")
        {
            description,
            descriptionFile,
            tags,
            category,
            language,
            playlist,
            privacy,
            madeForKids,
            syntheticMedia,
            embeddable,
            publicStatsViewable,
            license,
            dryRun,
            json,
            profile,
        };

        command.SetAction(parseResult =>
        {
            var isJson = parseResult.GetValue(json);
            var isDryRun = parseResult.GetValue(dryRun);
            var hasDescription = parseResult.GetResult(description) is not null;
            var hasDescriptionFile = parseResult.GetResult(descriptionFile) is not null;
            var hasTags = parseResult.GetResult(tags) is not null;
            var hasCategory = parseResult.GetResult(category) is not null;
            var hasLanguage = parseResult.GetResult(language) is not null;
            var hasPlaylist = parseResult.GetResult(playlist) is not null;
            var hasPrivacy = parseResult.GetResult(privacy) is not null;
            var hasMadeForKids = parseResult.GetResult(madeForKids) is not null;
            var hasSyntheticMedia = parseResult.GetResult(syntheticMedia) is not null;
            var hasEmbeddable = parseResult.GetResult(embeddable) is not null;
            var hasPublicStats = parseResult.GetResult(publicStatsViewable) is not null;
            var hasLicense = parseResult.GetResult(license) is not null;

            if (!(hasDescription || hasDescriptionFile || hasTags || hasCategory || hasLanguage || hasPlaylist
                || hasPrivacy || hasMadeForKids || hasSyntheticMedia || hasEmbeddable || hasPublicStats || hasLicense))
            {
                throw new CliUsageException(
                    $"Specify at least one default to set, such as --privacy, --language, or --category. Run '{AppInfo.Name} defaults set --help' for options.");
            }

            if (hasDescription && hasDescriptionFile)
            {
                var conflict = new[] { ValidationIssue.Error("description", "Set either --description or --description-file, not both.") };
                if (isJson)
                {
                    return CliJsonWriter.WriteError(environment, "defaults set", ExitCodes.InvalidInput, conflict[0].Message, issues: conflict);
                }

                IssueRenderer.Render(environment.ErrorConsole, conflict);
                return ExitCodes.InvalidInput;
            }

            var paths = environment.ResolveAppPaths();
            var profileStore = new ProfileStore(paths);
            var resolved = environment.TryResolveProfile(paths, parseResult.GetValue(profile))
                ?? throw new CliUsageException($"No active profile. Run '{AppInfo.Name} auth login' first, or pass --profile <name>.");
            var resolvedSecret = environment.ResolveClientSecret(paths, option: null, resolved.Name);
            var guard = new InputFileGuard(paths, resolvedSecret.Path);

            var descValue = hasDescription ? parseResult.GetValue(description) : null;
            var descFileValue = hasDescriptionFile ? parseResult.GetValue(descriptionFile) : null;
            var categoryValue = hasCategory ? parseResult.GetValue(category) : null;
            var languageValue = hasLanguage ? parseResult.GetValue(language) : null;
            var playlistValue = hasPlaylist ? parseResult.GetValue(playlist) : null;

            var inputIssues = new List<ValidationIssue>();
            if (hasDescription && string.IsNullOrWhiteSpace(descValue))
            {
                inputIssues.Add(ValidationIssue.Error("description", $"Provide a non-empty description, or use '{AppInfo.Name} defaults clear --description' to remove it."));
            }

            if (hasDescriptionFile && string.IsNullOrWhiteSpace(descFileValue))
            {
                inputIssues.Add(ValidationIssue.Error("descriptionFile", $"Provide a description file path, or use '{AppInfo.Name} defaults clear --description-file' to remove it."));
            }

            if (hasCategory && string.IsNullOrWhiteSpace(categoryValue))
            {
                inputIssues.Add(ValidationIssue.Error("category", $"Provide a category ID or name, or use '{AppInfo.Name} defaults clear --category' to remove it."));
            }

            if (hasLanguage && string.IsNullOrWhiteSpace(languageValue))
            {
                inputIssues.Add(ValidationIssue.Error("language", $"Provide a language code, or use '{AppInfo.Name} defaults clear --language' to remove it."));
            }

            if (hasPlaylist && string.IsNullOrWhiteSpace(playlistValue))
            {
                inputIssues.Add(ValidationIssue.Error("playlist", $"Provide a playlist ID or URL, or use '{AppInfo.Name} defaults clear --playlist' to remove it."));
            }

            IReadOnlyList<string>? parsedTags = null;
            if (hasTags)
            {
                parsedTags = UploadOptionParser.SplitTags(parseResult.GetValue(tags) ?? []);
                if (parsedTags.Count == 0)
                {
                    inputIssues.Add(ValidationIssue.Error("tags", $"Provide at least one non-empty tag, or use '{AppInfo.Name} defaults clear --tags' to remove default tags."));
                }
            }

            if (inputIssues.Count > 0)
            {
                if (isJson)
                {
                    return CliJsonWriter.WriteError(environment, "defaults set", ExitCodes.InvalidInput, inputIssues[0].Message, issues: inputIssues);
                }

                IssueRenderer.Render(environment.ErrorConsole, inputIssues);
                return ExitCodes.InvalidInput;
            }

            var updates = new ProfileUploadDefaults
            {
                Description = descValue,
                DescriptionFile = descFileValue is null ? null : environment.ResolvePath(descFileValue),
                Tags = parsedTags,
                Category = categoryValue?.Trim(),
                Language = languageValue?.Trim(),
                Playlist = playlistValue?.Trim(),
                Privacy = hasPrivacy ? UploadOptionParser.ParsePrivacy(parseResult.GetValue(privacy)) : null,
                SelfDeclaredMadeForKids = hasMadeForKids ? parseResult.GetValue(madeForKids) : null,
                ContainsSyntheticMedia = hasSyntheticMedia ? parseResult.GetValue(syntheticMedia) : null,
                Embeddable = hasEmbeddable ? parseResult.GetValue(embeddable) : null,
                PublicStatsViewable = hasPublicStats ? parseResult.GetValue(publicStatsViewable) : null,
                License = hasLicense ? UploadOptionParser.ParseLicense(parseResult.GetValue(license)) : null,
            };

            var existing = profileStore.LoadProfile(resolved.Name)?.Defaults ?? new ProfileUploadDefaults();
            var merged = existing.Merge(updates);

            var validation = new MetadataValidator(guard, environment.TimeProvider).Validate(merged.ToVideoMetadata(), ValidationMode.MetadataFile);
            var relevantIssues = validation.Issues.Where(issue => issue.Field is not ("video" or "title")).ToList();
            if (relevantIssues.Any(issue => issue.Severity == IssueSeverity.Error))
            {
                if (isJson)
                {
                    var firstError = relevantIssues.First(issue => issue.Severity == IssueSeverity.Error);
                    return CliJsonWriter.WriteError(environment, "defaults set", ExitCodes.InvalidInput, firstError.Message, issues: relevantIssues);
                }

                IssueRenderer.Render(environment.ErrorConsole, relevantIssues);
                return ExitCodes.InvalidInput;
            }

            if (!isDryRun)
            {
                profileStore.SetDefaults(resolved.Name, merged);
            }

            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new DefaultsSetJsonResponse(
                        "defaults set",
                        Ok: true,
                        isDryRun,
                        resolved.Name,
                        merged.ConfiguredFields(),
                        CliJsonMapper.ToDefaults(merged)!,
                        relevantIssues.Count > 0 ? CliJsonMapper.ToIssues(relevantIssues) : null),
                    CliJsonContext.Default.DefaultsSetJsonResponse);
                return ExitCodes.Success;
            }

            IssueRenderer.Render(environment.Console, relevantIssues);
            if (isDryRun)
            {
                environment.Console.MarkupLine($"Would save upload defaults for profile '[bold]{Markup.Escape(resolved.Name)}[/]'.");
                RenderDefaultsTable(environment.Console, resolved.Name, merged);
                environment.Console.MarkupLine("[blue]Dry run:[/] defaults were not saved.");
                return ExitCodes.Success;
            }

            environment.Console.MarkupLine($"[green]Saved[/] upload defaults for profile '[bold]{Markup.Escape(resolved.Name)}[/]'.");
            RenderDefaultsTable(environment.Console, resolved.Name, merged);
            return ExitCodes.Success;
        });

        return command;
    }

    private static Command CreateClear(CliEnvironment environment)
    {
        var all = new Option<bool>("--all") { Description = "Clear all upload defaults for the profile." };
        var description = new Option<bool>("--description") { Description = "Clear default description and description file." };
        var descriptionFile = new Option<bool>("--description-file") { Description = "Clear default description file." };
        var tags = new Option<bool>("--tags") { Description = "Clear default tags." };
        var category = new Option<bool>("--category") { Description = "Clear default category." };
        var language = new Option<bool>("--language") { Description = "Clear default language." };
        var playlist = new Option<bool>("--playlist") { Description = "Clear default playlist." };
        var privacy = new Option<bool>("--privacy") { Description = "Clear default privacy." };
        var madeForKids = new Option<bool>("--made-for-kids") { Description = "Clear default made-for-kids setting." };
        var syntheticMedia = new Option<bool>("--synthetic-media") { Description = "Clear default synthetic media disclosure." };
        var embeddable = new Option<bool>("--embeddable") { Description = "Clear default embeddable setting." };
        var publicStatsViewable = new Option<bool>("--public-stats-viewable") { Description = "Clear default public statistics setting." };
        var license = new Option<bool>("--license") { Description = "Clear default license." };
        var dryRun = new Option<bool>("--dry-run")
        {
            Description = "Show which defaults would be cleared without modifying the profile.",
        };
        var json = CliJsonWriter.CreateOption();
        var profile = AuthCommands.CreateProfileOption();

        var command = new Command("clear", "Clear all or selected per-profile upload defaults.")
        {
            all,
            description,
            descriptionFile,
            tags,
            category,
            language,
            playlist,
            privacy,
            madeForKids,
            syntheticMedia,
            embeddable,
            publicStatsViewable,
            license,
            dryRun,
            json,
            profile,
        };

        command.SetAction(parseResult =>
        {
            var clearAll = parseResult.GetValue(all);
            var clearDescription = parseResult.GetValue(description);
            var clearDescriptionFile = parseResult.GetValue(descriptionFile);
            var clearTags = parseResult.GetValue(tags);
            var clearCategory = parseResult.GetValue(category);
            var clearLanguage = parseResult.GetValue(language);
            var clearPlaylist = parseResult.GetValue(playlist);
            var clearPrivacy = parseResult.GetValue(privacy);
            var clearMadeForKids = parseResult.GetValue(madeForKids);
            var clearSyntheticMedia = parseResult.GetValue(syntheticMedia);
            var clearEmbeddable = parseResult.GetValue(embeddable);
            var clearPublicStats = parseResult.GetValue(publicStatsViewable);
            var clearLicense = parseResult.GetValue(license);
            var isDryRun = parseResult.GetValue(dryRun);
            var isJson = parseResult.GetValue(json);

            var anyField = clearDescription || clearDescriptionFile || clearTags || clearCategory || clearLanguage || clearPlaylist
                || clearPrivacy || clearMadeForKids || clearSyntheticMedia || clearEmbeddable || clearPublicStats || clearLicense;

            if (clearAll && anyField)
            {
                throw new CliUsageException("Use either --all or specific field flags, not both.");
            }

            if (!clearAll && !anyField)
            {
                throw new CliUsageException("Specify --all or at least one field to clear (for example --privacy or --tags).");
            }

            var paths = environment.ResolveAppPaths();
            var profileStore = new ProfileStore(paths);
            var resolved = environment.TryResolveProfile(paths, parseResult.GetValue(profile));
            if (resolved is null)
            {
                if (isJson)
                {
                    CliJsonWriter.Write(
                        environment,
                        new DefaultsClearJsonResponse("defaults clear", Ok: true, isDryRun, Profile: null, clearAll, [], [], null, NothingToDo: true),
                        CliJsonContext.Default.DefaultsClearJsonResponse);
                    return ExitCodes.Success;
                }

                environment.Console.MarkupLine("No profiles configured; nothing to clear.");
                if (isDryRun)
                {
                    environment.Console.MarkupLine("[blue]Dry run:[/] defaults were not modified.");
                }

                return ExitCodes.Success;
            }

            var existing = profileStore.LoadProfile(resolved.Name)?.Defaults;

            if (existing is not { HasAny: true })
            {
                if (isJson)
                {
                    CliJsonWriter.Write(
                        environment,
                        new DefaultsClearJsonResponse("defaults clear", Ok: true, isDryRun, resolved.Name, clearAll, [], [], null, NothingToDo: true),
                        CliJsonContext.Default.DefaultsClearJsonResponse);
                    return ExitCodes.Success;
                }

                environment.Console.MarkupLine($"No upload defaults configured for profile '[bold]{Markup.Escape(resolved.Name)}[/]'; nothing to clear.");
                if (isDryRun)
                {
                    environment.Console.MarkupLine("[blue]Dry run:[/] defaults were not modified.");
                }

                return ExitCodes.Success;
            }

            if (clearAll)
            {
                var allConfigured = existing.ConfiguredFields();
                if (!isDryRun)
                {
                    profileStore.SetDefaults(resolved.Name, null);
                }

                if (isJson)
                {
                    CliJsonWriter.Write(
                        environment,
                        new DefaultsClearJsonResponse("defaults clear", Ok: true, isDryRun, resolved.Name, All: true, allConfigured, [], null, NothingToDo: false),
                        CliJsonContext.Default.DefaultsClearJsonResponse);
                    return ExitCodes.Success;
                }

                if (isDryRun)
                {
                    environment.Console.MarkupLine($"Would clear all upload defaults ({Markup.Escape(string.Join(", ", allConfigured))}) for profile '[bold]{Markup.Escape(resolved.Name)}[/]'.");
                    environment.Console.MarkupLine("[blue]Dry run:[/] defaults were not modified.");
                    return ExitCodes.Success;
                }

                environment.Console.MarkupLine($"[green]Cleared[/] all upload defaults for profile '[bold]{Markup.Escape(resolved.Name)}[/]'.");
                return ExitCodes.Success;
            }

            var updated = existing with
            {
                Description = clearDescription ? null : existing.Description,
                DescriptionFile = clearDescription || clearDescriptionFile ? null : existing.DescriptionFile,
                Tags = clearTags ? null : existing.Tags,
                Category = clearCategory ? null : existing.Category,
                Language = clearLanguage ? null : existing.Language,
                Playlist = clearPlaylist ? null : existing.Playlist,
                Privacy = clearPrivacy ? null : existing.Privacy,
                SelfDeclaredMadeForKids = clearMadeForKids ? null : existing.SelfDeclaredMadeForKids,
                ContainsSyntheticMedia = clearSyntheticMedia ? null : existing.ContainsSyntheticMedia,
                Embeddable = clearEmbeddable ? null : existing.Embeddable,
                PublicStatsViewable = clearPublicStats ? null : existing.PublicStatsViewable,
                License = clearLicense ? null : existing.License,
            };

            if (updated == existing)
            {
                if (isJson)
                {
                    CliJsonWriter.Write(
                        environment,
                        new DefaultsClearJsonResponse(
                            "defaults clear",
                            Ok: true,
                            isDryRun,
                            resolved.Name,
                            All: false,
                            [],
                            existing.ConfiguredFields(),
                            CliJsonMapper.ToDefaults(existing),
                            NothingToDo: true),
                        CliJsonContext.Default.DefaultsClearJsonResponse);
                    return ExitCodes.Success;
                }

                environment.Console.MarkupLine($"None of the specified defaults were set for profile '[bold]{Markup.Escape(resolved.Name)}[/]'.");
                if (isDryRun)
                {
                    environment.Console.MarkupLine("[blue]Dry run:[/] defaults were not modified.");
                }

                return ExitCodes.Success;
            }

            var clearedFields = existing.ConfiguredFields().Except(updated.ConfiguredFields(), StringComparer.Ordinal).ToList();
            if (!isDryRun)
            {
                profileStore.SetDefaults(resolved.Name, updated);
            }

            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new DefaultsClearJsonResponse(
                        "defaults clear",
                        Ok: true,
                        isDryRun,
                        resolved.Name,
                        All: false,
                        clearedFields,
                        updated.HasAny ? updated.ConfiguredFields() : [],
                        CliJsonMapper.ToDefaults(updated),
                        NothingToDo: false),
                    CliJsonContext.Default.DefaultsClearJsonResponse);
                return ExitCodes.Success;
            }

            if (isDryRun)
            {
                environment.Console.MarkupLine($"Would clear upload defaults ({Markup.Escape(string.Join(", ", clearedFields))}) for profile '[bold]{Markup.Escape(resolved.Name)}[/]'.");
                if (updated.HasAny)
                {
                    RenderDefaultsTable(environment.Console, resolved.Name, updated);
                }
                else
                {
                    environment.Console.MarkupLine("[grey]All upload defaults would be cleared.[/]");
                }

                environment.Console.MarkupLine("[blue]Dry run:[/] defaults were not modified.");
                return ExitCodes.Success;
            }

            environment.Console.MarkupLine($"[green]Updated[/] upload defaults for profile '[bold]{Markup.Escape(resolved.Name)}[/]'.");
            if (updated.HasAny)
            {
                RenderDefaultsTable(environment.Console, resolved.Name, updated);
            }
            else
            {
                environment.Console.MarkupLine("[grey]All upload defaults are now cleared.[/]");
            }

            return ExitCodes.Success;
        });

        return command;
    }

    private static void RenderDefaultsTable(IAnsiConsole console, string profile, ProfileUploadDefaults defaults)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .Title($"[bold]Upload defaults ({Markup.Escape(profile)})[/]")
            .AddColumn("Field")
            .AddColumn("Value");

        if (defaults.Description is not null)
        {
            var firstLine = defaults.Description.ReplaceLineEndings("\n").Split('\n')[0];
            var preview = firstLine.Length > 60 ? firstLine[..60] + "…" : firstLine;
            table.AddRow("Description", Markup.Escape(preview));
        }

        if (defaults.DescriptionFile is not null)
        {
            table.AddRow("Description file", Markup.Escape(defaults.DescriptionFile));
        }

        if (defaults.Tags is { Count: > 0 })
        {
            table.AddRow("Tags", Markup.Escape(string.Join(", ", defaults.Tags)));
        }

        if (defaults.Category is not null)
        {
            var label = VideoCategories.TryResolve(defaults.Category, out var categoryId)
                ? VideoCategories.Describe(categoryId!)
                : defaults.Category;
            table.AddRow("Category", Markup.Escape(label));
        }

        if (defaults.Language is not null)
        {
            table.AddRow("Language", Markup.Escape(defaults.Language));
        }

        if (defaults.Playlist is not null)
        {
            table.AddRow("Playlist", Markup.Escape(defaults.Playlist));
        }

        if (defaults.Privacy is { } privacy)
        {
            table.AddRow("Privacy", Markup.Escape(privacy.ToApiValue()));
        }

        if (defaults.SelfDeclaredMadeForKids is { } madeForKids)
        {
            table.AddRow("Made for kids", madeForKids ? "yes" : "no");
        }

        if (defaults.ContainsSyntheticMedia is { } syntheticMedia)
        {
            table.AddRow("Altered or synthetic content", syntheticMedia ? "yes" : "no");
        }

        if (defaults.Embeddable is { } embeddable)
        {
            table.AddRow("Embeddable", embeddable ? "yes" : "no");
        }

        if (defaults.PublicStatsViewable is { } publicStats)
        {
            table.AddRow("Public stats", publicStats ? "yes" : "no");
        }

        if (defaults.License is { } license)
        {
            table.AddRow("License", Markup.Escape(license.ToApiValue()));
        }

        console.Write(table);
    }
}
