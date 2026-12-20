using System.CommandLine;
using System.Globalization;
using Google.Apis.Auth.OAuth2.Responses;
using Spectre.Console;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Cli.Interactive;

namespace YouTubeUpload.Cli.Commands;

internal static class AuthCommands
{
    public static Option<string?> CreateProfileOption(string? description = null) => new("--profile")
    {
        Description = description ?? $"Profile name (kebab-case). Defaults to {AppInfo.ProfileEnvironmentVariable}, then the active profile.",
        HelpName = "name",
    };

    public static Option<string?> CreateClientSecretOption() => new("--client-secret")
    {
        Description = $"Path to the OAuth client file (client_secret.json) of a Desktop app client. Defaults to {AppInfo.ClientSecretEnvironmentVariable}, then the profile's file, then ~/{AppInfo.AppFolderName}/client_secret.json.",
        HelpName = "path",
    };

    public static Command Create(CliEnvironment environment)
    {
        var command = new Command("auth", "Manage OAuth clients, sign-ins, and account profiles.")
        {
            CreateInit(environment),
            CreateLogin(environment),
            CreateSwitch(environment),
            CreateList(environment),
            CreateStatus(environment),
            CreateLogout(environment),
            CreateRemove(environment),
        };
        return command;
    }

    private static Command CreateInit(CliEnvironment environment)
    {
        var file = new Argument<string?>("file")
        {
            Description = "The OAuth client file you downloaded (client_secret_….json). Without it, the newest client_secret*.json in your Downloads folder " +
                          "is offered, or, if a client is already installed, only its permissions are fixed.",
            Arity = ArgumentArity.ZeroOrOne,
        };
        var profile = CreateProfileOption(
            $"Install a separate OAuth client for this profile (~/{AppInfo.AppFolderName}/profiles/<name>/client_secret.json) instead of the shared one.");
        var keep = new Option<bool>("--keep")
        {
            Description = "Keep the downloaded file. By default it's deleted once it's installed.",
        };
        var force = new Option<bool>("--force")
        {
            Description = "Replace an installed OAuth client that has a different client ID without asking. Affected local sign-ins are deleted.",
        };
        var noInput = new Option<bool>("--no-input")
        {
            Description = "Never prompt. The file is then required unless a client is already installed.",
        };
        var dryRun = new Option<bool>("--dry-run")
        {
            Description = "Validate and show what would be installed or changed without modifying files or sign-ins.",
        };

        var command = new Command("init", $"Install the OAuth client file you downloaded as ~/{AppInfo.AppFolderName}/client_secret.json (or per profile with --profile), readable only by you, and delete the download.")
        {
            file,
            profile,
            keep,
            force,
            noInput,
            dryRun,
        };

        command.SetAction((parseResult, cancellationToken) => InitAsync(
            environment,
            parseResult.GetValue(file),
            parseResult.GetValue(profile),
            parseResult.GetValue(keep),
            parseResult.GetValue(force),
            environment.IsInteractive && !parseResult.GetValue(noInput),
            parseResult.GetValue(dryRun),
            cancellationToken));

        return command;
    }

    private static async Task<int> InitAsync(
        CliEnvironment environment,
        string? file,
        string? profileOption,
        bool keep,
        bool force,
        bool interactive,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        var console = environment.Console;
        var paths = environment.ResolveAppPaths();
        var targetProfile = profileOption is null ? null : new ProfileStore(paths).GetDisplayName(profileOption);
        var installer = new ClientSecretsInstaller(paths, environment.GetEnvironmentVariable, targetProfile);
        var profileArg = targetProfile is null ? string.Empty : $" --profile {targetProfile}";

        string sourcePath;
        if (file is not null)
        {
            sourcePath = environment.ResolvePath(file);
        }
        else if (installer.IsInstalled)
        {
            return FixInstalledClient(environment, paths, installer, dryRun);
        }
        else if (await PickDownloadAsync(environment, targetProfile, interactive, cancellationToken).ConfigureAwait(false) is { } picked)
        {
            sourcePath = picked;
        }
        else
        {
            return ExitCodes.Error;
        }

        using var source = UsageErrorOnFailure(() => installer.ReadSource(sourcePath));
        var change = installer.Compare(source, out var previousClientId);
        var invalidatesSharedSignIn = installer.WouldInvalidateProfileSharedSignIn(source, change, out var sharedClientId);
        var conflictingClientId = previousClientId ?? sharedClientId;
        var requiresForce = (change == ClientSecretsChange.Replaced && previousClientId is not null || invalidatesSharedSignIn) && !force;

        if (dryRun)
        {
            var affectedProfiles = installer.PreviewInvalidatedSignIns(change, invalidatesSharedSignIn);
            var previewPermissions = installer.InspectPermissions();
            var dryClient = Markup.Escape(ClientSecretsLoader.DescribeClientId(source.ClientId));
            var dryLocation = Markup.Escape(installer.InstalledPath) + (OperatingSystem.IsWindows() ? string.Empty : ", readable only by you");
            var dryScopeText = targetProfile is null ? string.Empty : $" for profile '{Markup.Escape(targetProfile)}'";
            console.MarkupLine(change switch
            {
                ClientSecretsChange.Installed => $"Would install the OAuth client {dryClient}{dryScopeText} as {dryLocation}.",
                ClientSecretsChange.Unchanged => $"The OAuth client {dryClient}{dryScopeText} is already installed as {dryLocation}.",
                ClientSecretsChange.Updated => $"Would update the client secret of the OAuth client {dryClient}{dryScopeText} in {dryLocation}. Existing sign-ins would keep working.",
                _ when previousClientId is null => $"Would replace the unreadable OAuth client file{dryScopeText} with the OAuth client {dryClient} in {dryLocation}.",
                _ => $"Would replace the OAuth client {Markup.Escape(ClientSecretsLoader.DescribeClientId(previousClientId))}{dryScopeText} with {dryClient} in {dryLocation}.",
            });

            if (affectedProfiles.Count > 0)
            {
                console.MarkupLine(affectedProfiles.Count > 1
                    ? $"Would delete local sign-ins ({Markup.Escape(string.Join(", ", affectedProfiles))}), which belong to the previous client."
                    : $"Would delete the local sign-in for '{Markup.Escape(affectedProfiles[0])}', which belongs to the previous client.");
            }

            if (requiresForce)
            {
                console.MarkupLine("[yellow]Note:[/] Replacing a different OAuth client requires confirmation (or --force without prompts).");
            }

            RenderPermissions(environment, previewPermissions, dryRun: true);

            if (!source.IsInstalledFile)
            {
                var download = Markup.Escape(source.Path);
                console.MarkupLine(keep
                    ? $"Would keep the downloaded file {download}."
                    : $"Would delete the downloaded file {download}.");
            }

            WarnIfClientSecretIsOverridden(environment, paths, installer);
            console.MarkupLine("[blue]Dry run:[/] nothing was changed.");
            return ExitCodes.Success;
        }

        if (requiresForce)
        {
            var existingLabel = conflictingClientId is null ? "an existing OAuth client" : ClientSecretsLoader.DescribeClientId(conflictingClientId);
            var scopeNote = targetProfile is null
                ? "local sign-ins using the shared client are deleted"
                : $"the local sign-in for profile '{targetProfile}' is deleted";
            if (!interactive)
            {
                throw new CliUsageException(
                    $"A different OAuth client ({existingLabel}) is in use. Run again with --force to replace it; {scopeNote}.");
            }

            console.MarkupLine(
                $"[yellow]A different OAuth client is in use:[/] {Markup.Escape(existingLabel)}. Replacing it deletes {(targetProfile is null ? "local sign-ins using the shared client" : $"the local sign-in for profile '{Markup.Escape(targetProfile)}'")}. " +
                $"To also revoke access at Google, answer no and run '{AppInfo.Name} auth logout{Markup.Escape(profileArg)}' first.");
            var replace = await console.PromptAsync(
                ConfirmationPrompts.Create($"Replace it with {Markup.Escape(ClientSecretsLoader.DescribeClientId(source.ClientId))}?", defaultValue: false),
                cancellationToken).ConfigureAwait(false);
            if (!replace)
            {
                console.MarkupLine("Nothing was changed.");
                return ExitCodes.Error;
            }
        }

        var result = installer.Install(source, change);
        var client = Markup.Escape(ClientSecretsLoader.DescribeClientId(source.ClientId));
        var location = Markup.Escape(installer.InstalledPath) + (OperatingSystem.IsWindows() ? string.Empty : ", readable only by you");
        var scopeText = targetProfile is null ? string.Empty : $" for profile '{Markup.Escape(targetProfile)}'";
        console.MarkupLine(result.Change switch
        {
            ClientSecretsChange.Installed => $"[green]Installed[/] the OAuth client {client}{scopeText} as {location}.",
            ClientSecretsChange.Unchanged => $"The OAuth client {client}{scopeText} is already installed as {location}.",
            ClientSecretsChange.Updated => $"[green]Updated[/] the client secret of the OAuth client {client}{scopeText} in {location}. Existing sign-ins still work.",
            _ when previousClientId is null => $"[green]Replaced[/] the unreadable OAuth client file{scopeText} with the OAuth client {client} in {location}.",
            _ => $"[green]Replaced[/] the OAuth client {Markup.Escape(ClientSecretsLoader.DescribeClientId(previousClientId))}{scopeText} with {client} in {location}.",
        });

        if (result.SignInRemoved)
        {
            var removed = result.RemovedSignInProfiles;
            console.MarkupLine(removed is { Count: > 1 }
                ? $"Deleted the local sign-ins ({Markup.Escape(string.Join(", ", removed))}), which belonged to the previous client."
                : "Deleted the local sign-in, which belonged to the previous client.");
        }

        RenderPermissions(environment, result.Permissions, dryRun: false);

        if (!source.IsInstalledFile)
        {
            var download = Markup.Escape(source.Path);
            if (keep)
            {
                console.MarkupLine($"Kept the downloaded file {download}.");
            }
            else if (ClientSecretsInstaller.TryDelete(source.Path))
            {
                console.MarkupLine($"Deleted the downloaded file {download}.");
            }
            else
            {
                environment.ErrorConsole.MarkupLine($"[yellow]warning:[/] Couldn't delete the downloaded file {download}. Delete it yourself.");
            }
        }

        WarnIfClientSecretIsOverridden(environment, paths, installer);
        if (result.Change is ClientSecretsChange.Installed or ClientSecretsChange.Replaced)
        {
            console.MarkupLine($"Next, sign in with '{AppInfo.Name} auth login{Markup.Escape(profileArg)}'.");
        }

        return ExitCodes.Success;
    }

