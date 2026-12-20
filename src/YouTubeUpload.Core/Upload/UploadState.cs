using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Upload;

/// <summary>Per-video progress, saved after every step so that a re-run resumes where the last run stopped.</summary>
public sealed record UploadState
{
    public int Version { get; init; } = 1;

    public required string VideoPath { get; init; }

    public required string VideoFingerprint { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>The resumable upload session URI. It works like a capability, which is why state files are protected.</summary>
    public string? UploadSessionUri { get; init; }

    public string? VideoId { get; init; }

    public string? ChannelId { get; init; }

    public string? ChannelTitle { get; init; }

    public string? ThumbnailFingerprint { get; init; }

    /// <summary>Added caption tracks, by <see cref="CaptionTrack.Key"/>.</summary>
    public IReadOnlyList<string> Captions { get; init; } = [];

    /// <summary>Last uploaded fingerprint per caption track key, used to skip unchanged captions when reusing <c>--meta</c> on update.</summary>
    public IReadOnlyDictionary<string, string>? CaptionFingerprints { get; init; }

    public IReadOnlyList<string> Playlists { get; init; } = [];

    /// <summary>The visibility last applied; <see cref="PrivacyStatus.Private"/> once the video is uploaded.</summary>
    public PrivacyStatus? AppliedPrivacy { get; init; }

    public DateTimeOffset? AppliedPublishAt { get; init; }

    /// <summary>Hashes and status flags last sent to YouTube, used to warn when <c>upload</c> is re-run with changed metadata.</summary>
    public AppliedMetadataState? AppliedMetadata { get; init; }

    /// <summary>The state key for the <c>default</c> profile: a SHA-256 hash of the video's canonical path, size, and last-write time.</summary>
    public static string KeyFor(InputFileSnapshot video) => KeyFor(video, ProfileName.Default);

    /// <summary>
    /// The state key for <paramref name="profile"/>. For <c>default</c>, this matches the legacy video-only hash so existing
    /// saved progress resumes without migration; for other profiles, the profile name is included so the same video can be
    /// uploaded to multiple channels independently.
    /// </summary>
    public static string KeyFor(InputFileSnapshot video, string profile)
    {
        var normalized = ProfileName.Normalize(profile);
        var path = OperatingSystem.IsWindows() ? video.FinalPath.ToUpperInvariant() : video.FinalPath;
        var payload = normalized == ProfileName.Default
            ? $"{path}|{video.Length}|{video.LastWriteTimeUtc.Ticks}"
            : $"{normalized}|{path}|{video.Length}|{video.LastWriteTimeUtc.Ticks}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
    }
}

public sealed record AppliedMetadataState
{
    public string? TitleHash { get; init; }

    public string? DescriptionHash { get; init; }

    public string? TagsHash { get; init; }

    public string? CategoryId { get; init; }

    public string? Language { get; init; }

    public string? LocalizationsHash { get; init; }

    public bool? Embeddable { get; init; }

    public string? License { get; init; }

    public bool? PublicStatsViewable { get; init; }

    public bool? SelfDeclaredMadeForKids { get; init; }

    public bool? ContainsSyntheticMedia { get; init; }

    public static AppliedMetadataState FromRequest(UploadRequest request) => new()
    {
        TitleHash = HashText(request.Title),
        DescriptionHash = HashDescription(request.Description),
        TagsHash = HashTags(request.Tags),
        CategoryId = request.CategoryId,
        Language = request.Language,
        LocalizationsHash = HashLocalizations(request.Localizations),
        Embeddable = request.Embeddable,
        License = request.License?.ToApiValue(),
        PublicStatsViewable = request.PublicStatsViewable,
        SelfDeclaredMadeForKids = request.SelfDeclaredMadeForKids,
        ContainsSyntheticMedia = request.ContainsSyntheticMedia,
    };

    public static IReadOnlyList<string> FindChangedFields(AppliedMetadataState applied, UploadRequest request, bool includeStatusFlags)
    {
        var changed = new List<string>();
        if (!string.Equals(applied.TitleHash, HashText(request.Title), StringComparison.Ordinal))
        {
            changed.Add("title");
        }

        if (!string.Equals(applied.DescriptionHash, HashDescription(request.Description), StringComparison.Ordinal))
        {
            changed.Add("description");
        }

        if (!string.Equals(applied.TagsHash, HashTags(request.Tags), StringComparison.Ordinal))
        {
            changed.Add("tags");
        }

        if (!string.Equals(applied.CategoryId, request.CategoryId, StringComparison.Ordinal))
        {
            changed.Add("category");
        }

        if (!string.Equals(applied.Language, request.Language, StringComparison.OrdinalIgnoreCase))
        {
            changed.Add("language");
        }

        if (!string.Equals(applied.LocalizationsHash, HashLocalizations(request.Localizations), StringComparison.Ordinal))
        {
            changed.Add("localizations");
        }

        if (includeStatusFlags)
        {
            if (request.Embeddable is not null && applied.Embeddable != request.Embeddable)
            {
                changed.Add("embeddable");
            }

            if (request.License is not null && !string.Equals(applied.License, request.License.Value.ToApiValue(), StringComparison.Ordinal))
            {
                changed.Add("license");
            }

            if (request.PublicStatsViewable is not null && applied.PublicStatsViewable != request.PublicStatsViewable)
            {
                changed.Add("publicStatsViewable");
            }

            if (request.SelfDeclaredMadeForKids is not null && applied.SelfDeclaredMadeForKids != request.SelfDeclaredMadeForKids)
            {
                changed.Add("selfDeclaredMadeForKids");
            }

            if (request.ContainsSyntheticMedia is not null && applied.ContainsSyntheticMedia != request.ContainsSyntheticMedia)
            {
                changed.Add("containsSyntheticMedia");
            }
        }

        return changed;
    }

