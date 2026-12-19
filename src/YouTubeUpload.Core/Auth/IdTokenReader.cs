using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;

namespace YouTubeUpload.Core.Auth;

/// <summary>
/// Extracts non-sensitive display claims (such as the Google account email) from an OIDC <c>id_token</c> returned directly by
/// Google's HTTPS token endpoint. Never throws and never exposes the token content.
/// </summary>
public static class IdTokenReader
{
    public static string? TryGetEmail(string? idToken)
    {
        if (string.IsNullOrWhiteSpace(idToken))
        {
            return null;
        }

        var firstDot = idToken.IndexOf('.', StringComparison.Ordinal);
        if (firstDot <= 0)
        {
            return null;
        }

        var secondDot = idToken.IndexOf('.', firstDot + 1);
        if (secondDot <= firstDot + 1 || idToken.IndexOf('.', secondDot + 1) >= 0)
        {
            return null;
        }

        var payloadSegment = idToken.AsSpan(firstDot + 1, secondDot - firstDot - 1);
        byte[]? payloadBytes = null;
        try
        {
            payloadBytes = Base64Url.DecodeFromChars(payloadSegment);
            using var document = JsonDocument.Parse(payloadBytes);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("email", out var emailElement)
                && emailElement.ValueKind == JsonValueKind.String)
            {
                var email = emailElement.GetString()?.Trim();
                return string.IsNullOrEmpty(email) ? null : email;
            }
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentException)
        {
            return null;
        }
        finally
        {
            if (payloadBytes is not null)
            {
                CryptographicOperations.ZeroMemory(payloadBytes);
            }
        }

        return null;
    }
}