    private static int FixInstalledClient(CliEnvironment environment, AppPaths paths, ClientSecretsInstaller installer, bool dryRun)
    {
        var profileArg = installer.Profile is null ? string.Empty : $" --profile {installer.Profile}";
        var report = dryRun ? installer.InspectPermissions() : installer.FixPermissions();
        string? problem = null;
        try
        {
            var clientId = ClientSecretsLoader.Load(installer.InstalledPath).ClientId;
            environment.Console.MarkupLine(
                $"The OAuth client {Markup.Escape(ClientSecretsLoader.DescribeClientId(clientId))} is already installed as {Markup.Escape(installer.InstalledPath)}.");
        }
        catch (ClientSecretsException ex)
        {
            problem = ex.Message;
        }

        RenderPermissions(environment, report, dryRun);
        if (report.Fixed.Count == 0 && report.Warnings.Count == 0 && !OperatingSystem.IsWindows())
        {
            environment.Console.MarkupLine("Its permissions are already owner-only.");
        }

        WarnIfClientSecretIsOverridden(environment, paths, installer);
        if (problem is not null)
        {
            throw new CliUsageException($"{problem} Install the file you downloaded with '{AppInfo.Name} auth init <file>{profileArg}'.");
        }

        if (dryRun)
        {
            environment.Console.MarkupLine("[blue]Dry run:[/] nothing was changed.");
            return ExitCodes.Success;
        }

        environment.Console.MarkupLine($"[grey]To install a different client, pass the file you downloaded: '{AppInfo.Name} auth init <file>{Markup.Escape(profileArg)}'.[/]");
        return ExitCodes.Success;
    }

    /// <summary>Offers the newest downloaded OAuth client file. Returns <see langword="null"/> when the offer is declined.</summary>
    private static async Task<string?> PickDownloadAsync(CliEnvironment environment, string? targetProfile, bool interactive, CancellationToken cancellationToken)
    {
        var profileArg = targetProfile is null ? string.Empty : $" --profile {targetProfile}";
        var downloads = UsageErrorOnFailure(() => ClientSecretsInstaller.FindDownloads(environment.DownloadsDirectory));
        if (downloads.Count == 0)
        {
            throw new CliUsageException(
                $"No client_secret*.json file in {environment.DownloadsDirectory ?? "your Downloads folder"}. In Google Cloud Console, create a Desktop app OAuth client " +
                $"and select Download JSON, then run '{AppInfo.Name} auth init{profileArg}' again, or pass the file: '{AppInfo.Name} auth init <file>{profileArg}'.");
        }

        var newest = downloads[0];
        if (!interactive)
        {
            throw new CliUsageException($"Found {newest.FullName}, but prompts are off. Pass the file to install: '{AppInfo.Name} auth init <file>{profileArg}'.");
        }

        var others = downloads.Count switch
        {
            1 => string.Empty,
            2 => " [grey]1 older client_secret file is there too.[/]",
            var count => $" [grey]{count - 1} older client_secret files are there too.[/]",
        };
        environment.Console.MarkupLine(
            $"Found {Markup.Escape(newest.FullName)}, downloaded {newest.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}.{others}");
        var install = await environment.Console.PromptAsync(ConfirmationPrompts.Create("Install it?", defaultValue: true), cancellationToken).ConfigureAwait(false);
        if (!install)
        {
            environment.Console.MarkupLine($"Nothing was installed. To install another file, pass it: '{AppInfo.Name} auth init <file>{Markup.Escape(profileArg)}'.");
            return null;
        }

        return newest.FullName;
    }

