using System.Security.Cryptography;
using System.Text;

namespace YouTubeUpload.Core.Security;

/// <summary>
/// Stores small secrets (tokens, upload state) in the app folder: encrypted with DPAPI for the current user on Windows,
/// owner-only (0600) elsewhere. Writes are atomic.
/// </summary>
public static class ProtectedFile
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    public static string ProtectionDescription => OperatingSystem.IsWindows()
        ? "encrypted with Windows DPAPI (current user)"
        : "owner-only file permissions (0600)";

    public static void Write(string path, ReadOnlySpan<byte> plaintext, string purpose)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))
            ?? throw new ArgumentException("The path has no parent folder.", nameof(path));
        AppPaths.EnsurePrivateDirectory(directory);

        var payload = OperatingSystem.IsWindows()
            ? ProtectedData.Protect(plaintext.ToArray(), Entropy(purpose), DataProtectionScope.CurrentUser)
            : plaintext.ToArray();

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
                stream.Write(payload);
            }

            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    /// <summary>Reads a protected file, or returns <see langword="null"/> if it doesn't exist.</summary>
    /// <exception cref="ProtectedFileException">The file exists but can't be read or decrypted.</exception>
    public static byte[]? Read(string path, string purpose)
    {
        byte[] payload;
        try
        {
            payload = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ProtectedFileException($"Can't read {Path.GetFileName(path)}.");
        }

        if (!OperatingSystem.IsWindows())
        {
            return payload;
        }

        try
        {
            return ProtectedData.Unprotect(payload, Entropy(purpose), DataProtectionScope.CurrentUser);
        }
        catch (CryptographicException)
        {
            // Never include the payload or the exception message.
            throw new ProtectedFileException($"Can't decrypt {Path.GetFileName(path)}. It may be corrupted or belong to another Windows user.");
        }
    }

    public static bool Delete(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    private static byte[] Entropy(string purpose) => Encoding.UTF8.GetBytes($"{AppInfo.Name}/{purpose}/v1");
}

public sealed class ProtectedFileException(string message) : Exception(message);
