using YouTubeUpload.Core.Profiles;

namespace YouTubeUpload.Core.Security;

public enum ClientSecretSourceKind
{
    ExplicitOption,
    EnvironmentVariable,
    ProfileInstalled,
    SharedInstalled,
}

public sealed record ResolvedClientSecret(string Path, ClientSecretSourceKind Source);

/// <summary>
/// The per-user app folder that holds the client secret, tokens, profiles, and upload state.
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = Path.GetFullPath(root);
    }

    public string Root { get; }

    public string ConfigPath => Path.Combine(Root, "config.json");

    public string ProfilesDirectory => Path.Combine(Root, "profiles");

    public string TokensDirectory => Path.Combine(Root, "tokens");

    public string StateDirectory => Path.Combine(Root, "state");

    public string DefaultClientSecretPath => Path.Combine(Root, "client_secret.json");

    public string ProfileDirectory(string profile) =>
        Path.Combine(ProfilesDirectory, ProfileName.Normalize(profile));

    public string ProfileMetadataPath(string profile) =>
        Path.Combine(ProfileDirectory(profile), "profile.json");

    public string ProfileClientSecretPath(string profile) =>
        Path.Combine(ProfileDirectory(profile), "client_secret.json");

    /// <summary>
    /// The upload state directory for <paramref name="profile"/>. The <c>default</c> profile keeps <see cref="StateDirectory"/>
    /// so existing saved progress works without migration.
    /// </summary>
    public string StateDirectoryFor(string profile)
    {
        var normalized = ProfileName.Normalize(profile);
        return normalized == ProfileName.Default
            ? StateDirectory
            : Path.Combine(ProfileDirectory(normalized), "state");
    }

    /// <summary>
    /// Resolves the app folder: <c>YTUP_HOME</c> if set, otherwise <c>.ytup</c> in the user's home directory on every
    /// platform (<c>%USERPROFILE%\.ytup</c> on Windows, <c>$HOME/.ytup</c> on macOS and Linux).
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

        // The user profile on Windows and $HOME elsewhere, so the folder and the instructions are the same on every platform.
        var homeDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify);
        if (string.IsNullOrWhiteSpace(homeDirectory) || !Path.IsPathFullyQualified(homeDirectory))
        {
            throw new InvalidOperationException($"Can't determine your home directory. Set {AppInfo.HomeEnvironmentVariable} to an absolute path.");
        }

        return new AppPaths(Path.Combine(homeDirectory, AppInfo.AppFolderName));
    }

    /// <summary>
    /// Resolves the client secret file for the default profile: the explicit path, then <c>YTUP_CLIENT_SECRET</c>, then the
    /// profile's installed file if present, then the shared app folder file.
    /// </summary>
    public string ResolveClientSecretPath(string? explicitPath, Func<string, string?>? getEnvironmentVariable = null) =>
        ResolveClientSecret(explicitPath, ProfileName.Default, getEnvironmentVariable).Path;

    /// <summary>
    /// Resolves the client secret file for <paramref name="profile"/>: the explicit path, then <c>YTUP_CLIENT_SECRET</c>, then
    /// <c>profiles/&lt;profile&gt;/client_secret.json</c> if present, then the shared <c>client_secret.json</c>.
    /// </summary>
    public string ResolveClientSecretPath(string? explicitPath, string profile, Func<string, string?>? getEnvironmentVariable = null) =>
        ResolveClientSecret(explicitPath, profile, getEnvironmentVariable).Path;

    public ResolvedClientSecret ResolveClientSecret(string? explicitPath, string profile, Func<string, string?>? getEnvironmentVariable = null)
    {
        getEnvironmentVariable ??= Environment.GetEnvironmentVariable;
        var normalized = ProfileName.Normalize(profile);

        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return new ResolvedClientSecret(Path.GetFullPath(explicitPath), ClientSecretSourceKind.ExplicitOption);
        }

        var fromEnvironment = getEnvironmentVariable(AppInfo.ClientSecretEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return new ResolvedClientSecret(Path.GetFullPath(fromEnvironment), ClientSecretSourceKind.EnvironmentVariable);
        }

        var perProfile = ProfileClientSecretPath(normalized);
        if (File.Exists(perProfile))
        {
            return new ResolvedClientSecret(perProfile, ClientSecretSourceKind.ProfileInstalled);
        }

        return new ResolvedClientSecret(DefaultClientSecretPath, ClientSecretSourceKind.SharedInstalled);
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
