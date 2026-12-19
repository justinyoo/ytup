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

    public IReadOnlyList<string> Playlists { get; init; } = [];

    /// <summary>The visibility last applied; <see cref="PrivacyStatus.Private"/> once the video is uploaded.</summary>
    public PrivacyStatus? AppliedPrivacy { get; init; }

    public DateTimeOffset? AppliedPublishAt { get; init; }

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

public interface IUploadStateStore
{
    /// <summary>Where the state for <paramref name="key"/> lives, for diagnostics.</summary>
    string Describe(string key);

    /// <exception cref="UploadStateException">Saved state exists but can't be read.</exception>
    UploadState? Load(string key);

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
