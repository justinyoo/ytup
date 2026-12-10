using System.Collections.Frozen;
using System.Globalization;
using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Core.Security;

public enum InputFileKind
{
    Video,
    Thumbnail,
    Caption,
    DescriptionText,
    Metadata,
}

public enum InputFileProblem
{
    NotFound,
    NotAFile,
    AccessDenied,
    ProtectedFile,
    ExtensionNotAllowed,
    TooLarge,
    Empty,
    InvalidContent,
}

public sealed class InputFileRejectedException(InputFileProblem problem, string message) : Exception(message)
{
    public InputFileProblem Problem { get; } = problem;
}

/// <summary>Per-kind allowlists and size limits for input files.</summary>
public static class InputFileRules
{
    public static readonly FrozenSet<string> VideoExtensions = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        ".mp4", ".m4v", ".mov", ".avi", ".wmv", ".flv", ".3gp", ".3gpp", ".webm", ".mkv", ".mpg", ".mpeg", ".mpe", ".mts", ".m2ts", ".ts", ".mxf");

    public static readonly FrozenSet<string> ThumbnailExtensions = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        ".jpg", ".jpeg", ".png");

    public static readonly FrozenSet<string> CaptionExtensions = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        ".srt", ".vtt", ".sbv", ".sub", ".ttml", ".dfxp", ".scc", ".smi", ".sami", ".stl", ".cap");

    public static readonly FrozenSet<string> DescriptionExtensions = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        ".txt", ".md");

    public static readonly FrozenSet<string> MetadataExtensions = FrozenSet.Create(StringComparer.OrdinalIgnoreCase,
        ".json");

    public static FrozenSet<string> ExtensionsFor(InputFileKind kind) => kind switch
    {
        InputFileKind.Video => VideoExtensions,
        InputFileKind.Thumbnail => ThumbnailExtensions,
        InputFileKind.Caption => CaptionExtensions,
        InputFileKind.DescriptionText => DescriptionExtensions,
        InputFileKind.Metadata => MetadataExtensions,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static long MaxBytesFor(InputFileKind kind) => kind switch
    {
        InputFileKind.Video => MetadataLimits.VideoMaxBytes,
        InputFileKind.Thumbnail => MetadataLimits.ThumbnailMaxBytes,
        InputFileKind.Caption => MetadataLimits.CaptionMaxBytes,
        InputFileKind.DescriptionText => MetadataLimits.DescriptionFileMaxBytes,
        InputFileKind.Metadata => MetadataLimits.MetadataFileMaxBytes,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string DisplayName(InputFileKind kind) => kind switch
    {
        InputFileKind.Video => "video",
        InputFileKind.Thumbnail => "thumbnail",
        InputFileKind.Caption => "caption",
        InputFileKind.DescriptionText => "description",
        InputFileKind.Metadata => "metadata",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}

/// <summary>An input file opened and checked by <see cref="InputFileGuard"/>. The stream is the checked file.</summary>
public sealed class OpenedInputFile : IDisposable
{
    internal OpenedInputFile(FileStream stream, string requestedPath, string finalPath, long length, DateTime lastWriteTimeUtc, string? contentType)
    {
        Stream = stream;
        RequestedPath = requestedPath;
        FinalPath = finalPath;
        Length = length;
        LastWriteTimeUtc = lastWriteTimeUtc;
        ContentType = contentType;
    }

    public FileStream Stream { get; }

    /// <summary>The full path that was requested.</summary>
    public string RequestedPath { get; }

    /// <summary>The canonical path of the file that was actually opened.</summary>
    public string FinalPath { get; }

    public string DisplayPath => FileIdentity.ToDisplayPath(FinalPath);

    public long Length { get; }

    public DateTime LastWriteTimeUtc { get; }

    /// <summary>The detected content type, for thumbnails.</summary>
    public string? ContentType { get; }

    public InputFileSnapshot ToSnapshot() => new(RequestedPath, FinalPath, Length, LastWriteTimeUtc);

    /// <summary>Whether this is still the file that was checked earlier.</summary>
    public bool Matches(InputFileSnapshot snapshot) => ToSnapshot().Fingerprint == snapshot.Fingerprint;

    public void Dispose() => Stream.Dispose();
}

/// <summary>
/// Opens input files safely: per-kind extension allowlists and size limits, and a refusal of the client secret file and every file
/// in the app folder, decided on the file that was actually opened rather than on the path text.
/// </summary>
public sealed class InputFileGuard(AppPaths paths, string clientSecretPath)
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];

    public AppPaths Paths { get; } = paths;

    public string ClientSecretPath { get; } = clientSecretPath;

    /// <exception cref="InputFileRejectedException">The file can't be used.</exception>
    public OpenedInputFile Open(string path, InputFileKind kind)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var label = InputFileRules.DisplayName(kind);
        var requestedPath = Path.GetFullPath(path);

        FileStream stream;
        try
        {
            stream = new FileStream(requestedPath, new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.Read,
                Share = FileShare.Read,
                Options = FileOptions.SequentialScan,
            });
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new InputFileRejectedException(InputFileProblem.NotFound, $"The {label} file '{path}' doesn't exist.");
        }
        catch (UnauthorizedAccessException)
        {
            var problem = Directory.Exists(requestedPath) ? InputFileProblem.NotAFile : InputFileProblem.AccessDenied;
            throw new InputFileRejectedException(problem, problem == InputFileProblem.NotAFile
                ? $"The {label} path '{path}' is a folder, not a file."
                : $"Access to the {label} file '{path}' is denied.");
        }
        catch (IOException ex)
        {
            throw new InputFileRejectedException(InputFileProblem.AccessDenied, $"Can't open the {label} file '{path}': {ex.Message}");
        }

        try
        {
            return Check(stream, path, requestedPath, kind, label);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>Opens, checks, and closes the file.</summary>
    /// <exception cref="InputFileRejectedException">The file can't be used.</exception>
    public InputFileSnapshot Inspect(string path, InputFileKind kind)
    {
        using var file = Open(path, kind);
        return file.ToSnapshot();
    }

    private OpenedInputFile Check(FileStream stream, string path, string requestedPath, InputFileKind kind, string label)
    {
        FileIdentity identity;
        try
        {
            identity = FileIdentity.FromHandle(stream.SafeFileHandle, requestedPath);
        }
        catch (IOException)
        {
            throw new InputFileRejectedException(InputFileProblem.NotAFile, $"The {label} path '{path}' isn't a regular file.");
        }

        if (IsProtected(identity))
        {
            throw new InputFileRejectedException(InputFileProblem.ProtectedFile,
                $"The {label} file '{path}' is {AppInfo.Name}'s client secret, token, or state file and can't be used as an input.");
        }

        if (!stream.CanSeek || IsUnixPseudoFile(identity.FinalPath))
        {
            throw new InputFileRejectedException(InputFileProblem.NotAFile, $"The {label} path '{path}' isn't a regular file.");
        }

        var allowed = InputFileRules.ExtensionsFor(kind);
        if (!allowed.Contains(Path.GetExtension(requestedPath)) || !allowed.Contains(Path.GetExtension(identity.FinalPath)))
        {
            throw new InputFileRejectedException(InputFileProblem.ExtensionNotAllowed,
                $"The {label} file '{path}' must have one of these extensions: {string.Join(", ", allowed.Order(StringComparer.Ordinal))}.");
        }

        var length = stream.Length;
        if (length == 0)
        {
            throw new InputFileRejectedException(InputFileProblem.Empty, $"The {label} file '{path}' is empty.");
        }

        var maxBytes = InputFileRules.MaxBytesFor(kind);
        if (length > maxBytes)
        {
            throw new InputFileRejectedException(InputFileProblem.TooLarge,
                $"The {label} file '{path}' is {FormatBytes(length)}; the limit is {FormatBytes(maxBytes)}.");
        }

        string? contentType = null;
        if (kind == InputFileKind.Thumbnail)
        {
            contentType = DetectImageType(stream)
                ?? throw new InputFileRejectedException(InputFileProblem.InvalidContent, $"The {label} file '{path}' isn't a JPEG or PNG image.");
        }

        var lastWrite = File.GetLastWriteTimeUtc(stream.SafeFileHandle);
        return new OpenedInputFile(stream, requestedPath, identity.FinalPath, length, lastWrite, contentType);
    }

    private bool IsProtected(FileIdentity input)
    {
        var appFolder = FileIdentity.TryGetDirectoryFinalPath(Paths.Root);
        if (appFolder is not null && input.IsUnder(appFolder))
        {
            return true;
        }

        foreach (var protectedPath in EnumerateProtectedFiles())
        {
            if (FileIdentity.TryFromPath(protectedPath) is { } protectedIdentity && protectedIdentity.IsSameFileAs(input))
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerable<string> EnumerateProtectedFiles()
    {
        if (File.Exists(ClientSecretPath))
        {
            yield return ClientSecretPath;
        }

        if (!Directory.Exists(Paths.Root))
        {
            yield break;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
        };
        foreach (var file in Directory.EnumerateFiles(Paths.Root, "*", options))
        {
            yield return file;
        }
    }

    private static bool IsUnixPseudoFile(string finalPath) =>
        !OperatingSystem.IsWindows()
        && (finalPath.StartsWith("/dev/", StringComparison.Ordinal)
            || finalPath.StartsWith("/proc/", StringComparison.Ordinal)
            || finalPath.StartsWith("/sys/", StringComparison.Ordinal));

    private static string? DetectImageType(FileStream stream)
    {
        Span<byte> header = stackalloc byte[8];
        var read = stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        stream.Position = 0;

        if (read >= PngSignature.Length && header[..PngSignature.Length].SequenceEqual(PngSignature))
        {
            return "image/png";
        }

        return read >= JpegSignature.Length && header[..JpegSignature.Length].SequenceEqual(JpegSignature) ? "image/jpeg" : null;
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = ["bytes", "KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{bytes:N0} bytes")
            : string.Create(CultureInfo.InvariantCulture, $"{value:0.#} {units[unit]}");
    }
}