    private static void RenderPermissions(CliEnvironment environment, PermissionReport report, bool dryRun = false)
    {
        var verb = dryRun ? "Would remove" : "Removed";
        foreach (var fix in report.Fixed)
        {
            environment.Console.MarkupLine(
                $"{verb} other users' access to {Markup.Escape(fix.Path)} ({PrivateFile.FormatMode(fix.Before)} → {PrivateFile.FormatMode(fix.After)}).");
        }

        foreach (var warning in report.Warnings)
        {
            environment.ErrorConsole.MarkupLine($"[yellow]warning:[/] {Markup.Escape(warning)}");
        }
    }

    private static void WarnIfClientSecretIsOverridden(CliEnvironment environment, AppPaths paths, ClientSecretsInstaller installer)
    {
        var used = environment.ResolveClientSecret(paths, option: null, installer.Profile ?? ProfileName.Default);
        if (used.Source == ClientSecretSourceKind.EnvironmentVariable)
        {
            environment.ErrorConsole.MarkupLine(
                $"[yellow]warning:[/] {AppInfo.ClientSecretEnvironmentVariable} is set, so {AppInfo.Name} keeps using {Markup.Escape(used.Path)}. Unset it to use the installed file.");
        }
    }

    /// <summary>A bad OAuth client file passed to <c>auth init</c> is invalid input (exit code 2), not an authentication failure.</summary>
    private static T UsageErrorOnFailure<T>(Func<T> action)
    {
        try
        {
            return action();
        }
        catch (ClientSecretsException ex)
        {
            throw new CliUsageException(ex.Message);
        }
    }

