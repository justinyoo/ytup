using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace YouTubeUpload.Core.Security;

/// <summary>Finds the user's Downloads folder, where browsers save the OAuth client file.</summary>
public static unsafe partial class DownloadsFolder
{
    private static readonly Guid DownloadsFolderId = new("374DE290-123F-4565-9164-39C4925E467B");

    /// <summary>
    /// The Downloads known folder on Windows (which follows OneDrive or a moved folder), <c>XDG_DOWNLOAD_DIR</c> on Linux when set,
    /// and otherwise <c>Downloads</c> in the home directory. <see langword="null"/> when the home directory is unknown.
    /// </summary>
    public static string? Find(Func<string, string?> getEnvironmentVariable)
    {
        if (OperatingSystem.IsWindows() && TryGetWindowsDownloadsFolder() is { } knownFolder)
        {
            return knownFolder;
        }

        if (OperatingSystem.IsLinux() && getEnvironmentVariable("XDG_DOWNLOAD_DIR") is { Length: > 0 } xdg && Path.IsPathFullyQualified(xdg))
        {
            return xdg;
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify);
        return string.IsNullOrWhiteSpace(home) ? null : Path.Combine(home, "Downloads");
    }

    [SupportedOSPlatform("windows")]
    private static string? TryGetWindowsDownloadsFolder()
    {
        var folderId = DownloadsFolderId;
        char* path = null;
        try
        {
            return SHGetKnownFolderPath(&folderId, 0, 0, &path) == 0 && path is not null ? new string(path) : null;
        }
        finally
        {
            // The shell allocates the string even when the call fails.
            Marshal.FreeCoTaskMem((nint)path);
        }
    }

    [LibraryImport("shell32.dll")]
    [SupportedOSPlatform("windows")]
    private static partial int SHGetKnownFolderPath(Guid* rfid, uint dwFlags, nint hToken, char** ppszPath);
}
