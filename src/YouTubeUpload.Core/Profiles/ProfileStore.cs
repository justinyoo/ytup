using System.Text.Json;
using Google.Apis.Auth.OAuth2.Responses;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Profiles;

/// <summary>
/// Reads and writes <c>config.json</c> and per-profile <c>profile.json</c> under <see cref="AppPaths.Root"/>.
/// Reads never create files or directories; writes are atomic and owner-only on Unix.
/// </summary>
public sealed class ProfileStore(AppPaths paths)
{
    public AppPaths Paths { get; } = paths;

    public AppConfig? LoadConfig()
    {
        if (!File.Exists(Paths.ConfigPath))
        {
            return null;
        }

        try
        {
            var bytes = File.ReadAllBytes(Paths.ConfigPath);
            var config = JsonSerializer.Deserialize(bytes, ProfileJsonContext.Default.AppConfig);
            if (config is null)
            {
                throw new ProfileException($"The configuration file '{Paths.ConfigPath}' is invalid.");
            }

            if (config.ActiveProfile is not null)
            {
                config = config with { ActiveProfile = ProfileName.Normalize(config.ActiveProfile) };
            }

            return config;
        }
        catch (ProfileException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new ProfileException($"Can't read the configuration file '{Paths.ConfigPath}'.");
        }
    }

    public string GetActiveProfile() => LoadConfig()?.ActiveProfile ?? ProfileName.Default;

    public void SetActiveProfile(string profile)
    {
        var normalized = ProfileName.Normalize(profile);
        EnsureRootExists();
        var config = new AppConfig { ActiveProfile = normalized };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(config, ProfileJsonContext.Default.AppConfig);
        PrivateFile.WriteAtomic(Paths.ConfigPath, bytes);
    }

    /// <summary>
    /// Resolves the profile to use: <c>--profile</c>, then <c>YTUP_PROFILE</c>, then the active profile from <c>config.json</c>,
    /// then <c>default</c>.
    /// </summary>
    public ResolvedProfile ResolveProfile(string? optionValue, Func<string, string?>? getEnvironmentVariable = null)
    {
        getEnvironmentVariable ??= Environment.GetEnvironmentVariable;

        if (optionValue is not null)
        {
            return new ResolvedProfile(ProfileName.Normalize(optionValue), ProfileSource.Option);
        }

        var fromEnv = getEnvironmentVariable(AppInfo.ProfileEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            if (!ProfileName.TryNormalize(fromEnv, out var normalized, out var error))
            {
                throw new ProfileException($"{AppInfo.ProfileEnvironmentVariable}: {error}");
            }

            return new ResolvedProfile(normalized, ProfileSource.EnvironmentVariable);
        }

        if (LoadConfig()?.ActiveProfile is { } active)
        {
            return new ResolvedProfile(active, ProfileSource.ActiveConfig);
        }

        return new ResolvedProfile(ProfileName.Default, ProfileSource.Default);
    }

