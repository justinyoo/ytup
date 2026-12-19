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
                config = config with { ActiveProfile = ProfileName.Validate(config.ActiveProfile) };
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

    public string GetActiveProfile()
    {
        var active = LoadConfig()?.ActiveProfile;
        return active is null ? ProfileName.Default : GetDisplayName(active);
    }

    public void SetActiveProfile(string profile)
    {
        var displayName = GetDisplayName(profile);
        EnsureRootExists();
        var config = new AppConfig { ActiveProfile = displayName };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(config, ProfileJsonContext.Default.AppConfig);
        PrivateFile.WriteAtomic(Paths.ConfigPath, bytes);
    }

    /// <summary>
    /// Returns the stored display name for <paramref name="profile"/> when known, otherwise the validated input casing.
    /// </summary>
    public string GetDisplayName(string profile)
    {
        var validated = ProfileName.Validate(profile);
        if (ProfileName.Equals(validated, ProfileName.Default))
        {
            return ProfileName.Default;
        }

        try
        {
            if (LoadProfile(validated)?.Name is { } stored && ProfileName.TryValidate(stored, out var storedDisplay, out var storedKey, out _)
                && storedKey == ProfileName.Normalize(validated))
            {
                return storedDisplay;
            }
        }
        catch (ProfileException)
        {
            // Fall back to validated input if profile.json can't be read.
        }

        return validated;
    }

    /// <summary>
    /// Resolves the profile to use: <c>--profile</c>, then <c>YTUP_PROFILE</c>, then the active profile from <c>config.json</c>,
    /// then <c>default</c>. Matching is case-insensitive while preserving the profile's stored or user-entered casing.
    /// </summary>
    public ResolvedProfile ResolveProfile(string? optionValue, Func<string, string?>? getEnvironmentVariable = null)
    {
        getEnvironmentVariable ??= Environment.GetEnvironmentVariable;

        if (optionValue is not null)
        {
            return new ResolvedProfile(GetDisplayName(optionValue), ProfileSource.Option);
        }

        var fromEnv = getEnvironmentVariable(AppInfo.ProfileEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            if (!ProfileName.TryValidate(fromEnv, out var displayName, out _, out var error))
            {
                throw new ProfileException($"{AppInfo.ProfileEnvironmentVariable}: {error}");
            }

            return new ResolvedProfile(GetDisplayName(displayName), ProfileSource.EnvironmentVariable);
        }

        if (LoadConfig()?.ActiveProfile is { } active)
        {
            return new ResolvedProfile(GetDisplayName(active), ProfileSource.ActiveConfig);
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
        var validated = ProfileName.Validate(profile);
        var key = ProfileName.Normalize(validated);
        var storedName = key == ProfileName.Default
            ? null
            : !string.IsNullOrWhiteSpace(record.Name) ? ProfileName.Validate(record.Name) : validated;

        EnsureProfileDirectory(key);
        var toWrite = record with { Name = storedName };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(toWrite, ProfileJsonContext.Default.ProfileRecord);
        PrivateFile.WriteAtomic(Paths.ProfileMetadataPath(key), bytes);
    }

    /// <summary>Ensures a non-default profile has a directory and stored display name so <see cref="ListProfiles"/> and <see cref="Exists"/> can find it.</summary>
    public void EnsureRegistered(string profile)
    {
        var validated = ProfileName.Validate(profile);
        var key = ProfileName.Normalize(validated);
        if (key == ProfileName.Default)
        {
            return;
        }

        var existing = LoadProfile(key);
        if (existing is null)
        {
            SaveProfile(validated, new ProfileRecord { Name = validated });
        }
        else if (string.IsNullOrWhiteSpace(existing.Name))
        {
            SaveProfile(validated, existing with { Name = validated });
        }
    }

    public void SetIdentity(string profile, ProfileIdentity? identity)
    {
        var validated = ProfileName.Validate(profile);
        var key = ProfileName.Normalize(validated);
        var existing = LoadProfile(key);
        var cleaned = identity is { HasAny: true } ? identity : null;

        if (existing is null && cleaned is null)
        {
            return;
        }

        SaveProfile(validated, (existing ?? new ProfileRecord { Name = key == ProfileName.Default ? null : validated }) with { Identity = cleaned });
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

        var validated = ProfileName.Validate(profile);
        var key = ProfileName.Normalize(validated);
        var existing = LoadProfile(key) ?? new ProfileRecord { Name = key == ProfileName.Default ? null : validated };
        var current = existing.Identity ?? new ProfileIdentity();
        var merged = new ProfileIdentity
        {
            AccountEmail = updates.AccountEmail ?? current.AccountEmail,
            ChannelId = updates.ChannelId ?? current.ChannelId,
            ChannelTitle = updates.ChannelTitle ?? current.ChannelTitle,
            ChannelHandle = updates.ChannelHandle ?? current.ChannelHandle,
        };

        if (merged != current || !File.Exists(Paths.ProfileMetadataPath(key)))
        {
            SaveProfile(validated, existing with { Identity = merged });
        }
    }

    public void SetDisplayName(string profile)
    {
        var validated = ProfileName.Validate(profile);
        var key = ProfileName.Normalize(validated);
        if (key == ProfileName.Default)
        {
            return;
        }

        var existing = LoadProfile(key) ?? new ProfileRecord();
        if (!string.Equals(existing.Name, validated, StringComparison.Ordinal))
        {
            SaveProfile(validated, existing with { Name = validated });
        }

        if (LoadConfig()?.ActiveProfile is { } active
            && ProfileName.Equals(active, validated)
            && !string.Equals(active, validated, StringComparison.Ordinal))
        {
            SetActiveProfile(validated);
        }
    }

    public void ClearIdentity(string profile)
    {
        var key = ProfileName.Normalize(profile);
        var existing = LoadProfile(key);
        if (existing?.Identity is null)
        {
            return;
        }

        // Preserve existing.Name as-is (including null) so logout never invents a lowercase display name.
        EnsureProfileDirectory(key);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(existing with { Identity = null }, ProfileJsonContext.Default.ProfileRecord);
        PrivateFile.WriteAtomic(Paths.ProfileMetadataPath(key), bytes);
    }

    public void SetDefaults(string profile, ProfileUploadDefaults? defaults)
    {
        var validated = ProfileName.Validate(profile);
        var key = ProfileName.Normalize(validated);
        var existing = LoadProfile(key) ?? new ProfileRecord { Name = key == ProfileName.Default ? null : validated };
        var cleaned = defaults is { HasAny: true } ? defaults : null;
        SaveProfile(validated, existing with { Defaults = cleaned });
    }

    /// <summary>
    /// Deletes a non-default profile's folder under <c>profiles/</c> and resets <c>activeProfile</c> to <c>default</c>
    /// if the removed profile was active.
    /// </summary>
    /// <returns>Whether the active profile was reset to <c>default</c>.</returns>
    public bool DeleteProfile(string profile)
    {
        var key = ProfileName.Normalize(profile);
        if (key == ProfileName.Default)
        {
            throw new ProfileException($"The built-in '{ProfileName.Default}' profile can't be removed.");
        }

        var directory = Paths.ProfileDirectory(key);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }

        if (LoadConfig()?.ActiveProfile is { } active && ProfileName.Equals(active, key))
        {
            SetActiveProfile(ProfileName.Default);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="profile"/> exists: <c>default</c> always exists; any other profile exists when it has a profile
    /// folder or a stored sign-in token.
    /// </summary>
    public bool Exists(string profile)
    {
        var key = ProfileName.Normalize(profile);
        if (key == ProfileName.Default)
        {
            return true;
        }

        if (Directory.Exists(Paths.ProfileDirectory(key)))
        {
            return true;
        }

        return new ProtectedTokenDataStore(Paths.TokensDirectory).HasKey<TokenResponse>(key);
    }

    /// <summary>All known profiles with their preserved display names: <c>default</c> first, then every other profile in alphabetical order.</summary>
    public IReadOnlyList<string> ListProfiles()
    {
        var byKey = new Dictionary<string, string>(StringComparer.Ordinal);

        if (LoadConfig()?.ActiveProfile is { } active)
        {
            var key = ProfileName.Normalize(active);
            if (key != ProfileName.Default)
            {
                byKey[key] = GetDisplayName(active);
            }
        }

        if (Directory.Exists(Paths.ProfilesDirectory))
        {
            foreach (var directory in Directory.EnumerateDirectories(Paths.ProfilesDirectory))
            {
                var name = Path.GetFileName(directory);
                if (ProfileName.TryNormalize(name, out var key, out _)
                    && string.Equals(name, key, StringComparison.Ordinal)
                    && key != ProfileName.Default)
                {
                    var fallback = byKey.TryGetValue(key, out var existingDisplay) ? existingDisplay : key;
                    byKey[key] = GetDisplayName(fallback);
                }
            }
        }

        return [ProfileName.Default, .. byKey.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value)];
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
