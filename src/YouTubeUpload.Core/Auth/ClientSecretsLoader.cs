using System.Security.Cryptography;
using System.Text.Json;
using Google.Apis.Auth.OAuth2;

namespace YouTubeUpload.Core.Auth;

public sealed class ClientSecretsException(string message) : Exception(message);

/// <summary>
/// Reads a Desktop app OAuth client file (client_secret.json). Errors never include the file's content or a parser message,
/// which could echo the secret.
/// </summary>
public static class ClientSecretsLoader
{
    /// <summary>The largest OAuth client file accepted. Real files are under 1 KB.</summary>
    public const long MaxBytes = 64 * 1024;

    public static ClientSecrets Load(string path)
    {
        var fileName = Path.GetFileName(path);
        byte[] bytes;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                throw new ClientSecretsException(
                    $"No OAuth client file at '{path}'. Download the JSON for a Desktop app OAuth client from Google Cloud Console and install it with '{AppInfo.Name} auth init', " +
                    $"or pass --client-secret (or set {AppInfo.ClientSecretEnvironmentVariable}).");
            }

            if (info.Length > MaxBytes)
            {
                throw Invalid(fileName);
            }

            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ClientSecretsException($"Can't read the OAuth client file '{path}'.");
        }

        try
        {
            return Parse(bytes, fileName);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>Parses the content of a Desktop app OAuth client file. The caller owns (and clears) <paramref name="content"/>.</summary>
    /// <param name="fileName">The file name used in error messages.</param>
    public static ClientSecrets Parse(byte[] content, string fileName)
    {
        if (content.LongLength > MaxBytes)
        {
            throw Invalid(fileName);
        }

        try
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("installed", out var installed)
                && installed.ValueKind == JsonValueKind.Object)
            {
                var clientId = GetString(installed, "client_id");
                if (string.IsNullOrWhiteSpace(clientId))
                {
                    throw Invalid(fileName);
                }

                return new ClientSecrets { ClientId = clientId, ClientSecret = GetString(installed, "client_secret") };
            }

            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("web", out _))
            {
                throw new ClientSecretsException(
                    $"'{fileName}' belongs to a Web application OAuth client. Create a Desktop app OAuth client in Google Cloud Console and download its JSON instead.");
            }

            throw Invalid(fileName);
        }
        catch (JsonException)
        {
            throw Invalid(fileName);
        }
    }

    /// <summary>A recognizable but shortened client ID, for status output.</summary>
    public static string DescribeClientId(string clientId)
    {
        var dash = clientId.IndexOf('-', StringComparison.Ordinal);
        var prefix = dash > 0 ? clientId[..dash] : clientId[..Math.Min(6, clientId.Length)];
        return $"{prefix}-…{(clientId.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal) ? ".apps.googleusercontent.com" : string.Empty)}";
    }

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    internal static ClientSecretsException Invalid(string fileName) =>
        new($"'{fileName}' isn't a valid OAuth client file. Download the JSON for a Desktop app OAuth client from Google Cloud Console.");
}
