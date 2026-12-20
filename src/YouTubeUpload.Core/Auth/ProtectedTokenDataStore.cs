using System.Security.Cryptography;
using System.Text;
using Google.Apis.Json;
using Google.Apis.Util.Store;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Auth;

public sealed class CredentialStoreException(string message) : Exception(message);

/// <summary>
/// An <see cref="IDataStore"/> for OAuth tokens in the app folder, protected with <see cref="ProtectedFile"/>
/// (DPAPI on Windows, 0600 elsewhere). It replaces the library's <c>FileDataStore</c>.
/// </summary>
public sealed class ProtectedTokenDataStore(string directory) : IDataStore
{
    private const string Purpose = "oauth-token";
    private const string FilePrefix = "token-";
    private const string FileExtension = ".bin";

    public string Directory { get; } = directory;

    public Task StoreAsync<T>(string key, T value)
    {
        var bytes = Encoding.UTF8.GetBytes(NewtonsoftJsonSerializer.Instance.Serialize(value!));
        try
        {
            ProtectedFile.Write(PathFor<T>(key), bytes, Purpose);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync<T>(string key)
    {
        ProtectedFile.Delete(PathFor<T>(key));
        return Task.CompletedTask;
    }

    public bool HasKey<T>(string key) => File.Exists(PathFor<T>(key));

    /// <exception cref="CredentialStoreException">The stored value can't be decrypted or parsed.</exception>
    public Task<T> GetAsync<T>(string key)
    {
        var profileFlag = string.Equals(key, ProfileName.Default, StringComparison.Ordinal) ? string.Empty : $" --profile {key}";
        byte[]? bytes;
        try
        {
            bytes = ProtectedFile.Read(PathFor<T>(key), Purpose);
        }
        catch (ProtectedFileException ex)
        {
            throw new CredentialStoreException($"{ex.Message} Run '{AppInfo.Name} auth logout{profileFlag}' and then '{AppInfo.Name} auth login{profileFlag}'.");
        }

        if (bytes is null)
        {
            return Task.FromResult(default(T)!);
        }

        try
        {
            return Task.FromResult(NewtonsoftJsonSerializer.Instance.Deserialize<T>(Encoding.UTF8.GetString(bytes)));
        }
        catch (Exception)
        {
            // The parser's message could quote the token, so it is never surfaced.
            throw new CredentialStoreException($"The stored sign-in is corrupted. Run '{AppInfo.Name} auth logout{profileFlag}' and then '{AppInfo.Name} auth login{profileFlag}'.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    public Task ClearAsync()
    {
        DeleteAll();
        return Task.CompletedTask;
    }

    /// <summary>Counts stored token files without modifying them.</summary>
    public int CountAll()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return 0;
        }

        return System.IO.Directory.EnumerateFiles(Directory, FilePrefix + "*" + FileExtension).Count();
    }

    /// <summary>Counts stored token files that do not correspond to any key in <paramref name="knownKeys"/>.</summary>
    public int CountOrphans<T>(IEnumerable<string> knownKeys)
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return 0;
        }

        var knownPaths = new HashSet<string>(
            knownKeys.Select(PathFor<T>),
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        return System.IO.Directory.EnumerateFiles(Directory, FilePrefix + "*" + FileExtension)
            .Count(file => !knownPaths.Contains(file));
    }

    /// <summary>Deletes every stored token and returns how many there were.</summary>
    public int DeleteAll()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return 0;
        }

        var deleted = 0;
        foreach (var file in System.IO.Directory.EnumerateFiles(Directory, FilePrefix + "*" + FileExtension))
        {
            File.Delete(file);
            deleted++;
        }

        return deleted;
    }

    internal string PathFor<T>(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{typeof(T).FullName}-{key}"));
        return Path.Combine(Directory, FilePrefix + Convert.ToHexStringLower(hash.AsSpan(0, 16)) + FileExtension);
    }
}
