using System.CommandLine;
using System.Globalization;
using Spectre.Console;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Cli.Commands;

internal static class AuthCommands
{
    public static Option<string?> CreateClientSecretOption() => new("--client-secret")
    {
        Description = $"Path to the OAuth client file (client_secret.json) of a Desktop app client. Defaults to {AppInfo.ClientSecretEnvironmentVariable}, then ~/{AppInfo.AppFolderName}/client_secret.json.",
        HelpName = "path",
    };

    public static Command Create(CliEnvironment environment)
    {
        var command = new Command("auth", "Install the OAuth client file, sign in with Google, check the sign-in, or sign out.")
        {
            CreateInit(environment),
            CreateLogin(environment),
            CreateStatus(environment),
            CreateLogout(environment),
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
        var keep = new Option<bool>("--keep")
        {
            Description = "Keep the downloaded file. By default it's deleted once it's installed.",
        };
        var force = new Option<bool>("--force")
        {
            Description = "Replace an installed OAuth client that has a different client ID without asking. Its local sign-in is deleted.",
        };
        var noInput = new Option<bool>("--no-input")
        {
            Description = "Never prompt. The file is then required unless a client is already installed.",
        };

        var command = new Command("init", $"Install the OAuth client file you downloaded as ~/{AppInfo.AppFolderName}/client_secret.json, readable only by you, and delete the download.")
        {
            file,
            keep,
            force,
            noInput,
        };

        command.SetAction((parseResult, cancellationToken) => InitAsync(
            environment,
            parseResult.GetValue(file),
            parseResult.GetValue(keep),
            parseResult.GetValue(force),
            environment.IsInteractive && !parseResult.GetValue(noInput),
            cancellationToken));

        return command;
    }

    private static async Task<int> InitAsync(CliEnvironment environment, string? file, bool keep, bool force, bool interactive, CancellationToken cancellationToken)
    {
        var console = environment.Console;
        var paths = environment.ResolveAppPaths();
        var installer = new ClientSecretsInstaller(paths, environment.GetEnvironmentVariable);

        string sourcePath;
        if (file is not null)
        {
            sourcePath = environment.ResolvePath(file);
        }
        else if (installer.IsInstalled)
        {
            return FixInstalledClient(environment, paths, installer);
        }
        else if (await PickDownloadAsync(environment, interactive, cancellationToken).ConfigureAwait(false) is { } picked)
        {
            sourcePath = picked;
        }
        else
        {
            return ExitCodes.Error;
        }

        using var source = UsageErrorOnFailure(() => installer.ReadSource(sourcePath));
        var change = installer.Compare(source, out var previousClientId);
        if (change == ClientSecretsChange.Replaced && previousClientId is not null && !force)
        {
            if (!interactive)
            {
                throw new CliUsageException(
                    $"A different OAuth client ({ClientSecretsLoader.DescribeClientId(previousClientId)}) is installed. Run again with --force to replace it; its local sign-in is deleted.");
            }

            console.MarkupLine(
                $"[yellow]A different OAuth client is installed:[/] {Markup.Escape(ClientSecretsLoader.DescribeClientId(previousClientId))}. Replacing it deletes your local sign-in. " +
                $"To also revoke access at Google, answer no and run '{AppInfo.Name} auth logout' first.");
            var replace = await console.PromptAsync(
                new ConfirmationPrompt($"Replace it with {Markup.Escape(ClientSecretsLoader.DescribeClientId(source.ClientId))}?") { DefaultValue = false },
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
        console.MarkupLine(result.Change switch
        {
            ClientSecretsChange.Installed => $"[green]Installed[/] the OAuth client {client} as {location}.",
            ClientSecretsChange.Unchanged => $"The OAuth client {client} is already installed as {location}.",
            ClientSecretsChange.Updated => $"[green]Updated[/] the client secret of the OAuth client {client} in {location}. Your sign-in still works.",
            _ when previousClientId is null => $"[green]Replaced[/] the unreadable OAuth client file with the OAuth client {client} in {location}.",
            _ => $"[green]Replaced[/] the OAuth client {Markup.Escape(ClientSecretsLoader.DescribeClientId(previousClientId))} with {client} in {location}.",
        });

        if (result.SignInRemoved)
        {
            console.MarkupLine("Deleted the local sign-in, which belonged to the previous client.");
        }

        RenderPermissions(environment, result.Permissions);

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
            console.MarkupLine($"Next, sign in with '{AppInfo.Name} auth login'.");
        }

        return ExitCodes.Success;
    }

    private static int FixInstalledClient(CliEnvironment environment, AppPaths paths, ClientSecretsInstaller installer)
    {
        var report = installer.FixPermissions();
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

        RenderPermissions(environment, report);
        if (report.Fixed.Count == 0 && report.Warnings.Count == 0 && !OperatingSystem.IsWindows())
        {
            environment.Console.MarkupLine("Its permissions are already owner-only.");
        }

        WarnIfClientSecretIsOverridden(environment, paths, installer);
        if (problem is not null)
        {
            throw new CliUsageException($"{problem} Install the file you downloaded with '{AppInfo.Name} auth init <file>'.");
        }

        environment.Console.MarkupLine($"[grey]To install a different client, pass the file you downloaded: '{AppInfo.Name} auth init <file>'.[/]");
        return ExitCodes.Success;
    }

    /// <summary>Offers the newest downloaded OAuth client file. Returns <see langword="null"/> when the offer is declined.</summary>
    private static async Task<string?> PickDownloadAsync(CliEnvironment environment, bool interactive, CancellationToken cancellationToken)
    {
        var downloads = UsageErrorOnFailure(() => ClientSecretsInstaller.FindDownloads(environment.DownloadsDirectory));
        if (downloads.Count == 0)
        {
            throw new CliUsageException(
                $"No client_secret*.json file in {environment.DownloadsDirectory ?? "your Downloads folder"}. In Google Cloud Console, create a Desktop app OAuth client " +
                $"and select Download JSON, then run '{AppInfo.Name} auth init' again, or pass the file: '{AppInfo.Name} auth init <file>'.");
        }

        var newest = downloads[0];
        if (!interactive)
        {
            throw new CliUsageException($"Found {newest.FullName}, but prompts are off. Pass the file to install: '{AppInfo.Name} auth init <file>'.");
        }

        var others = downloads.Count switch
        {
            1 => string.Empty,
            2 => " [grey]1 older client_secret file is there too.[/]",
            var count => $" [grey]{count - 1} older client_secret files are there too.[/]",
        };
        environment.Console.MarkupLine(
            $"Found {Markup.Escape(newest.FullName)}, downloaded {newest.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}.{others}");
        var install = await environment.Console.PromptAsync(new ConfirmationPrompt("Install it?") { DefaultValue = true }, cancellationToken).ConfigureAwait(false);
        if (!install)
        {
            environment.Console.MarkupLine($"Nothing was installed. To install another file, pass it: '{AppInfo.Name} auth init <file>'.");
            return null;
        }

        return newest.FullName;
    }

    private static void RenderPermissions(CliEnvironment environment, PermissionReport report)
    {
        foreach (var fix in report.Fixed)
        {
            environment.Console.MarkupLine(
                $"Removed other users' access to {Markup.Escape(fix.Path)} ({PrivateFile.FormatMode(fix.Before)} → {PrivateFile.FormatMode(fix.After)}).");
        }

        foreach (var warning in report.Warnings)
        {
            environment.ErrorConsole.MarkupLine($"[yellow]warning:[/] {Markup.Escape(warning)}");
        }
    }

    private static void WarnIfClientSecretIsOverridden(CliEnvironment environment, AppPaths paths, ClientSecretsInstaller installer)
    {
        var used = environment.ResolveClientSecretPath(paths, option: null);
        if (!installer.IsInstalledPath(used))
        {
            environment.ErrorConsole.MarkupLine(
                $"[yellow]warning:[/] {AppInfo.ClientSecretEnvironmentVariable} is set, so {AppInfo.Name} keeps using {Markup.Escape(used)}. Unset it to use the installed file.");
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
        var clientSecret = CreateClientSecretOption();
        var forceSsl = new Option<bool>("--force-ssl")
        {
            Description = "Also grant youtube.force-ssl, which captions, playlists, and publishing or scheduling need. Without it, only youtube.upload is requested.",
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

        var command = new Command("login", "Sign in with Google in your browser. Requests only youtube.upload unless --force-ssl is given.")
        {
            forceSsl,
            force,
            timeout,
            clientSecret,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var authenticator = CreateAuthenticator(environment, parseResult.GetValue(clientSecret));
            IReadOnlyList<string> scopes = parseResult.GetValue(forceSsl) ? [YouTubeScopes.Upload, YouTubeScopes.ForceSsl] : [YouTubeScopes.Upload];

            var usedBrowser = false;
            var defaults = CreateLoginInteraction(environment, TimeSpan.FromSeconds(parseResult.GetValue(timeout)));
            var interaction = defaults with
            {
                BeforeBrowser = notice =>
                {
                    usedBrowser = true;
                    defaults.BeforeBrowser(notice);
                },
            };

            var credential = await authenticator.AuthorizeAsync(scopes, interaction, parseResult.GetValue(force), cancellationToken).ConfigureAwait(false);
            var granted = YouTubeScopes.Parse(credential.Token.Scope);

            environment.Console.MarkupLine(usedBrowser
                ? $"[green]Signed in[/] with {FormatScopes(granted)}."
                : $"[green]Already signed in[/] with {FormatScopes(granted)}. Use --force to sign in again.");
            return ExitCodes.Success;
        });

        return command;
    }

    private static Command CreateStatus(CliEnvironment environment)
    {
        var clientSecret = CreateClientSecretOption();
        var command = new Command("status", "Show the OAuth client file, whether you're signed in, and the granted permissions. Token values are never shown.")
        {
            clientSecret,
        };

        command.SetAction(async parseResult =>
        {
            var paths = environment.ResolveAppPaths();
            var status = await new GoogleAuthenticator(paths, environment.ResolveClientSecretPath(paths, parseResult.GetValue(clientSecret)))
                .GetStatusAsync().ConfigureAwait(false);

            var table = new Table().Border(TableBorder.Rounded).HideHeaders().AddColumn("Item").AddColumn("Value");
            table.AddRow("Client secret file", Markup.Escape(status.ClientSecretPath));
            table.AddRow("OAuth client", status switch
            {
                { ClientSecretFound: false } => "[yellow]not found[/]",
                { ClientSecretProblem: { } problem } => $"[red]{Markup.Escape(problem)}[/]",
                { ClientId: { } clientId } => $"Desktop app client {Markup.Escape(ClientSecretsLoader.DescribeClientId(clientId))}",
                _ => "unknown",
            });
            if (status.ClientSecretFound && !OperatingSystem.IsWindows())
            {
                table.AddRow("Permissions", DescribePermissions(new ClientSecretsInstaller(paths, environment.GetEnvironmentVariable), status.ClientSecretPath));
            }

            table.AddRow("Token store", $"{Markup.Escape(status.TokenDirectory)} ({ProtectedFile.ProtectionDescription})");
            table.AddRow("Signed in", status switch
            {
                { TokenProblem: { } problem } => $"[red]{Markup.Escape(problem)}[/]",
                { SignedIn: true } => "[green]yes[/]",
                _ => "[yellow]no[/]",
            });

            if (status.SignedIn)
            {
                table.AddRow("Granted permissions", Markup.Escape(FormatScopes(status.GrantedScopes)));
                table.AddRow("Refresh token", status.HasRefreshToken ? "present" : "[yellow]missing[/]");
                if (status.AccessTokenExpiresAt is { } expires)
                {
                    table.AddRow("Access token expires", expires.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
                }
            }

            environment.Console.Write(table);
            return ExitCodes.Success;
        });

        return command;
    }

    private static Command CreateLogout(CliEnvironment environment)
    {
        var clientSecret = CreateClientSecretOption();
        var noRevoke = new Option<bool>("--no-revoke")
        {
            Description = "Only delete the local token; don't revoke the grant at Google.",
        };

        var command = new Command("logout", "Revoke the grant at Google and delete the local token.")
        {
            noRevoke,
            clientSecret,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var authenticator = CreateAuthenticator(environment, parseResult.GetValue(clientSecret));
            var revoke = !parseResult.GetValue(noRevoke);
            var existed = await authenticator.SignOutAsync(
                revoke,
                warning => environment.ErrorConsole.MarkupLine($"[yellow]warning:[/] {Markup.Escape(warning)}"),
                cancellationToken).ConfigureAwait(false);

            environment.Console.MarkupLine(existed
                ? $"Signed out{(revoke ? " and revoked access at Google" : string.Empty)}."
                : "Not signed in; nothing to do.");
            return ExitCodes.Success;
        });

        return command;
    }

    internal static LoginInteraction CreateLoginInteraction(CliEnvironment environment, TimeSpan timeout) => new(
        timeout,
        notice =>
        {
            var console = environment.Console;
            if (notice.ExtendsExistingSignIn && notice.NewScopes.Count > 0)
            {
                console.MarkupLine($"[yellow]This needs an additional permission:[/] {Markup.Escape(FormatScopes(notice.NewScopes))}.");
            }

            console.MarkupLine($"Opening your browser to sign in with Google. Requested permissions: {Markup.Escape(FormatScopes(notice.RequestedScopes))}.");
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
        var names = scopes.Select(YouTubeScopes.ShortName).Order(StringComparer.Ordinal).ToList();
        return names.Count == 0 ? "(none)" : string.Join(", ", names);
    }

    internal static string DescribeScope(string scope) => scope switch
    {
        YouTubeScopes.Upload => "upload videos and set thumbnails",
        YouTubeScopes.ForceSsl => "add captions, add to playlists, and change privacy or schedule",
        _ => scope,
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
            ? $"'{AppInfo.Name} auth init'"
            : $"'chmod 600 {Markup.Escape(Path.GetFullPath(clientSecretPath))}'";
        return $"[yellow]Other users have access: {entries}.[/] To fix this, run {fix}.";
    }

    private static GoogleAuthenticator CreateAuthenticator(CliEnvironment environment, string? clientSecretOption)
    {
        var paths = environment.ResolveAppPaths();
        return new GoogleAuthenticator(paths, environment.ResolveClientSecretPath(paths, clientSecretOption));
    }
}
