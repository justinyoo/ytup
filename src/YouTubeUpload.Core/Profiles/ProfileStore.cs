using System.Text.Json;
using Google.Apis.Auth.OAuth2.Responses;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Profiles;

public sealed record ProfileDeleteResult(bool WasActive, string? NewActiveProfile);

public sealed record ProfileDeletePreview(
    bool WasActive,
    string? NewActiveProfile,
    bool HasDefaults,
    bool HasProfileClientSecret,
    int SavedProgressCount);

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

    /// <summary>
    /// Returns the active profile's display name, falling back to <c>default</c> only when a legacy <c>default</c> profile
    /// already exists, or <see langword="null"/> when no active profile is configured.
    /// </summary>
    public string? GetActiveProfile()
    {
        if (LoadConfig()?.ActiveProfile is { } active)
        {
            return GetDisplayName(active);
        }

        return HasProfileOnDisk(ProfileName.Default) ? ProfileName.Default : null;
    }

    public void SetActiveProfile(string profile)
    {
        var displayName = GetDisplayName(profile);
        EnsureRootExists();
        var config = new AppConfig { ActiveProfile = displayName };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(config, ProfileJsonContext.Default.AppConfig);
        PrivateFile.WriteAtomic(Paths.ConfigPath, bytes);
    }

    public void ClearActiveProfile()
    {
        if (File.Exists(Paths.ConfigPath))
        {
            File.Delete(Paths.ConfigPath);
        }
    }

    /// <summary>Suggests the default name for a new profile: <c>default</c>, then <c>default-1</c>, <c>default-2</c>, and so on.</summary>
    public string SuggestNewProfileName()
    {
        if (!Exists(ProfileName.Default))
        {
            return ProfileName.Default;
        }

        for (var i = 1; ; i++)
        {
            var candidate = $"{ProfileName.Default}-{i}";
            if (!Exists(candidate))
            {
                return candidate;
            }
        }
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
    /// Resolves the profile to use: <c>--profile</c>, then <c>YTUP_PROFILE</c>, then the active profile from <c>config.json</c>
    /// (or an existing legacy <c>default</c> profile), or <see langword="null"/> when no profile is configured.
    /// </summary>
    public ResolvedProfile? TryResolveProfile(string? optionValue, Func<string, string?>? getEnvironmentVariable = null)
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

        return HasProfileOnDisk(ProfileName.Default)
            ? new ResolvedProfile(ProfileName.Default, ProfileSource.Default)
            : null;
    }

    /// <summary>
    /// Resolves the profile to use, falling back to <c>default</c> when no profile is configured yet (for example in <c>--dry-run</c>).
    /// </summary>
    public ResolvedProfile ResolveProfile(string? optionValue, Func<string, string?>? getEnvironmentVariable = null) =>
        TryResolveProfile(optionValue, getEnvironmentVariable) ?? new ResolvedProfile(ProfileName.Default, ProfileSource.Default);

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

    /// <summary>Ensures a profile has a directory and stored display name so <see cref="ListProfiles"/> and <see cref="Exists"/> can find it.</summary>
    public void EnsureRegistered(string profile)
    {
        var validated = ProfileName.Validate(profile);
        var key = ProfileName.Normalize(validated);

        var existing = LoadProfile(key);
        if (existing is null)
        {
            SaveProfile(validated, new ProfileRecord { Name = key == ProfileName.Default ? null : validated });
        }
        else if (key != ProfileName.Default && string.IsNullOrWhiteSpace(existing.Name))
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
    /// Previews what <see cref="DeleteProfile"/> would remove and which profile would become active next, without modifying disk.
    /// </summary>
    public ProfileDeletePreview PreviewDeleteProfile(string profile)
    {
        var key = ProfileName.Normalize(profile);
        var wasActive = GetActiveProfile() is { } active && ProfileName.Equals(active, key);
        string? nextActive = null;
        if (wasActive)
        {
            nextActive = ListProfiles().FirstOrDefault(candidate => !ProfileName.Equals(candidate, key));
        }

        var hasDefaults = false;
        try
        {
            hasDefaults = LoadProfile(key)?.Defaults is { HasAny: true };
        }
        catch (ProfileException)
        {
        }

        var hasProfileClientSecret = File.Exists(Paths.ProfileClientSecretPath(key));
        var stateDir = Paths.StateDirectoryFor(key);
        var savedProgressCount = Directory.Exists(stateDir)
            ? Directory.EnumerateFiles(stateDir, "*.state").Count()
            : 0;

        return new ProfileDeletePreview(wasActive, nextActive, hasDefaults, hasProfileClientSecret, savedProgressCount);
    }

    /// <summary>
    /// Deletes a profile's folder under <c>profiles/</c> (and <c>state/</c> when removing <c>default</c>). If the removed
    /// profile was active, switches to the first remaining profile or clears <c>config.json</c> when none remain.
    /// Callers should remove the profile's token before calling this method.
    /// </summary>
    public ProfileDeleteResult DeleteProfile(string profile)
    {
        var key = ProfileName.Normalize(profile);
        var wasActive = GetActiveProfile() is { } active && ProfileName.Equals(active, key);

        var directory = Paths.ProfileDirectory(key);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }

        if (key == ProfileName.Default && Directory.Exists(Paths.StateDirectory))
        {
            Directory.Delete(Paths.StateDirectory, recursive: true);
        }

        if (LoadConfig()?.ActiveProfile is { } configured && ProfileName.Equals(configured, key))
        {
            ClearActiveProfile();
        }

        if (!wasActive)
        {
            return new ProfileDeleteResult(WasActive: false, NewActiveProfile: null);
        }

        var remaining = ListProfiles();
        if (remaining.Count > 0)
        {
            SetActiveProfile(remaining[0]);
            return new ProfileDeleteResult(WasActive: true, NewActiveProfile: remaining[0]);
        }

        ClearActiveProfile();
        return new ProfileDeleteResult(WasActive: true, NewActiveProfile: null);
    }

    /// <summary>
    /// Whether <paramref name="profile"/> exists on disk (has a profile folder, stored sign-in token, or is set as active in <c>config.json</c>).
    /// </summary>
    public bool Exists(string profile)
    {
        var key = ProfileName.Normalize(profile);
        if (HasProfileOnDisk(key))
        {
            return true;
        }

        return LoadConfig()?.ActiveProfile is { } active && ProfileName.Equals(active, key);
    }

    /// <summary>All existing profiles with their preserved display names: <c>default</c> first when present, then alphabetical order.</summary>
    public IReadOnlyList<string> ListProfiles()
    {
        var byKey = new Dictionary<string, string>(StringComparer.Ordinal);

        if (HasProfileOnDisk(ProfileName.Default))
        {
            byKey[ProfileName.Default] = ProfileName.Default;
        }

        if (LoadConfig()?.ActiveProfile is { } active)
        {
            var key = ProfileName.Normalize(active);
            byKey[key] = GetDisplayName(active);
        }

        if (Directory.Exists(Paths.ProfilesDirectory))
        {
            foreach (var directory in Directory.EnumerateDirectories(Paths.ProfilesDirectory))
            {
                var name = Path.GetFileName(directory);
                if (ProfileName.TryNormalize(name, out var key, out _)
                    && string.Equals(name, key, StringComparison.Ordinal))
                {
                    var fallback = byKey.TryGetValue(key, out var existingDisplay) ? existingDisplay : key;
                    byKey[key] = GetDisplayName(fallback);
                }
            }
        }

        var ordered = new List<string>(byKey.Count);
        if (byKey.Remove(ProfileName.Default, out var defaultName))
        {
            ordered.Add(defaultName);
        }

        ordered.AddRange(byKey.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value));
        return ordered;
    }

    private bool HasProfileOnDisk(string key) =>
        Directory.Exists(Paths.ProfileDirectory(key))
        || new ProtectedTokenDataStore(Paths.TokensDirectory).HasKey<TokenResponse>(key);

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