    public ProfileRecord? LoadProfile(string profile)
    {
        var path = Paths.ProfileMetadataPath(profile);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var bytes = File.ReadAllBytes(path);
            return JsonSerializer.Deserialize(bytes, ProfileJsonContext.Default.ProfileRecord)
                ?? throw new ProfileException($"The profile file '{path}' is invalid.");
        }
        catch (ProfileException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new ProfileException($"Can't read the profile file '{path}'.");
        }
    }

    public void SaveProfile(string profile, ProfileRecord record)
    {
        var normalized = ProfileName.Normalize(profile);
        EnsureProfileDirectory(normalized);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(record, ProfileJsonContext.Default.ProfileRecord);
        PrivateFile.WriteAtomic(Paths.ProfileMetadataPath(normalized), bytes);
    }

    /// <summary>Ensures a non-default profile has a directory so <see cref="ListProfiles"/> and <see cref="Exists"/> can find it.</summary>
    public void EnsureRegistered(string profile)
    {
        var normalized = ProfileName.Normalize(profile);
        if (normalized != ProfileName.Default && !File.Exists(Paths.ProfileMetadataPath(normalized)))
        {
            SaveProfile(normalized, new ProfileRecord());
        }
    }

    public void SetIdentity(string profile, ProfileIdentity? identity)
    {
        var normalized = ProfileName.Normalize(profile);
        var existing = LoadProfile(normalized);
        var cleaned = identity is { HasAny: true } ? identity : null;

        if (existing is null && cleaned is null)
        {
            if (normalized != ProfileName.Default && Directory.Exists(Paths.ProfileDirectory(normalized)))
            {
                return;
            }

            return;
        }

        SaveProfile(normalized, (existing ?? new ProfileRecord()) with { Identity = cleaned });
    }

    /// <summary>
    /// Updates cached channel fields while keeping any existing account email or handle that the caller didn't supply
    /// (for example when recording <c>snippet.channelTitle</c> from a <c>videos.insert</c> response).
    /// </summary>
    public void MergeIdentity(string profile, ProfileIdentity updates)
    {
        if (!updates.HasAny)
        {
            return;
        }

        var normalized = ProfileName.Normalize(profile);
        var existing = LoadProfile(normalized) ?? new ProfileRecord();
        var current = existing.Identity ?? new ProfileIdentity();
        var merged = new ProfileIdentity
        {
            AccountEmail = updates.AccountEmail ?? current.AccountEmail,
            ChannelId = updates.ChannelId ?? current.ChannelId,
            ChannelTitle = updates.ChannelTitle ?? current.ChannelTitle,
            ChannelHandle = updates.ChannelHandle ?? current.ChannelHandle,
        };

        if (merged != current || !File.Exists(Paths.ProfileMetadataPath(normalized)))
        {
            SaveProfile(normalized, existing with { Identity = merged });
        }
    }

    public void ClearIdentity(string profile)
    {
        var normalized = ProfileName.Normalize(profile);
        var existing = LoadProfile(normalized);
        if (existing?.Identity is null)
        {
            return;
        }

        SaveProfile(normalized, existing with { Identity = null });
    }

    public void SetDefaults(string profile, ProfileUploadDefaults? defaults)
    {
        var normalized = ProfileName.Normalize(profile);
        var existing = LoadProfile(normalized) ?? new ProfileRecord();
        var cleaned = defaults is { HasAny: true } ? defaults : null;
        SaveProfile(normalized, existing with { Defaults = cleaned });
    }

    /// <summary>
    /// Whether <paramref name="profile"/> exists: <c>default</c> always exists; any other profile exists when it has a profile
    /// folder or a stored sign-in token.
    /// </summary>
    public bool Exists(string profile)
    {
        var normalized = ProfileName.Normalize(profile);
        if (normalized == ProfileName.Default)
        {
            return true;
        }

        if (Directory.Exists(Paths.ProfileDirectory(normalized)))
        {
            return true;
        }

        return new ProtectedTokenDataStore(Paths.TokensDirectory).HasKey<TokenResponse>(normalized);
    }

    /// <summary>All known profiles: <c>default</c> first, then every other profile in alphabetical order.</summary>
    public IReadOnlyList<string> ListProfiles()
    {
        var names = new HashSet<string>(StringComparer.Ordinal) { ProfileName.Default };

        if (LoadConfig()?.ActiveProfile is { } active)
        {
            names.Add(active);
        }

        if (Directory.Exists(Paths.ProfilesDirectory))
        {
            foreach (var directory in Directory.EnumerateDirectories(Paths.ProfilesDirectory))
            {
                var name = Path.GetFileName(directory);
                if (ProfileName.TryNormalize(name, out var normalized, out _) && string.Equals(name, normalized, StringComparison.Ordinal))
                {
                    names.Add(normalized);
                }
            }
        }

        names.Remove(ProfileName.Default);
        return [ProfileName.Default, .. names.Order(StringComparer.Ordinal)];
    }

    private void EnsureRootExists()
    {
        if (!Directory.Exists(Paths.Root))
        {
            AppPaths.EnsurePrivateDirectory(Paths.Root);
        }
    }

    private void EnsureProfileDirectory(string normalizedProfile)
    {
        EnsureRootExists();
        AppPaths.EnsurePrivateDirectory(Paths.ProfilesDirectory);
        AppPaths.EnsurePrivateDirectory(Paths.ProfileDirectory(normalizedProfile));
    }
}