    public static string HashText(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    public static string HashDescription(string? description) =>
        HashText(string.IsNullOrEmpty(description) ? string.Empty : MetadataValidator.NormalizeText(description));

    public static string HashTags(IReadOnlyList<string> tags) =>
        HashText(string.Join('\0', tags));

    public static string HashLocalizations(IEnumerable<LocalizedMetadata> localizations)
    {
        var canonical = string.Join(
            '\u001e',
            localizations
                .OrderBy(item => item.Language.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(item => $"{item.Language.Trim().ToLowerInvariant()}\u001f{item.Title}\u001f{MetadataValidator.NormalizeText(item.Description)}"));
        return HashText(canonical);
    }
}

public sealed record StoredUploadState(string Key, UploadState State);

public interface IUploadStateStore
{
    /// <summary>Where the state for <paramref name="key"/> lives, for diagnostics.</summary>
    string Describe(string key);

    /// <exception cref="UploadStateException">Saved state exists but can't be read.</exception>
    UploadState? Load(string key);

    /// <summary>Finds the most recently updated saved state matching <paramref name="videoId"/>, or <see langword="null"/>.</summary>
    StoredUploadState? FindByVideoId(string videoId);

    void Save(string key, UploadState state);

    void Delete(string key);
}

public sealed class UploadStateException(string message) : Exception(message);

/// <summary>
/// Keeps upload state in the app folder, protected like tokens: <c>state/</c> for <c>default</c> and
/// <c>profiles/&lt;name&gt;/state/</c> for other profiles.
/// </summary>
public sealed class ProtectedUploadStateStore(AppPaths paths, string profile = ProfileName.Default) : IUploadStateStore
{
    private const string Purpose = "upload-state";

    private readonly string directory = paths.StateDirectoryFor(profile);

    public string Directory => directory;

    public string Describe(string key) => PathFor(key);

    public UploadState? Load(string key)
    {
        byte[]? bytes;
        try
        {
            bytes = ProtectedFile.Read(PathFor(key), Purpose);
        }
        catch (ProtectedFileException ex)
        {
            throw new UploadStateException($"Saved progress for this video can't be read ({ex.Message}). Re-run with --restart to start over.");
        }

        if (bytes is null)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(bytes, UploadStateJsonContext.Default.UploadState);
        }
        catch (JsonException)
        {
            throw new UploadStateException("Saved progress for this video is corrupted. Re-run with --restart to start over.");
        }
    }

    public void Save(string key, UploadState state) =>
        ProtectedFile.Write(PathFor(key), JsonSerializer.SerializeToUtf8Bytes(state, UploadStateJsonContext.Default.UploadState), Purpose);

    public StoredUploadState? FindByVideoId(string videoId)
    {
        if (string.IsNullOrWhiteSpace(videoId) || !System.IO.Directory.Exists(directory))
        {
            return null;
        }

        StoredUploadState? best = null;
        foreach (var path in System.IO.Directory.EnumerateFiles(directory, "*.state"))
        {
            var key = Path.GetFileNameWithoutExtension(path);
            if (key.Length != 64 || !key.All(char.IsAsciiHexDigitLower))
            {
                continue;
            }

            UploadState? state;
            try
            {
                state = Load(key);
            }
            catch (UploadStateException)
            {
                continue;
            }

            if (state is null || !string.Equals(state.VideoId, videoId, StringComparison.Ordinal))
            {
                continue;
            }

            if (best is null || state.UpdatedAt > best.State.UpdatedAt)
            {
                best = new StoredUploadState(key, state);
            }
        }

        return best;
    }

    public void Delete(string key) => ProtectedFile.Delete(PathFor(key));

    private string PathFor(string key)
    {
        if (key.Length != 64 || !key.All(char.IsAsciiHexDigitLower))
        {
            throw new ArgumentException("Invalid state key.", nameof(key));
        }

        return Path.Combine(directory, key + ".state");
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(UploadState))]
internal sealed partial class UploadStateJsonContext : JsonSerializerContext;