    private static Command CreateLogin(CliEnvironment environment)
    {
        var profile = CreateProfileOption();
        var switchProfile = new Option<bool>("--switch")
        {
            Description = "Make the signed-in profile the active profile without asking.",
        };
        var clientSecret = CreateClientSecretOption();
        var uploadOnly = new Option<bool>("--upload-only")
        {
            Description = "Request only youtube.upload (plus read-only account/channel identification) instead of youtube.force-ssl. Covers private uploads and thumbnails only; captions, playlists, and publishing or scheduling require a full sign-in.",
        };
        var force = new Option<bool>("--force")
        {
            Description = "Sign in again even if a sign-in with the requested permissions exists.",
        };
        var timeout = new Option<int>("--timeout")
        {
            Description = "Seconds to wait for the browser sign-in.",
            DefaultValueFactory = _ => (int)LoginInteraction.DefaultTimeout.TotalSeconds,
            HelpName = "seconds",
        };
        timeout.Validators.Add(result =>
        {
            if (result.GetValueOrDefault<int>() is < 10 or > 3600)
            {
                result.AddError("--timeout must be between 10 and 3600 seconds.");
            }
        });

        var command = new Command("login", "Sign in with Google in your browser for a profile. Prompts for a profile name on first sign-in if --profile isn't given; requests youtube.force-ssl plus account identification by default.")
        {
            profile,
            switchProfile,
            uploadOnly,
            force,
            timeout,
            clientSecret,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var paths = environment.ResolveAppPaths();
            var profileStore = new ProfileStore(paths);
            var profileOption = parseResult.GetValue(profile);
            var autoSwitch = parseResult.GetValue(switchProfile);
            var explicitDisplayName = profileOption is null ? null : ProfileName.Validate(profileOption);
            var resolved = environment.TryResolveProfile(paths, profileOption);

            var isUploadOnly = parseResult.GetValue(uploadOnly);
            var forceSignIn = parseResult.GetValue(force);
            var clientSecretOption = parseResult.GetValue(clientSecret);
            var timeoutSpan = TimeSpan.FromSeconds(parseResult.GetValue(timeout));
            IReadOnlyList<string> scopes = isUploadOnly ? [YouTubeScopes.Upload] : [YouTubeScopes.ForceSsl];
            Action<string> warn = warning => environment.ErrorConsole.MarkupLine($"[yellow]warning:[/] {Markup.Escape(warning)}");

            var hadActiveBefore = profileStore.GetActiveProfile() is not null;
            var createdNewFromPrompt = false;

            if (resolved is null)
            {
                var suggested = profileStore.SuggestNewProfileName();
                var chosenName = environment.IsInteractive
                    ? await PromptProfileNameAsync(environment.Console, suggested, mustBeNew: false, profileStore, cancellationToken).ConfigureAwait(false)
                    : suggested;
                resolved = new ResolvedProfile(chosenName, ProfileSource.Option);
                explicitDisplayName = chosenName;
                createdNewFromPrompt = true;
            }

            var hasExistingToken = new ProtectedTokenDataStore(paths.TokensDirectory).HasKey<TokenResponse>(resolved.Key);

            // On a fresh sign-in or --force with an explicit --profile, honor the exact casing the user typed.
            var loginProfileName = explicitDisplayName is not null && (!hasExistingToken || forceSignIn)
                ? explicitDisplayName
                : resolved.Name;

            var resolvedSecret = environment.ResolveClientSecret(paths, clientSecretOption, loginProfileName);
            var connector = environment.ConnectorFactory(paths, resolvedSecret.Path, loginProfileName);

            var interaction = CreateLoginInteraction(environment, timeoutSpan, loginProfileName);
            var result = await connector.LoginAsync(scopes, interaction, forceSignIn, warn, cancellationToken).ConfigureAwait(false);

            var displayName = result.UsedBrowser && explicitDisplayName is not null
                ? explicitDisplayName
                : profileStore.GetDisplayName(loginProfileName);
            if (result.UsedBrowser)
            {
                profileStore.EnsureRegistered(displayName);
                if (explicitDisplayName is not null)
                {
                    profileStore.SetDisplayName(explicitDisplayName);
                }
            }

            var profileLabel = Markup.Escape(displayName);
            if (!result.UsedBrowser)
            {
                environment.Console.MarkupLine(environment.IsInteractive
                    ? $"[green]Already signed in[/] to profile '[bold]{profileLabel}[/]' with {Markup.Escape(FormatScopes(result.GrantedScopes))}."
                    : $"[green]Already signed in[/] to profile '[bold]{profileLabel}[/]' with {Markup.Escape(FormatScopes(result.GrantedScopes))}. Use --force to sign in again.");

                RenderLoginIdentity(environment.Console, result.Identity);

                if (isUploadOnly && result.GrantedScopes.Contains(YouTubeScopes.ForceSsl))
                {
                    environment.Console.MarkupLine(
                        $"[grey]This profile already holds youtube.force-ssl. To narrow permissions to upload-only, run '{AppInfo.Name} auth logout --profile {profileLabel}' first and then '{AppInfo.Name} auth login --upload-only --profile {profileLabel}'.[/]");
                }

                if (environment.IsInteractive)
                {
                    if (profileOption is null && resolved.Source is ProfileSource.ActiveConfig or ProfileSource.Default)
                    {
                        const string CancelChoice = "Cancel (keep current sign-in)";
                        const string AddProfileChoice = "Add a new profile";
                        var reSignInChoice = $"Sign in again for '{displayName}'";

                        var action = await environment.Console.PromptAsync(
                            new SelectionPrompt<string>()
                                .Title("What would you like to do?")
                                .AddChoices(CancelChoice, AddProfileChoice, reSignInChoice),
                            cancellationToken).ConfigureAwait(false);

                        if (action == AddProfileChoice)
                        {
                            var suggested = profileStore.SuggestNewProfileName();
                            var newProfile = await PromptProfileNameAsync(environment.Console, suggested, mustBeNew: true, profileStore, cancellationToken).ConfigureAwait(false);
                            var newSecret = environment.ResolveClientSecret(paths, clientSecretOption, newProfile);
                            var newConnector = environment.ConnectorFactory(paths, newSecret.Path, newProfile);
                            var newInteraction = CreateLoginInteraction(environment, timeoutSpan, newProfile);
                            result = await newConnector.LoginAsync(scopes, newInteraction, forceSignIn: false, warn, cancellationToken).ConfigureAwait(false);
                            profileStore.EnsureRegistered(newProfile);
                            profileStore.SetDisplayName(newProfile);
                            displayName = newProfile;
                            profileLabel = Markup.Escape(displayName);
                            createdNewFromPrompt = true;

                            environment.Console.MarkupLine(
                                $"[green]Signed in[/] to profile '[bold]{profileLabel}[/]' with {Markup.Escape(FormatScopes(result.GrantedScopes))}.");
                            RenderLoginIdentity(environment.Console, result.Identity);
                        }
                        else if (action == reSignInChoice)
                        {
                            var reSignInConnector = environment.ConnectorFactory(paths, resolvedSecret.Path, displayName);
                            var reSignInInteraction = CreateLoginInteraction(environment, timeoutSpan, displayName);
                            result = await reSignInConnector.LoginAsync(scopes, reSignInInteraction, forceSignIn: true, warn, cancellationToken).ConfigureAwait(false);
                            environment.Console.MarkupLine(
                                $"[green]Signed in[/] to profile '[bold]{profileLabel}[/]' with {Markup.Escape(FormatScopes(result.GrantedScopes))}.");
                            RenderLoginIdentity(environment.Console, result.Identity);
                        }
                    }
                    else
                    {
                        var signInAgain = await environment.Console.PromptAsync(
                            ConfirmationPrompts.Create($"Sign in again for profile '{profileLabel}'?", defaultValue: false),
                            cancellationToken).ConfigureAwait(false);
                        if (signInAgain)
                        {
                            var reSignInName = explicitDisplayName ?? displayName;
                            var reSignInConnector = environment.ConnectorFactory(paths, resolvedSecret.Path, reSignInName);
                            var reSignInInteraction = CreateLoginInteraction(environment, timeoutSpan, reSignInName);
                            result = await reSignInConnector.LoginAsync(scopes, reSignInInteraction, forceSignIn: true, warn, cancellationToken).ConfigureAwait(false);
                            if (explicitDisplayName is not null)
                            {
                                profileStore.SetDisplayName(explicitDisplayName);
                                displayName = explicitDisplayName;
                                profileLabel = Markup.Escape(displayName);
                            }

                            environment.Console.MarkupLine(
                                $"[green]Signed in[/] to profile '[bold]{profileLabel}[/]' with {Markup.Escape(FormatScopes(result.GrantedScopes))}.");
                            RenderLoginIdentity(environment.Console, result.Identity);
                        }
                    }
                }
            }
            else
            {
                environment.Console.MarkupLine(
                    $"[green]Signed in[/] to profile '[bold]{profileLabel}[/]' with {Markup.Escape(FormatScopes(result.GrantedScopes))}.");
                RenderLoginIdentity(environment.Console, result.Identity);
            }

            if (!hadActiveBefore)
            {
                profileStore.EnsureRegistered(displayName);
                profileStore.SetActiveProfile(displayName);
                environment.Console.MarkupLine($"[grey]Active profile set to '[bold]{profileLabel}[/]'.[/]");
            }
            else
            {
                var active = profileStore.GetActiveProfile();
                if (active is null || !ProfileName.Equals(displayName, active))
                {
                    var shouldSwitch = autoSwitch;
                    if (!shouldSwitch && environment.IsInteractive)
                    {
                        shouldSwitch = await environment.Console.PromptAsync(
                            ConfirmationPrompts.Create($"Switch active profile to '{profileLabel}'?", defaultValue: false),
                            cancellationToken).ConfigureAwait(false);
                    }

                    if (shouldSwitch)
                    {
                        profileStore.EnsureRegistered(displayName);
                        profileStore.SetActiveProfile(displayName);
                        environment.Console.MarkupLine($"Active profile is now '[bold]{profileLabel}[/]'.");

                        var envProfile = environment.GetEnvironmentVariable(AppInfo.ProfileEnvironmentVariable);
                        if (!string.IsNullOrWhiteSpace(envProfile) && !ProfileName.Equals(envProfile.Trim(), displayName))
                        {
                            environment.ErrorConsole.MarkupLine(
                                $"[yellow]warning:[/] {AppInfo.ProfileEnvironmentVariable} is set to '{Markup.Escape(envProfile)}' in this shell, which overrides the active profile until unset.");
                        }
                    }
                    else if (resolved.Source == ProfileSource.Option || createdNewFromPrompt)
                    {
                        environment.Console.MarkupLine($"[grey]To make '{profileLabel}' the active profile, run '{AppInfo.Name} auth switch --profile {profileLabel}'.[/]");
                    }
                }
            }

            return ExitCodes.Success;
        });

