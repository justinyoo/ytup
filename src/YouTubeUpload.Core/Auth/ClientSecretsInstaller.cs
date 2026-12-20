using System.Security.Cryptography;
using Google.Apis.Auth.OAuth2.Responses;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Auth;

/// <summary>How installing an OAuth client file changes the installed one.</summary>
public enum ClientSecretsChange
{
    /// <summary>No OAuth client file was installed.</summary>
    Installed,

    /// <summary>The same file is already installed.</summary>
    Unchanged,

    /// <summary>The same client with a new client secret. The sign-in keeps working, because it belongs to the client ID.</summary>
    Updated,

    /// <summary>A different client, or an installed file that can't be read. The local sign-in can't be used with the new client.</summary>
    Replaced,
}

/// <summary>A downloaded OAuth client file, read once and validated. Disposing it clears the content from memory.</summary>
public sealed class ClientSecretsSource : IDisposable
{
    private readonly byte[] content;

    internal ClientSecretsSource(string path, byte[] content, string clientId, bool isInstalledFile)
    {
        Path = path;
        this.content = content;
        ClientId = clientId;
        IsInstalledFile = isInstalledFile;
    }

    public string Path { get; }

    public string ClientId { get; }

    /// <summary>Whether this is the installed client_secret.json itself.</summary>
    public bool IsInstalledFile { get; }

    internal ReadOnlySpan<byte> Content => content;

    public void Dispose() => CryptographicOperations.ZeroMemory(content);
}

public sealed record PermissionFix(string Path, UnixFileMode Before, UnixFileMode After);

/// <summary>Permissions that were tightened, and problems that were reported instead of fixed.</summary>
public sealed record PermissionReport(IReadOnlyList<PermissionFix> Fixed, IReadOnlyList<string> Warnings);

public sealed record LoosePermission(string Path, UnixFileMode Mode);

public sealed record ClientSecretsInstallResult(
    ClientSecretsChange Change,
    bool SignInRemoved,
    PermissionReport Permissions,
    IReadOnlyList<string>? RemovedSignInProfiles = null);

/// <summary>
/// Installs a downloaded Desktop app OAuth client file as either the shared <c>client_secret.json</c> or a per-profile
/// <c>profiles/&lt;name&gt;/client_secret.json</c>, readable only by the user, and tightens the permissions of an installed one.
/// The file stays plain JSON: Google's client library reads it, and on Windows the user profile's ACL protects it.
/// </summary>
public sealed class ClientSecretsInstaller(AppPaths paths, Func<string, string?> getEnvironmentVariable, string? profile = null)
{
    /// <summary>Google names the download <c>client_secret_&lt;client ID&gt;.json</c>; browsers may add a suffix such as " (1)".</summary>
    private const string DownloadPattern = "client_secret*.json";

    // Everything ytup creates in the app folder, plus macOS Finder's metadata. A YTUP_HOME folder that holds anything else might be
    // shared (such as the home folder), so its permissions are left alone.
    private static readonly HashSet<string> OwnEntries = new(StringComparer.Ordinal)
    {
        "client_secret.json",
        "config.json",
        "profiles",
        "tokens",
        "state",
        ".DS_Store",
    };

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static string AccessHint => OperatingSystem.IsMacOS()
        ? " If macOS blocked access, allow your terminal app in System Settings > Privacy & Security > Files and Folders."
        : string.Empty;

    /// <summary>The profile display name being configured, or <see langword="null"/> for the shared OAuth client.</summary>
    public string? Profile { get; } = profile is null ? null : new ProfileStore(paths).GetDisplayName(profile);

    /// <summary>The canonical lowercase profile key, or <see langword="null"/> for the shared OAuth client.</summary>
    public string? ProfileKey { get; } = profile is null ? null : ProfileName.Normalize(profile);

    public string InstalledPath => ProfileKey is null ? paths.DefaultClientSecretPath : paths.ProfileClientSecretPath(ProfileKey);

    public bool IsInstalled => File.Exists(InstalledPath);

    public bool IsInstalledPath(string path) => string.Equals(Path.GetFullPath(path), InstalledPath, PathComparison);

