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
        var command = new Command("auth", "Sign in with Google, check the sign-in, or sign out.")
        {
            CreateLogin(environment),
            CreateStatus(environment),
            CreateLogout(environment),
        };
        return command;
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
            clientSecret,
            forceSsl,
            force,
            timeout,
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
            var status = await CreateAuthenticator(environment, parseResult.GetValue(clientSecret)).GetStatusAsync().ConfigureAwait(false);

            var table = new Table().Border(TableBorder.Rounded).HideHeaders().AddColumn("Item").AddColumn("Value");
            table.AddRow("Client secret file", Markup.Escape(status.ClientSecretPath));
            table.AddRow("OAuth client", status switch
            {
                { ClientSecretFound: false } => "[yellow]not found[/]",
                { ClientSecretProblem: { } problem } => $"[red]{Markup.Escape(problem)}[/]",
                { ClientId: { } clientId } => $"Desktop app client {Markup.Escape(ClientSecretsLoader.DescribeClientId(clientId))}",
                _ => "unknown",
            });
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
            clientSecret,
            noRevoke,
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

    private static GoogleAuthenticator CreateAuthenticator(CliEnvironment environment, string? clientSecretOption)
    {
        var paths = environment.ResolveAppPaths();
        return new GoogleAuthenticator(paths, environment.ResolveClientSecretPath(paths, clientSecretOption));
    }
}
