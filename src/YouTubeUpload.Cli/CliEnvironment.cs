using Spectre.Console;
using YouTubeUpload.Core.Api;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;
using YouTubeUpload.Cli.Interactive;

namespace YouTubeUpload.Cli;

/// <summary>Connects to YouTube with the scopes a run needs.</summary>
public interface IYouTubeConnector
{
    Task<AuthStatus> GetStatusAsync();

    /// <param name="interaction">How to sign in through the browser, or <see langword="null"/> to fail instead.</param>
    Task<IYouTubeClient> ConnectAsync(IReadOnlySet<string> scopes, LoginInteraction? interaction, CancellationToken cancellationToken);
}

internal sealed class GoogleYouTubeConnector(GoogleAuthenticator authenticator) : IYouTubeConnector
{
    public Task<AuthStatus> GetStatusAsync() => authenticator.GetStatusAsync();

    public async Task<IYouTubeClient> ConnectAsync(IReadOnlySet<string> scopes, LoginInteraction? interaction, CancellationToken cancellationToken)
    {
        var credential = await authenticator.AuthorizeAsync(scopes, interaction, forceSignIn: false, cancellationToken).ConfigureAwait(false);
        return GoogleYouTubeClient.Create(credential);
    }
}

/// <summary>Everything the commands touch outside the process: consoles, environment, clock, and services.</summary>
public sealed class CliEnvironment
{
    /// <summary>Human-readable output (stdout).</summary>
    public required IAnsiConsole Console { get; init; }

    /// <summary>Errors and warnings (stderr).</summary>
    public required IAnsiConsole ErrorConsole { get; init; }

    /// <summary>Raw stdout, for machine-readable output such as the JSON Schema and help.</summary>
    public required TextWriter Output { get; init; }

    /// <summary>Raw stderr, for parse errors.</summary>
    public required TextWriter Error { get; init; }

    /// <summary>Whether standard input and output are an interactive terminal, so prompts are possible.</summary>
    public required bool IsInteractive { get; init; }

    public required string CurrentDirectory { get; init; }

    public required TimeProvider TimeProvider { get; init; }

    public required Func<string, string?> GetEnvironmentVariable { get; init; }

    public required Func<AppPaths, string, IYouTubeConnector> ConnectorFactory { get; init; }

    public required IDescriptionEditor DescriptionEditor { get; init; }

    /// <summary>The user's Downloads folder, where <c>auth init</c> looks for a downloaded OAuth client file, or <see langword="null"/>.</summary>
    public string? DownloadsDirectory { get; init; }

    public static CliEnvironment CreateDefault()
    {
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(System.Console.Out) });
        var errorConsole = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(System.Console.Error) });

        return new CliEnvironment
        {
            Console = console,
            ErrorConsole = errorConsole,
            Output = System.Console.Out,
            Error = System.Console.Error,
            IsInteractive = !System.Console.IsInputRedirected && !System.Console.IsOutputRedirected && console.Profile.Capabilities.Interactive,
            CurrentDirectory = Environment.CurrentDirectory,
            TimeProvider = TimeProvider.System,
            GetEnvironmentVariable = Environment.GetEnvironmentVariable,
            ConnectorFactory = (paths, clientSecretPath) => new GoogleYouTubeConnector(new GoogleAuthenticator(paths, clientSecretPath)),
            DescriptionEditor = new ExternalDescriptionEditor(
                Environment.GetEnvironmentVariable,
                cancellationToken => console.PromptAsync(
                    new TextPrompt<string>("[grey]Save the description in your editor, then press Enter to continue.[/]") { AllowEmpty = true },
                    cancellationToken)),
            DownloadsDirectory = DownloadsFolder.Find(Environment.GetEnvironmentVariable),
        };
    }

    public AppPaths ResolveAppPaths()
    {
        try
        {
            return AppPaths.FromEnvironment(GetEnvironmentVariable);
        }
        catch (InvalidOperationException ex)
        {
            throw new CliUsageException(ex.Message);
        }
    }

    public string ResolvePath(string path) => Path.GetFullPath(path, CurrentDirectory);

    /// <summary>Resolves the client secret file: the option (relative to the current directory), the environment variable, or the app folder.</summary>
    public string ResolveClientSecretPath(AppPaths paths, string? option) =>
        paths.ResolveClientSecretPath(string.IsNullOrWhiteSpace(option) ? null : ResolvePath(option), GetEnvironmentVariable);
}

/// <summary>A usage error reported with exit code 2.</summary>
public sealed class CliUsageException(string message) : Exception(message);