    /// <summary>Downloaded OAuth client files in <paramref name="downloadsDirectory"/>, newest first.</summary>
    /// <exception cref="ClientSecretsException">The folder can't be read.</exception>
    public static IReadOnlyList<FileInfo> FindDownloads(string? downloadsDirectory)
    {
        if (string.IsNullOrWhiteSpace(downloadsDirectory) || !Directory.Exists(downloadsDirectory))
        {
            return [];
        }

        try
        {
            return [.. new DirectoryInfo(downloadsDirectory)
                .EnumerateFiles(DownloadPattern, SearchOption.TopDirectoryOnly)
                .OrderByDescending(file => file.LastWriteTimeUtc)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ClientSecretsException($"Can't read {downloadsDirectory}.{AccessHint}");
        }
    }

    /// <summary>Reads and validates a downloaded OAuth client file. Errors never include the file's content.</summary>
    /// <exception cref="ClientSecretsException">The file is missing, unreadable, in the app folder, or not a Desktop app client.</exception>
    public ClientSecretsSource ReadSource(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var fileName = Path.GetFileName(fullPath);
        if (!string.Equals(Path.GetExtension(fullPath), ".json", StringComparison.OrdinalIgnoreCase))
        {
            throw new ClientSecretsException($"'{fileName}' isn't a JSON file. Pass the client_secret_….json file you downloaded from Google Cloud Console.");
        }

        if (!File.Exists(fullPath))
        {
            throw new ClientSecretsException($"No file at '{fullPath}'.");
        }

        // Decided on the files themselves, so symbolic links and other spellings of the same path are recognized.
        var identity = FileIdentity.TryFromPath(fullPath);
        var isInstalledFile = identity is not null && FileIdentity.TryFromPath(InstalledPath) is { } installed && identity.IsSameFileAs(installed);
        if (!isInstalledFile && identity is not null && FileIdentity.TryGetDirectoryFinalPath(paths.Root) is { } root && identity.IsUnder(root))
        {
            throw new ClientSecretsException($"'{fullPath}' is in the settings folder. Pass the file you downloaded from Google Cloud Console.");
        }

        byte[] content;
        try
        {
            if (new FileInfo(fullPath).Length > ClientSecretsLoader.MaxBytes)
            {
                throw ClientSecretsLoader.Invalid(fileName);
            }

            content = File.ReadAllBytes(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ClientSecretsException($"Can't read '{fullPath}'.{AccessHint}");
        }

        try
        {
            var secrets = ClientSecretsLoader.Parse(content, fileName);
            return new ClientSecretsSource(fullPath, content, secrets.ClientId, isInstalledFile);
        }
        catch
        {
            CryptographicOperations.ZeroMemory(content);
            throw;
        }
    }

    /// <summary>How installing <paramref name="source"/> would change the installed file.</summary>
    /// <param name="previousClientId">The installed client's ID when it differs from the source's, otherwise <see langword="null"/>.</param>
    public ClientSecretsChange Compare(ClientSecretsSource source, out string? previousClientId)
    {
        previousClientId = null;
        if (source.IsInstalledFile)
        {
            return ClientSecretsChange.Unchanged;
        }

        byte[] installed;
        try
        {
            var info = new FileInfo(InstalledPath);
            if (!info.Exists)
            {
                return ClientSecretsChange.Installed;
            }

            if (info.Length > ClientSecretsLoader.MaxBytes)
            {
                return ClientSecretsChange.Replaced;
            }

            installed = File.ReadAllBytes(InstalledPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ClientSecretsChange.Replaced;
        }

        try
        {
            if (installed.AsSpan().SequenceEqual(source.Content))
            {
                return ClientSecretsChange.Unchanged;
            }

            string installedClientId;
            try
            {
                installedClientId = ClientSecretsLoader.Parse(installed, Path.GetFileName(InstalledPath)).ClientId;
            }
            catch (ClientSecretsException)
            {
                return ClientSecretsChange.Replaced;
            }

            if (string.Equals(installedClientId, source.ClientId, StringComparison.Ordinal))
            {
                return ClientSecretsChange.Updated;
            }

            previousClientId = installedClientId;
            return ClientSecretsChange.Replaced;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(installed);
        }
    }

    /// <summary>
    /// Whether installing a brand-new per-profile client would invalidate an existing sign-in for <see cref="Profile"/>
    /// that was created with the shared client.
    /// </summary>
    public bool WouldInvalidateProfileSharedSignIn(ClientSecretsSource source, ClientSecretsChange change, out string? sharedClientId)
    {
        sharedClientId = null;
        if (ProfileKey is null || change != ClientSecretsChange.Installed)
        {
            return false;
        }

        if (!new ProtectedTokenDataStore(paths.TokensDirectory).HasKey<TokenResponse>(ProfileKey))
        {
            return false;
        }

        if (!File.Exists(paths.DefaultClientSecretPath))
        {
            return true;
        }

        try
        {
            var existingId = ClientSecretsLoader.Load(paths.DefaultClientSecretPath).ClientId;
            if (string.Equals(existingId, source.ClientId, StringComparison.Ordinal))
            {
                return false;
            }

            sharedClientId = existingId;
            return true;
        }
        catch (ClientSecretsException)
        {
            return true;
        }
    }

    /// <summary>
    /// Installs <paramref name="source"/> as <see cref="InstalledPath"/> and tightens the permissions. Replacing a client
    /// deletes only the local sign-ins that depended on that client.
    /// </summary>
    public ClientSecretsInstallResult Install(ClientSecretsSource source, ClientSecretsChange change)
    {
        var invalidatesSharedSignIn = WouldInvalidateProfileSharedSignIn(source, change, out _);

        if (change != ClientSecretsChange.Unchanged)
        {
            if (!Directory.Exists(paths.Root))
            {
                AppPaths.EnsurePrivateDirectory(paths.Root);
            }

            if (Profile is not null)
            {
                AppPaths.EnsurePrivateDirectory(paths.ProfilesDirectory);
                AppPaths.EnsurePrivateDirectory(paths.ProfileDirectory(ProfileKey!));
            }

            PrivateFile.WriteAtomic(InstalledPath, source.Content);
            if (Profile is not null)
            {
                new ProfileStore(paths).EnsureRegistered(Profile);
            }
        }

        var removedProfiles = RemoveInvalidatedSignIns(change, invalidatesSharedSignIn);
        return new ClientSecretsInstallResult(change, removedProfiles.Count > 0, FixPermissions(), removedProfiles);
    }

    /// <summary>
    /// Removes group and other access from client_secret.json and the app folder (plus profile folders for per-profile clients)
    /// on macOS and Linux. The default folder (<c>~/.ytup</c>) is always tightened; a <c>YTUP_HOME</c> folder only when it holds
    /// nothing but ytup's files, since it might be shared. Otherwise a warning says how to fix it.
    /// </summary>
    public PermissionReport FixPermissions() => EvaluatePermissions(apply: true);

    /// <summary>
    /// Previews which permissions <see cref="FixPermissions"/> would tighten and which warnings it would emit, without modifying the filesystem.
    /// </summary>
    public PermissionReport InspectPermissions() => EvaluatePermissions(apply: false);

    private PermissionReport EvaluatePermissions(bool apply)
    {
        var fixes = new List<PermissionFix>();
        var warnings = new List<string>();

        if (PrivateFile.GetLooseMode(paths.Root) is { } rootMode)
        {
            if (string.IsNullOrWhiteSpace(getEnvironmentVariable(AppInfo.HomeEnvironmentVariable)) || HoldsOnlyOwnEntries())
            {
                EvaluatePathPermission(paths.Root, fixes, apply);
            }
            else
            {
                warnings.Add(
                    $"Other users can access {paths.Root} ({PrivateFile.FormatMode(rootMode)}). It was left as is because it also holds files that " +
                    $"aren't {AppInfo.Name}'s, and {AppInfo.HomeEnvironmentVariable} might point to a shared folder. If the folder is only for {AppInfo.Name}, run 'chmod 700 {paths.Root}'.");
            }
        }

        if (Profile is not null)
        {
            EvaluatePathPermission(paths.ProfilesDirectory, fixes, apply);
            EvaluatePathPermission(paths.ProfileDirectory(Profile), fixes, apply);
        }

        EvaluatePathPermission(InstalledPath, fixes, apply);
        return new PermissionReport(fixes, warnings);
    }

    /// <summary>
    /// Returns the profile display names whose local sign-in would be removed by <see cref="Install"/>, without deleting anything.
    /// </summary>
    public IReadOnlyList<string> PreviewInvalidatedSignIns(ClientSecretsChange change, bool invalidatesSharedSignIn)
    {
        var affected = new List<string>();
        var tokenStore = new ProtectedTokenDataStore(paths.TokensDirectory);
        var profileStore = new ProfileStore(paths);

        if (ProfileKey is not null)
        {
            if ((change == ClientSecretsChange.Replaced || invalidatesSharedSignIn) && tokenStore.HasKey<TokenResponse>(ProfileKey))
            {
                affected.Add(Profile!);
            }

            return affected;
        }

        if (change != ClientSecretsChange.Replaced)
        {
            return affected;
        }

        var profiles = profileStore.ListProfiles();
        var anyPerProfileClient = false;
        foreach (var candidate in profiles)
        {
            var candidateKey = ProfileName.Normalize(candidate);
            if (File.Exists(paths.ProfileClientSecretPath(candidateKey)))
            {
                anyPerProfileClient = true;
                continue;
            }

            if (tokenStore.HasKey<TokenResponse>(candidateKey))
            {
                affected.Add(candidate);
            }
        }

        if (!anyPerProfileClient && affected.Count == 0 && tokenStore.CountAll() > 0)
        {
            affected.Add(ProfileName.Default);
        }

        return affected;
    }

    /// <summary>
    /// Group or other access to <paramref name="clientSecretPath"/>, and to the app folder (and profile folders) when the file
    /// is the installed one. Always empty on Windows.
    /// </summary>
    public IReadOnlyList<LoosePermission> FindLoosePermissions(string clientSecretPath)
    {
        var loose = new List<LoosePermission>();
        if (IsInstalledPath(clientSecretPath))
        {
            if (PrivateFile.GetLooseMode(paths.Root) is { } rootMode)
            {
                loose.Add(new LoosePermission(paths.Root, rootMode));
            }

            if (Profile is not null)
            {
                if (PrivateFile.GetLooseMode(paths.ProfilesDirectory) is { } profilesMode)
                {
                    loose.Add(new LoosePermission(paths.ProfilesDirectory, profilesMode));
                }

                var profileDir = paths.ProfileDirectory(Profile);
                if (PrivateFile.GetLooseMode(profileDir) is { } profileMode)
                {
                    loose.Add(new LoosePermission(profileDir, profileMode));
                }
            }
        }

        if (PrivateFile.GetLooseMode(clientSecretPath) is { } fileMode)
        {
            loose.Add(new LoosePermission(Path.GetFullPath(clientSecretPath), fileMode));
        }

        return loose;
    }

    public static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private List<string> RemoveInvalidatedSignIns(ClientSecretsChange change, bool invalidatesSharedSignIn)
    {
        var removed = new List<string>();
        var tokenStore = new ProtectedTokenDataStore(paths.TokensDirectory);
        var profileStore = new ProfileStore(paths);

        if (ProfileKey is not null)
        {
            if ((change == ClientSecretsChange.Replaced || invalidatesSharedSignIn) && tokenStore.HasKey<TokenResponse>(ProfileKey))
            {
                tokenStore.DeleteAsync<TokenResponse>(ProfileKey).GetAwaiter().GetResult();
                profileStore.ClearIdentity(ProfileKey);
                removed.Add(Profile!);
            }

            return removed;
        }

        if (change != ClientSecretsChange.Replaced)
        {
            return removed;
        }

        var profiles = profileStore.ListProfiles();
        var anyPerProfileClient = false;
        foreach (var candidate in profiles)
        {
            var candidateKey = ProfileName.Normalize(candidate);
            if (File.Exists(paths.ProfileClientSecretPath(candidateKey)))
            {
                anyPerProfileClient = true;
                continue;
            }

            if (tokenStore.HasKey<TokenResponse>(candidateKey))
            {
                tokenStore.DeleteAsync<TokenResponse>(candidateKey).GetAwaiter().GetResult();
                profileStore.ClearIdentity(candidateKey);
                removed.Add(candidate);
            }
        }

        // If no profile has its own client, also remove any orphan token files that aren't tied to a profile folder.
        if (!anyPerProfileClient && tokenStore.DeleteAll() > 0 && removed.Count == 0)
        {
            removed.Add(ProfileName.Default);
        }

        return removed;
    }

    private static void EvaluatePathPermission(string path, List<PermissionFix> fixes, bool apply)
    {
        var change = apply
            ? PrivateFile.RemoveGroupAndOtherAccess(path)
            : PrivateFile.PreviewRemoveGroupAndOtherAccess(path);
        if (change is { } item)
        {
            fixes.Add(new PermissionFix(path, item.Before, item.After));
        }
    }

    private bool HoldsOnlyOwnEntries()
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(paths.Root)
                .Select(entry => Path.GetFileName(entry))
                .All(name =>
                    OwnEntries.Contains(name)
                    || (name.StartsWith(".client_secret.json.", StringComparison.Ordinal) && name.EndsWith(".tmp", StringComparison.Ordinal))
                    || (name.StartsWith(".config.json.", StringComparison.Ordinal) && name.EndsWith(".tmp", StringComparison.Ordinal)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
