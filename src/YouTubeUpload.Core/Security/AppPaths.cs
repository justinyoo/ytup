namespace YouTubeUpload.Core.Security;

/// <summary>
/// The per-user app folder that holds the client secret, tokens, and upload state.
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.GetFullPath(root);
    }

    public string Root { get; }

    public string TokensDirectory => Path.Combine(Root, "tokens");

    public string StateDirectory => Path.Combine(Root, "state");

    public string DefaultClientSecretPath => Path.Combine(Root, "client_secret.json");

    /// <summary>
    /// Resolves the app folder: <c>YOUTUBE_UPLOAD_NET_HOME</c> if set, otherwise <c>%APPDATA%\youtube-upload-net</c> on Windows
    /// and <c>$XDG_CONFIG_HOME/youtube-upload-net</c> or <c>~/.config/youtube-upload-net</c> elsewhere.
    /// </summary>
    public static AppPaths FromEnvironment(Func<string, string?>? getEnvironmentVariable = null)
    {
        getEnvironmentVariable ??= Environment.GetEnvironmentVariable;

        var overridePath = getEnvironmentVariable(AppInfo.HomeEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            if (!Path.IsPathFullyQualified(overridePath))
            {
                throw new InvalidOperationException($"{AppInfo.HomeEnvironmentVariable} must be an absolute path.");
            }

            return new AppPaths(overridePath);
        }

        string baseDirectory;
        if (OperatingSystem.IsWindows())
        {
            baseDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        }
        else
        {
            var xdg = getEnvironmentVariable("XDG_CONFIG_HOME");
            baseDirectory = !string.IsNullOrWhiteSpace(xdg) && Path.IsPathFullyQualified(xdg)
                ? xdg
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify), ".config");
        }

        if (string.IsNullOrWhiteSpace(baseDirectory) || !Path.IsPathFullyQualified(baseDirectory))
        {
            throw new InvalidOperationException($"Can't determine the per-user app folder. Set {AppInfo.HomeEnvironmentVariable} to an absolute path.");
        }

        return new AppPaths(Path.Combine(baseDirectory, AppInfo.Name));
    }

    /// <summary>
    /// Resolves the client secret file: the explicit path, then <c>YOUTUBE_UPLOAD_NET_CLIENT_SECRET</c>, then the app folder.
    /// </summary>
    public string ResolveClientSecretPath(string? explicitPath, Func<string, string?>? getEnvironmentVariable = null)
    {
        getEnvironmentVariable ??= Environment.GetEnvironmentVariable;

        var path = !string.IsNullOrWhiteSpace(explicitPath)
            ? explicitPath
            : getEnvironmentVariable(AppInfo.ClientSecretEnvironmentVariable);

        return string.IsNullOrWhiteSpace(path) ? DefaultClientSecretPath : Path.GetFullPath(path);
    }

    /// <summary>Creates a directory under the app folder, owner-only on Unix.</summary>
    public static void EnsurePrivateDirectory(string directory)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(directory);
            return;
        }

        const UnixFileMode ownerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        Directory.CreateDirectory(directory, ownerOnly);
        if ((File.GetUnixFileMode(directory) & ~ownerOnly) != 0)
        {
            File.SetUnixFileMode(directory, ownerOnly);
        }
    }
}
