using Microsoft.Win32.SafeHandles;

namespace YouTubeUpload.Core.Security;

/// <summary>
/// Identifies the file behind an open handle, independent of how its path was spelled
/// (trailing dots or spaces, 8.3 short names, symbolic links, junctions, or hard links).
/// </summary>
internal sealed record FileIdentity(string FinalPath, ulong VolumeSerialNumber, ulong FileIdLow, ulong FileIdHigh, bool HasFileId)
{
    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public bool IsSameFileAs(FileIdentity other) =>
        (HasFileId && other.HasFileId
            && VolumeSerialNumber == other.VolumeSerialNumber
            && FileIdLow == other.FileIdLow
            && FileIdHigh == other.FileIdHigh)
        || string.Equals(FinalPath, other.FinalPath, PathComparison);

    public bool IsUnder(string directoryFinalPath)
    {
        var directory = directoryFinalPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return FinalPath.StartsWith(directory, PathComparison);
    }

    /// <summary>Identifies the file behind <paramref name="handle"/>, which was opened from <paramref name="openedPath"/>.</summary>
    public static FileIdentity FromHandle(SafeFileHandle handle, string openedPath)
    {
        if (OperatingSystem.IsWindows())
        {
            var finalPath = WindowsFileApi.GetFinalPath(handle)
                ?? throw new IOException("Can't determine which file was opened.");
            var hasId = WindowsFileApi.TryGetFileId(handle, out var volume, out var low, out var high);
            return new FileIdentity(finalPath, volume, low, high, hasId);
        }

        return new FileIdentity(GetUnixFinalPath(handle, openedPath), 0, 0, 0, HasFileId: false);
    }

    public static FileIdentity? TryFromPath(string path)
    {
        try
        {
            using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return FromHandle(handle, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static string? TryGetDirectoryFinalPath(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return null;
        }

        try
        {
            return OperatingSystem.IsWindows()
                ? WindowsFileApi.TryGetDirectoryFinalPath(directory)
                : ResolveRealPath(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Converts a Windows final path (<c>\\?\C:\...</c>, <c>\\?\UNC\server\share\...</c>) to a familiar form.</summary>
    public static string ToDisplayPath(string finalPath)
    {
        if (finalPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            return @"\\" + finalPath[8..];
        }

        return finalPath.StartsWith(@"\\?\", StringComparison.Ordinal) ? finalPath[4..] : finalPath;
    }

    private static string GetUnixFinalPath(SafeFileHandle handle, string openedPath)
    {
        // Linux exposes the opened file through /proc/self/fd; elsewhere resolve the path's symbolic links.
        var descriptorLink = $"/proc/self/fd/{handle.DangerousGetHandle()}";
        try
        {
            var target = new FileInfo(descriptorLink).LinkTarget;
            if (!string.IsNullOrEmpty(target) && target.StartsWith('/'))
            {
                return target;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }

        return ResolveRealPath(openedPath);
    }

    internal static string ResolveRealPath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var root = Path.GetPathRoot(fullPath) ?? "/";
        var pending = new LinkedList<string>(fullPath[root.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries));
        var current = root;
        var hops = 0;

        while (pending.First is { } next)
        {
            pending.RemoveFirst();
            var part = next.Value;
            if (part == ".")
            {
                continue;
            }

            if (part == "..")
            {
                current = Path.GetDirectoryName(current) ?? root;
                continue;
            }

            var candidate = Path.Combine(current, part);
            var target = new FileInfo(candidate).LinkTarget;
            if (target is null)
            {
                current = candidate;
                continue;
            }

            if (++hops > 40)
            {
                throw new IOException("Too many levels of symbolic links.");
            }

            if (Path.IsPathRooted(target))
            {
                current = root;
            }

            var targetParts = target.Split('/', StringSplitOptions.RemoveEmptyEntries);
            for (var i = targetParts.Length - 1; i >= 0; i--)
            {
                pending.AddFirst(targetParts[i]);
            }
        }

        return current;
    }
}