        return command;
    }

    private static async Task<string> PromptProfileNameAsync(
        IAnsiConsole console,
        string suggestedDefault,
        bool mustBeNew,
        ProfileStore profileStore,
        CancellationToken cancellationToken)
    {
        var answer = await console.PromptAsync(
            new TextPrompt<string>("Profile name:")
                .DefaultValue(suggestedDefault)
                .Validate(value =>
                {
                    if (!ProfileName.TryValidate(value, out var displayName, out _, out var error))
                    {
                        return Spectre.Console.ValidationResult.Error($"[red]{Markup.Escape(error)}[/]");
                    }

                    if (mustBeNew && profileStore.Exists(displayName))
                    {
                        return Spectre.Console.ValidationResult.Error($"[red]Profile '{Markup.Escape(profileStore.GetDisplayName(displayName))}' already exists. Choose a new name.[/]");
                    }

                    return Spectre.Console.ValidationResult.Success();
                }),
            cancellationToken).ConfigureAwait(false);

        return ProfileName.Validate(answer);
    }

    private static Command CreateSwitch(CliEnvironment environment)
    {
        var profile = new Option<string>("--profile")
        {
            Description = "The profile name (kebab-case) to make active.",
            HelpName = "name",
            Required = true,
        };

        var command = new Command("switch", "Make an existing profile the active one.")
        {
            profile,
        };

        command.SetAction(async parseResult =>
        {
            var paths = environment.ResolveAppPaths();
            var profileStore = new ProfileStore(paths);
            var target = profileStore.GetDisplayName(parseResult.GetValue(profile)!);

            if (!profileStore.Exists(target))
            {
                var knownList = profileStore.ListProfiles();
                var knownText = knownList.Count == 0
                    ? "No profiles are configured yet."
                    : $"Available profiles: {string.Join(", ", knownList)}.";
                throw new CliUsageException(
                    $"Profile '{target}' doesn't exist. {knownText} Sign in first with '{AppInfo.Name} auth login --profile {target}'.");
            }

            profileStore.SetActiveProfile(target);
            var resolvedSecret = environment.ResolveClientSecret(paths, option: null, target);
            var status = await new GoogleAuthenticator(paths, resolvedSecret.Path, target).GetStatusAsync().ConfigureAwait(false);

            var details = DescribeIdentityInline(status);
            environment.Console.MarkupLine(details is null
                ? $"Active profile is now '[bold]{Markup.Escape(target)}[/]'."
                : $"Active profile is now '[bold]{Markup.Escape(target)}[/]' ({details}).");

            if (!status.SignedIn)
            {
                environment.Console.MarkupLine($"[yellow]Note:[/] profile '{Markup.Escape(target)}' isn't signed in yet. Run '{AppInfo.Name} auth login' to sign in.");
            }

            var envProfile = environment.GetEnvironmentVariable(AppInfo.ProfileEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(envProfile) && !string.Equals(envProfile.Trim(), target, StringComparison.OrdinalIgnoreCase))
            {
                environment.ErrorConsole.MarkupLine(
                    $"[yellow]warning:[/] {AppInfo.ProfileEnvironmentVariable} is set to '{Markup.Escape(envProfile)}' in this shell, which overrides the active profile until unset.");
            }

            return ExitCodes.Success;
        });

        return command;
    }

    private static Command CreateList(CliEnvironment environment)
    {
        var command = new Command("list", "List all profiles, mark the active one, and show sign-in, account, channel, OAuth client, and defaults.");

        command.SetAction(async _ =>
        {
            var paths = environment.ResolveAppPaths();
            var profileStore = new ProfileStore(paths);
            var active = profileStore.GetActiveProfile();
            var profiles = profileStore.ListProfiles();

            if (profiles.Count == 0)
            {
                environment.Console.MarkupLine($"No profiles configured yet. Run '{AppInfo.Name} auth login' to sign in.");
                var env = environment.GetEnvironmentVariable(AppInfo.ProfileEnvironmentVariable);
                if (!string.IsNullOrWhiteSpace(env))
                {
                    environment.Console.MarkupLine(
                        $"[grey]{AppInfo.ProfileEnvironmentVariable} is set to '{Markup.Escape(env)}' in this shell.[/]");
                }

                return ExitCodes.Success;
            }

            var table = new Table()
                .Border(TableBorder.Rounded)
                .AddColumn("Profile")
                .AddColumn("Signed in")
                .AddColumn("Account")
                .AddColumn("Channel")
                .AddColumn("OAuth client")
                .AddColumn("Defaults");

            foreach (var name in profiles)
            {
                var secret = environment.ResolveClientSecret(paths, option: null, name);
                var status = await new GoogleAuthenticator(paths, secret.Path, name).GetStatusAsync().ConfigureAwait(false);
                var defaults = TryLoadDefaults(profileStore, name);

                var isActive = active is not null && ProfileName.Equals(name, active);
                var profileCell = isActive
                    ? $"[green]*[/] [bold]{Markup.Escape(name)}[/]"
                    : $"  {Markup.Escape(name)}";
                var signedInCell = status switch
                {
                    { TokenProblem: not null } => "[red]error[/]",
                    { SignedIn: true } => "[green]yes[/]",
                    _ => "[yellow]no[/]",
                };
                var accountCell = status.SignedIn && !string.IsNullOrWhiteSpace(status.Identity?.AccountEmail)
                    ? Markup.Escape(status.Identity.AccountEmail)
                    : "[grey]-[/]";
                var channelCell = status.SignedIn && status.Identity?.FormatChannel() is { } channel
                    ? Markup.Escape(channel)
                    : "[grey]-[/]";
                var clientCell = DescribeClientSourceShort(secret.Source, status.ClientSecretFound);
                var defaultsCell = defaults is { HasAny: true }
                    ? Markup.Escape(string.Join(", ", defaults.ConfiguredFields()))
                    : "[grey]-[/]";

                table.AddRow(profileCell, signedInCell, accountCell, channelCell, clientCell, defaultsCell);
            }

            environment.Console.Write(table);

            var envProfile = environment.GetEnvironmentVariable(AppInfo.ProfileEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(envProfile))
            {
                environment.Console.MarkupLine(
                    $"[grey]{AppInfo.ProfileEnvironmentVariable} is set to '{Markup.Escape(envProfile)}' in this shell and overrides the active profile (*).[/]");
            }

            return ExitCodes.Success;
        });

        return command;
    }

    private static Command CreateStatus(CliEnvironment environment)
    {
        var profile = CreateProfileOption();
        var clientSecret = CreateClientSecretOption();
        var command = new Command("status", "Show the active (or specified) profile's OAuth client, sign-in state, account, channel, permissions, and upload defaults. Token values are never shown.")
        {
            profile,
            clientSecret,
        };

        command.SetAction(async parseResult =>
        {
            var paths = environment.ResolveAppPaths();
            var profileStore = new ProfileStore(paths);
            var resolved = environment.TryResolveProfile(paths, parseResult.GetValue(profile));
            var active = profileStore.GetActiveProfile();
            var lookupProfile = resolved?.Name ?? ProfileName.Default;
            var resolvedSecret = environment.ResolveClientSecret(paths, parseResult.GetValue(clientSecret), lookupProfile);
            var status = await new GoogleAuthenticator(paths, resolvedSecret.Path, lookupProfile)
                .GetStatusAsync().ConfigureAwait(false);
            var defaults = resolved is null ? null : profileStore.LoadProfile(resolved.Name)?.Defaults;

            var table = new Table().Border(TableBorder.Rounded).HideHeaders().AddColumn("Item").AddColumn("Value");
            table.AddRow("Profile", resolved is null ? "[grey](none)[/]" : DescribeProfileCell(resolved, active));
            table.AddRow("Client secret file", $"{Markup.Escape(status.ClientSecretPath)} [grey]({DescribeClientSourceLong(resolvedSecret.Source)})[/]");
            table.AddRow("OAuth client", status switch
            {
                { ClientSecretFound: false } => "[yellow]not found[/]",
                { ClientSecretProblem: { } problem } => $"[red]{Markup.Escape(problem)}[/]",
                { ClientId: { } clientId } => $"Desktop app client {Markup.Escape(ClientSecretsLoader.DescribeClientId(clientId))}",
                _ => "unknown",
            });
            if (status.ClientSecretFound && !OperatingSystem.IsWindows())
            {
                var installerProfile = resolved is not null && resolvedSecret.Source == ClientSecretSourceKind.ProfileInstalled ? resolved.Name : null;
                table.AddRow("Permissions", DescribePermissions(new ClientSecretsInstaller(paths, environment.GetEnvironmentVariable, installerProfile), status.ClientSecretPath));
            }

            table.AddRow("Token store", $"{Markup.Escape(status.TokenDirectory)} ({ProtectedFile.ProtectionDescription})");
            table.AddRow("Signed in", status switch
            {
                { TokenProblem: { } problem } => $"[red]{Markup.Escape(problem)}[/]",
                { SignedIn: true } => "[green]yes[/]",
                _ => "[yellow]no[/]",
            });

            if (status.SignedIn && resolved is not null)
            {
                var profileFlag = $" --profile {resolved.Name}";
                table.AddRow("Account", !string.IsNullOrWhiteSpace(status.Identity?.AccountEmail)
                    ? Markup.Escape(status.Identity.AccountEmail)
                    : $"[grey](unknown — run '{AppInfo.Name} auth login{Markup.Escape(profileFlag)}' to refresh)[/]");
                table.AddRow("Channel", status.Identity?.FormatChannel() is { } channel
                    ? Markup.Escape(channel)
                    : $"[grey](unknown — run '{AppInfo.Name} auth login{Markup.Escape(profileFlag)}' to refresh)[/]");
                table.AddRow("Granted permissions", Markup.Escape(FormatScopes(status.GrantedScopes)));
                table.AddRow("Refresh token", status.HasRefreshToken ? "present" : "[yellow]missing[/]");
                if (status.AccessTokenExpiresAt is { } expires)
                {
                    table.AddRow("Access token expires", expires.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
                }
            }

            if (resolved is not null)
            {
                table.AddRow("Upload defaults", defaults is { HasAny: true }
                    ? $"{Markup.Escape(string.Join(", ", defaults.ConfiguredFields()))} [grey](run '{AppInfo.Name} defaults{(active is not null && ProfileName.Equals(resolved.Name, active) && resolved.Source != ProfileSource.Option ? string.Empty : $" --profile {Markup.Escape(resolved.Name)}")}' for values)[/]"
                    : "[grey](none)[/]");
            }

            environment.Console.Write(table);
            environment.Console.MarkupLine(resolved is null
                ? $"[grey]No profiles configured yet. Run '{AppInfo.Name} auth login' to create one and sign in.[/]"
                : $"[grey]To see all profiles, run '{AppInfo.Name} auth list'. To check another profile, run '{AppInfo.Name} auth status --profile <name>'.[/]");
            return ExitCodes.Success;
        });

        return command;
    }

    private static Command CreateLogout(CliEnvironment environment)
    {
        var profile = CreateProfileOption();
        var all = new Option<bool>("--all")
        {
            Description = "Sign out of all signed-in profiles at once. Can't be combined with --profile.",
        };
        var noRevoke = new Option<bool>("--no-revoke")
        {
            Description = "Only delete the local token(s); don't revoke grants at Google.",
        };
        var dryRun = new Option<bool>("--dry-run")
        {
            Description = "Show which profile(s) would be signed out without revoking grants or deleting tokens.",
        };
        var clientSecret = CreateClientSecretOption();

        var command = new Command("logout", "Revoke the grant at Google and delete the local token for one profile, or for all profiles with --all.")
        {
            profile,
            all,
            noRevoke,
            dryRun,
            clientSecret,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var profileOption = parseResult.GetValue(profile);
            var signOutAll = parseResult.GetValue(all);
            var revoke = !parseResult.GetValue(noRevoke);
            var isDryRun = parseResult.GetValue(dryRun);
            var clientSecretOption = parseResult.GetValue(clientSecret);

            if (signOutAll && profileOption is not null)
            {
                throw new CliUsageException("Use either --profile or --all, not both.");
            }

            var paths = environment.ResolveAppPaths();
            Action<string> warn = warning => environment.ErrorConsole.MarkupLine($"[yellow]warning:[/] {Markup.Escape(warning)}");

            if (signOutAll)
            {
                var profileStore = new ProfileStore(paths);
                var tokenStore = new ProtectedTokenDataStore(paths.TokensDirectory);
                var knownProfiles = profileStore.ListProfiles();

                if (isDryRun)
                {
                    var wouldSignOut = knownProfiles
                        .Where(name => tokenStore.HasKey<TokenResponse>(ProfileName.Normalize(name)))
                        .ToList();
                    var orphanCount = tokenStore.CountOrphans<TokenResponse>(knownProfiles.Select(ProfileName.Normalize));
                    if (wouldSignOut.Count == 0 && orphanCount == 0)
                    {
                        environment.Console.MarkupLine("Not signed in to any profile; nothing to do.");
                    }
                    else
                    {
                        var revokeSuffix = revoke ? " and revoke access at Google" : string.Empty;
                        if (wouldSignOut.Count > 0)
                        {
                            var noun = wouldSignOut.Count == 1 ? "profile" : "profiles";
                            environment.Console.MarkupLine(
                                $"Would sign out of {wouldSignOut.Count} {noun} ({Markup.Escape(string.Join(", ", wouldSignOut))}){revokeSuffix}.");
                        }

                        if (orphanCount > 0)
                        {
                            environment.Console.MarkupLine($"Would delete {orphanCount} stored token(s).");
                        }
                    }

                    environment.Console.MarkupLine("[blue]Dry run:[/] nothing was changed.");
                    return ExitCodes.Success;
                }

                var signedOut = new List<string>();
                foreach (var name in knownProfiles)
                {
                    if (!tokenStore.HasKey<TokenResponse>(ProfileName.Normalize(name)))
                    {
                        continue;
                    }

                    var resolvedSecret = environment.ResolveClientSecret(paths, clientSecretOption, name);
                    var authenticator = new GoogleAuthenticator(paths, resolvedSecret.Path, name);
                    if (await authenticator.SignOutAsync(revoke, warn, cancellationToken).ConfigureAwait(false))
                    {
                        signedOut.Add(name);
                    }
                }

                // Sweep any orphan token files that weren't linked to a known profile directory.
                var orphanDeleted = tokenStore.DeleteAll();
                if (signedOut.Count == 0 && orphanDeleted == 0)
                {
                    environment.Console.MarkupLine("Not signed in to any profile; nothing to do.");
                    return ExitCodes.Success;
                }

                var liveRevokeSuffix = revoke ? " and revoked access at Google" : string.Empty;
                if (signedOut.Count > 0)
                {
                    var noun = signedOut.Count == 1 ? "profile" : "profiles";
                    environment.Console.MarkupLine(
                        $"Signed out of {signedOut.Count} {noun} ({Markup.Escape(string.Join(", ", signedOut))}){liveRevokeSuffix}.");
                }
                else
                {
                    environment.Console.MarkupLine($"Deleted {orphanDeleted} stored token(s).");
                }

                return ExitCodes.Success;
            }

            var resolved = environment.TryResolveProfile(paths, profileOption);
            if (resolved is null)
            {
                environment.Console.MarkupLine("Not signed in; nothing to do.");
                if (isDryRun)
                {
                    environment.Console.MarkupLine("[blue]Dry run:[/] nothing was changed.");
                }

                return ExitCodes.Success;
            }

            if (isDryRun)
            {
                var hasToken = new ProtectedTokenDataStore(paths.TokensDirectory).HasKey<TokenResponse>(resolved.Key);
                environment.Console.MarkupLine(hasToken
                    ? $"Would sign out of profile '{Markup.Escape(resolved.Name)}'{(revoke ? " and revoke access at Google" : string.Empty)}."
                    : $"Not signed in for profile '{Markup.Escape(resolved.Name)}'; nothing to do.");
                environment.Console.MarkupLine("[blue]Dry run:[/] nothing was changed.");
                return ExitCodes.Success;
            }

            var secret = environment.ResolveClientSecret(paths, clientSecretOption, resolved.Name);
            var single = new GoogleAuthenticator(paths, secret.Path, resolved.Name);
            var existed = await single.SignOutAsync(revoke, warn, cancellationToken).ConfigureAwait(false);

            environment.Console.MarkupLine(existed
                ? $"Signed out of profile '{Markup.Escape(resolved.Name)}'{(revoke ? " and revoked access at Google" : string.Empty)}."
                : $"Not signed in for profile '{Markup.Escape(resolved.Name)}'; nothing to do.");
            return ExitCodes.Success;
        });

        return command;
    }

    private static Command CreateRemove(CliEnvironment environment)
    {
        var profile = new Option<string>("--profile")
        {
            Description = "The profile name (kebab-case) to remove.",
            HelpName = "name",
            Required = true,
        };
        var force = new Option<bool>("--force")
        {
            Description = "Remove the profile without asking for confirmation.",
        };
        var noRevoke = new Option<bool>("--no-revoke")
        {
            Description = "Only delete the local token; don't revoke the grant at Google.",
        };
        var noInput = new Option<bool>("--no-input")
        {
            Description = "Never prompt. Requires --force.",
        };
        var dryRun = new Option<bool>("--dry-run")
        {
            Description = "Show what would be removed for this profile without revoking grants or deleting files.",
        };
        var clientSecret = CreateClientSecretOption();

        var command = new Command("remove", "Remove a profile, revoking its sign-in and deleting its local token, upload defaults, saved upload progress, and profile-specific OAuth client.")
        {
            profile,
            force,
            noRevoke,
            noInput,
            dryRun,
            clientSecret,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var paths = environment.ResolveAppPaths();
            var profileStore = new ProfileStore(paths);
            var target = profileStore.GetDisplayName(parseResult.GetValue(profile)!);

            if (!profileStore.Exists(target))
            {
                var knownList = profileStore.ListProfiles();
                var knownText = knownList.Count == 0
                    ? "No profiles are configured."
                    : $"Available profiles: {string.Join(", ", knownList)}.";
                throw new CliUsageException($"Profile '{target}' doesn't exist. {knownText}");
            }

            var isForce = parseResult.GetValue(force);
            var revoke = !parseResult.GetValue(noRevoke);
            var isDryRun = parseResult.GetValue(dryRun);
            var interactive = environment.IsInteractive && !parseResult.GetValue(noInput);

            if (isDryRun)
            {
                var preview = profileStore.PreviewDeleteProfile(target);
                var hasSignIn = new ProtectedTokenDataStore(paths.TokensDirectory).HasKey<TokenResponse>(ProfileName.Normalize(target));
                environment.Console.MarkupLine(
                    $"Would remove profile '[bold]{Markup.Escape(target)}[/]'{(hasSignIn && revoke ? " and revoke access at Google" : string.Empty)}.");

                var items = new List<string>();
                if (hasSignIn)
                {
                    items.Add("local sign-in token");
                }

                if (preview.HasDefaults)
                {
                    items.Add("upload defaults");
                }

                if (preview.HasProfileClientSecret)
                {
                    items.Add("profile-specific OAuth client");
                }

                if (preview.SavedProgressCount > 0)
                {
                    items.Add($"{preview.SavedProgressCount} saved upload progress file{(preview.SavedProgressCount == 1 ? string.Empty : "s")}");
                }

                if (items.Count > 0)
                {
                    environment.Console.MarkupLine($"Would delete: {Markup.Escape(string.Join(", ", items))}.");
                }

                if (preview.WasActive)
                {
                    environment.Console.MarkupLine(preview.NewActiveProfile is { } next
                        ? $"Active profile would switch to '[bold]{Markup.Escape(next)}[/]'."
                        : "No profiles would remain.");
                }

                if (!isForce)
                {
                    environment.Console.MarkupLine("[yellow]Note:[/] Removing a profile requires confirmation (or --force without prompts).");
                }

                var dryEnvProfile = environment.GetEnvironmentVariable(AppInfo.ProfileEnvironmentVariable);
                if (!string.IsNullOrWhiteSpace(dryEnvProfile) && ProfileName.Equals(dryEnvProfile.Trim(), target))
                {
                    environment.ErrorConsole.MarkupLine(
                        $"[yellow]warning:[/] {AppInfo.ProfileEnvironmentVariable} is set to '{Markup.Escape(dryEnvProfile)}' in this shell. Unset it or point it to another profile after removing.");
                }

                environment.Console.MarkupLine("[blue]Dry run:[/] nothing was removed.");
                return ExitCodes.Success;
            }

            if (!isForce)
            {
                if (!interactive)
                {
                    throw new CliUsageException($"Refusing to remove profile '{target}' without confirmation because prompts are off. Run again with --force.");
                }

                environment.Console.MarkupLine(
                    $"[yellow]Removing profile '{Markup.Escape(target)}'[/] deletes its local sign-in, upload defaults, saved upload progress, and any profile-specific OAuth client.");
                var confirmed = await environment.Console.PromptAsync(
                    ConfirmationPrompts.Create($"Remove profile '{Markup.Escape(target)}'?", defaultValue: false),
                    cancellationToken).ConfigureAwait(false);
                if (!confirmed)
                {
                    environment.Console.MarkupLine("Nothing was removed.");
                    return ExitCodes.Error;
                }
            }

            // Resolve client_secret before deleting the profile folder so a per-profile client can still revoke the token.
            var secret = environment.ResolveClientSecret(paths, parseResult.GetValue(clientSecret), target);
            var authenticator = new GoogleAuthenticator(paths, secret.Path, target);
            var signedOut = await authenticator.SignOutAsync(
                revoke,
                warning => environment.ErrorConsole.MarkupLine($"[yellow]warning:[/] {Markup.Escape(warning)}"),
                cancellationToken).ConfigureAwait(false);

            var deletion = profileStore.DeleteProfile(target);
            environment.Console.MarkupLine(
                $"Removed profile '[bold]{Markup.Escape(target)}[/]'{(signedOut && revoke ? " and revoked access at Google" : string.Empty)}.");
            if (deletion.WasActive)
            {
                environment.Console.MarkupLine(deletion.NewActiveProfile is { } next
                    ? $"Active profile switched to '[bold]{Markup.Escape(next)}[/]'."
                    : "No profiles remain.");
            }

            var envProfile = environment.GetEnvironmentVariable(AppInfo.ProfileEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(envProfile) && ProfileName.Equals(envProfile.Trim(), target))
            {
                environment.ErrorConsole.MarkupLine(
                    $"[yellow]warning:[/] {AppInfo.ProfileEnvironmentVariable} is still set to '{Markup.Escape(envProfile)}' in this shell. Unset it or point it to another profile.");
            }

            return ExitCodes.Success;
        });

        return command;
    }

    internal static LoginInteraction CreateLoginInteraction(CliEnvironment environment, TimeSpan timeout, string profile = ProfileName.Default) => new(
        timeout,
        notice =>
        {
            var console = environment.Console;
            if (notice.ExtendsExistingSignIn && notice.NewScopes.Count > 0)
            {
                console.MarkupLine($"[yellow]This needs an additional permission:[/] {Markup.Escape(FormatScopes(notice.NewScopes))}.");
            }

            console.MarkupLine($"Opening your browser to sign in with Google for profile '[bold]{Markup.Escape(profile)}[/]'. Requested permissions: {Markup.Escape(FormatScopes(notice.RequestedScopes))}.");
            foreach (var scope in notice.RequestedScopes)
            {
                console.MarkupLine($"  [grey]{Markup.Escape(YouTubeScopes.ShortName(scope))}: {Markup.Escape(DescribeScope(scope))}[/]");
            }

            console.MarkupLine($"[grey]Waiting up to {timeout.TotalMinutes:0.#} minutes. Press Ctrl+C to cancel.[/]");
        },
        url =>
        {
            environment.Console.MarkupLine("[grey]If the browser doesn't open, visit this URL:[/]");
            environment.Console.WriteLine(url);
        });

    internal static string FormatScopes(IEnumerable<string> scopes)
    {
        var names = scopes.Select(YouTubeScopes.ShortName).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        return names.Count == 0 ? "(none)" : string.Join(", ", names);
    }

    internal static string DescribeScope(string scope) => YouTubeScopes.Normalize(scope) switch
    {
        YouTubeScopes.Upload => "upload videos and set thumbnails",
        YouTubeScopes.ReadOnly => "read your YouTube channel name and handle",
        YouTubeScopes.ForceSsl => "upload videos, set thumbnails, read your channel, add captions and playlists, and change privacy or schedule",
        YouTubeScopes.OpenId => "identify your Google account",
        YouTubeScopes.Email => "read your Google account email address",
        var other => other,
    };

    /// <summary>"owner-only", or which entries other users can access and how to fix it.</summary>
    private static string DescribePermissions(ClientSecretsInstaller installer, string clientSecretPath)
    {
        var loose = installer.FindLoosePermissions(clientSecretPath);
        if (loose.Count == 0)
        {
            return "[green]owner-only[/]";
        }

        var entries = string.Join(", ", loose.Select(entry => $"{Markup.Escape(entry.Path)} is {PrivateFile.FormatMode(entry.Mode)}"));
        var fix = installer.IsInstalledPath(clientSecretPath)
            ? installer.Profile is null ? $"'{AppInfo.Name} auth init'" : $"'{AppInfo.Name} auth init --profile {Markup.Escape(installer.Profile)}'"
            : $"'chmod 600 {Markup.Escape(Path.GetFullPath(clientSecretPath))}'";
        return $"[yellow]Other users have access: {entries}.[/] To fix this, run {fix}.";
    }

    private static string DescribeProfileCell(ResolvedProfile resolved, string? activeProfile)
    {
        var name = $"[bold]{Markup.Escape(resolved.Name)}[/]";
        var isActive = activeProfile is not null && ProfileName.Equals(resolved.Name, activeProfile);
        return resolved.Source switch
        {
            ProfileSource.Option when isActive => $"{name} [grey](active, from --profile)[/]",
            ProfileSource.Option => $"{name} [grey](from --profile)[/]",
            ProfileSource.EnvironmentVariable => $"{name} [grey](from {AppInfo.ProfileEnvironmentVariable})[/]",
            _ => $"{name} [grey](active)[/]",
        };
    }

    private static string DescribeClientSourceLong(ClientSecretSourceKind source) => source switch
    {
        ClientSecretSourceKind.ExplicitOption => "from --client-secret",
        ClientSecretSourceKind.EnvironmentVariable => $"from {AppInfo.ClientSecretEnvironmentVariable}",
        ClientSecretSourceKind.ProfileInstalled => "profile-specific",
        _ => "shared",
    };

    private static string DescribeClientSourceShort(ClientSecretSourceKind source, bool found)
    {
        var label = source switch
        {
            ClientSecretSourceKind.ProfileInstalled => "profile",
            ClientSecretSourceKind.EnvironmentVariable => "env",
            ClientSecretSourceKind.ExplicitOption => "option",
            _ => "shared",
        };
        return found ? label : $"[yellow]{label} (missing)[/]";
    }

    private static void RenderLoginIdentity(IAnsiConsole console, ProfileIdentity? identity)
    {
        if (identity?.AccountEmail is { } email)
        {
            console.MarkupLine($"Account: {Markup.Escape(email)}");
        }

        if (identity?.FormatChannel() is { } channel)
        {
            console.MarkupLine($"Channel: {Markup.Escape(channel)}");
        }
    }

    private static string? DescribeIdentityInline(AuthStatus status)
    {
        if (!status.SignedIn || status.Identity is null)
        {
            return null;
        }

        var parts = new List<string>();
        if (status.Identity.FormatChannel() is { } channel)
        {
            parts.Add(Markup.Escape(channel));
        }

        if (!string.IsNullOrWhiteSpace(status.Identity.AccountEmail))
        {
            parts.Add(Markup.Escape(status.Identity.AccountEmail));
        }

        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    private static ProfileUploadDefaults? TryLoadDefaults(ProfileStore store, string profile)
    {
        try
        {
            return store.LoadProfile(profile)?.Defaults;
        }
        catch (ProfileException)
        {
            return null;
        }
    }
}
