using Spectre.Console;
using YouTubeUpload.Core.Api;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;
using YouTubeUpload.Cli.Interactive;

namespace YouTubeUpload.Cli;

public sealed record LoginResult(
    IReadOnlySet<string> GrantedScopes,
    bool UsedBrowser,
    ProfileIdentity? Identity);

/// <summary>Connects to YouTube with the scopes a run needs.</summary>
public interface IYouTubeConnector
{
    Task<AuthStatus> GetStatusAsync();

    /// <summary>Signs in for this connector's profile and caches the Google account email and YouTube channel when permitted.</summary>
    Task<LoginResult> LoginAsync(
        IReadOnlyCollection<string> requiredScopes,
        LoginInteraction interaction,
        bool forceSignIn,
        Action<string> warn,
        CancellationToken cancellationToken);

    /// <param name="interaction">How to sign in through the browser, or <see langword="null"/> to fail instead.</param>
    Task<IYouTubeClient> ConnectAsync(IReadOnlySet<string> scopes, LoginInteraction? interaction, CancellationToken cancellationToken);
}

internal sealed class GoogleYouTubeConnector(AppPaths paths, GoogleAuthenticator authenticator) : IYouTubeConnector
{
    private readonly ProfileStore profileStore = new(paths);

    public Task<AuthStatus> GetStatusAsync() => authenticator.GetStatusAsync();

    public async Task<LoginResult> LoginAsync(
        IReadOnlyCollection<string> requiredScopes,
        LoginInteraction interaction,
        bool forceSignIn,
        Action<string> warn,
        CancellationToken cancellationToken)
    {
        var usedBrowser = false;
        var wrapped = interaction with
        {
            BeforeBrowser = notice =>
            {
                usedBrowser = true;
                interaction.BeforeBrowser(notice);
            },
        };

        var optionalScopes = requiredScopes.Contains(YouTubeScopes.ForceSsl)
            ? YouTubeScopes.AccountIdentity
            : YouTubeScopes.Identity;

        var credential = await authenticator.AuthorizeAsync(
            requiredScopes,
            optionalScopes,
            upgradeOptionalScopes: true,
            wrapped,
            forceSignIn,
            cancellationToken).ConfigureAwait(false);

        var granted = YouTubeScopes.Parse(credential.Token.Scope);
        profileStore.EnsureRegistered(authenticator.Profile);
        if (usedBrowser)
        {
            profileStore.SetDisplayName(authenticator.Profile);
        }

        var email = IdTokenReader.TryGetEmail(credential.Token.IdToken);
        var existingIdentity = profileStore.LoadProfile(authenticator.Profile)?.Identity;
        var effectiveEmail = email ?? (forceSignIn ? null : existingIdentity?.AccountEmail);

        if (email is not null)
        {
            profileStore.MergeIdentity(authenticator.Profile, new ProfileIdentity { AccountEmail = email });
        }

        var needsChannelLookup = usedBrowser
            || string.IsNullOrWhiteSpace(existingIdentity?.ChannelId)
            || string.IsNullOrWhiteSpace(existingIdentity?.ChannelTitle);

        if (needsChannelLookup && YouTubeScopes.CanReadChannel(granted))
        {
            try
            {
                var client = GoogleYouTubeClient.Create(credential);
                var channel = await client.GetMyChannelAsync(cancellationToken).ConfigureAwait(false);
                if (channel is not null)
                {
                    var updated = new ProfileIdentity
                    {
                        AccountEmail = effectiveEmail,
                        ChannelId = channel.Id,
                        ChannelTitle = channel.Title,
                        ChannelHandle = channel.Handle,
                    };
                    if (usedBrowser)
                    {
                        profileStore.SetIdentity(authenticator.Profile, updated);
                    }
                    else
                    {
                        profileStore.MergeIdentity(authenticator.Profile, updated);
                    }
                }
                else
                {
                    if (usedBrowser)
                    {
                        profileStore.SetIdentity(authenticator.Profile, effectiveEmail is null ? null : new ProfileIdentity { AccountEmail = effectiveEmail });
                    }

                    warn("This Google account doesn't have a YouTube channel yet. Create a channel in YouTube before uploading.");
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                warn($"Signed in, but couldn't look up the YouTube channel ({SecretRedactor.Redact(ex.Message)}). " +
                     "Channel details will be recorded on your next upload or sign-in.");
            }
        }
        else if (usedBrowser && !YouTubeScopes.CanReadChannel(granted))
        {
            warn("Google didn't grant youtube.readonly, so the channel name couldn't be looked up now. It will be recorded after your first upload.");
        }

        var identity = profileStore.LoadProfile(authenticator.Profile)?.Identity;
        return new LoginResult(granted, usedBrowser, identity);
    }

    public async Task<IYouTubeClient> ConnectAsync(IReadOnlySet<string> scopes, LoginInteraction? interaction, CancellationToken cancellationToken)
    {
        var optionalScopes = scopes.Contains(YouTubeScopes.ForceSsl)
            ? YouTubeScopes.AccountIdentity
            : YouTubeScopes.Identity;

        var credential = await authenticator.AuthorizeAsync(
            scopes,
            optionalScopes,
            upgradeOptionalScopes: false,
            interaction,
            forceSignIn: false,
            cancellationToken).ConfigureAwait(false);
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

    public required Func<AppPaths, string, string, IYouTubeConnector> ConnectorFactory { get; init; }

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
            ConnectorFactory = (paths, clientSecretPath, profile) =>
                new GoogleYouTubeConnector(paths, new GoogleAuthenticator(paths, clientSecretPath, profile)),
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

    public ResolvedProfile? TryResolveProfile(AppPaths paths, string? option) =>
        new ProfileStore(paths).TryResolveProfile(option, GetEnvironmentVariable);

    public ResolvedProfile ResolveProfile(AppPaths paths, string? option) =>
        new ProfileStore(paths).ResolveProfile(option, GetEnvironmentVariable);

    /// <summary>Resolves the client secret file for the default profile: option, environment variable, profile file, or shared file.</summary>
    public string ResolveClientSecretPath(AppPaths paths, string? option) =>
        ResolveClientSecret(paths, option, ProfileName.Default).Path;

    /// <summary>Resolves the client secret file for <paramref name="profile"/>: option, environment variable, profile file, or shared file.</summary>
    public ResolvedClientSecret ResolveClientSecret(AppPaths paths, string? option, string profile) =>
        paths.ResolveClientSecret(string.IsNullOrWhiteSpace(option) ? null : ResolvePath(option), profile, GetEnvironmentVariable);
}

/// <summary>A usage error reported with exit code 2.</summary>
public sealed class CliUsageException(string message) : Exception(message);
