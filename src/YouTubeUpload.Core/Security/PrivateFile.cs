using System.Security.Cryptography;

namespace YouTubeUpload.Core.Security;

/// <summary>
/// Files only their owner can read: atomic writes that never expose the content to other users, and checks for group or other
/// access on macOS and Linux. Windows relies on the user profile's ACL, so the permission helpers do nothing there.
/// </summary>
public static class PrivateFile
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const UnixFileMode GroupOrOther =
        UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
        UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

    /// <summary>
    /// Writes <paramref name="content"/> to <paramref name="path"/> through a new temporary file in the same folder, created
    /// owner-only (0600) on macOS and Linux, then renamed over the target. The folder must exist.
    /// </summary>
    public static void WriteAtomic(string path, ReadOnlySpan<byte> content)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))
            ?? throw new ArgumentException("The path has no parent folder.", nameof(path));
        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Convert.ToHexString(RandomNumberGenerator.GetBytes(6))}.tmp");
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                Options = FileOptions.WriteThrough,
            };
            if (!OperatingSystem.IsWindows())
            {
                options.UnixCreateMode = OwnerReadWrite;
            }

            using (var stream = new FileStream(temporaryPath, options))
            {
                stream.Write(content);
            }

            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    /// <summary>
    /// The mode of <paramref name="path"/> when group or other users have any access to it; otherwise (and on Windows, or when the
    /// path doesn't exist) <see langword="null"/>.
    /// </summary>
    public static UnixFileMode? GetLooseMode(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            var mode = File.GetUnixFileMode(path);
            return (mode & GroupOrOther) != 0 ? mode : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Returns the old and new modes if group or other access would be removed from <paramref name="path"/>, without changing the file.</summary>
    public static (UnixFileMode Before, UnixFileMode After)? PreviewRemoveGroupAndOtherAccess(string path)
    {
        if (OperatingSystem.IsWindows() || GetLooseMode(path) is not { } before)
        {
            return null;
        }

        return (before, before & ~GroupOrOther);
    }

    /// <summary>Removes group and other access from <paramref name="path"/>. Returns the old and new modes if anything changed.</summary>
    public static (UnixFileMode Before, UnixFileMode After)? RemoveGroupAndOtherAccess(string path)
    {
        if (OperatingSystem.IsWindows() || PreviewRemoveGroupAndOtherAccess(path) is not { } change)
        {
            return null;
        }

        File.SetUnixFileMode(path, change.After);
        return change;
    }

    /// <summary>Formats the permission bits as octal, such as <c>0600</c>.</summary>
    public static string FormatMode(UnixFileMode mode) => "0" + Convert.ToString((int)mode & 0x1FF, 8).PadLeft(3, '0');
}
