using System.Text.RegularExpressions;

namespace YouTubeUpload.Core.Security;

/// <summary>
/// Last line of defense for console and error output: masks anything shaped like an OAuth token, authorization code,
/// client secret, or resumable upload session ID.
/// </summary>
public static partial class SecretRedactor
{
    private const string Mask = "***";

    public static string Redact(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text ?? string.Empty;
        }

        text = AccessToken().Replace(text, "ya29." + Mask);
        text = RefreshToken().Replace(text, "1//" + Mask);
        text = ClientSecret().Replace(text, "GOCSPX-" + Mask);
        text = AuthorizationCode().Replace(text, "${prefix}4/" + Mask);
        text = BearerHeader().Replace(text, "${prefix}" + Mask);
        text = SecretField().Replace(text, "${prefix}" + Mask);
        text = UploadSession().Replace(text, "${prefix}" + Mask);
        return text;
    }

    [GeneratedRegex(@"ya29\.[0-9A-Za-z_\-\.]+")]
    private static partial Regex AccessToken();

    [GeneratedRegex(@"1//[0-9A-Za-z_\-]{8,}")]
    private static partial Regex RefreshToken();

    [GeneratedRegex(@"GOCSPX-[0-9A-Za-z_\-]+")]
    private static partial Regex ClientSecret();

    [GeneratedRegex(@"(?<prefix>^|[^0-9A-Za-z])4/[0-9A-Za-z_\-]{10,}")]
    private static partial Regex AuthorizationCode();

    [GeneratedRegex(@"(?<prefix>\bBearer\s+)[0-9A-Za-z_\-\.~+/]+=*", RegexOptions.IgnoreCase)]
    private static partial Regex BearerHeader();

    [GeneratedRegex(@"(?<prefix>""?\b(access_token|refresh_token|id_token|client_secret|code_verifier|code)""?\s*[:=]\s*""?)[^""&\s,}]+", RegexOptions.IgnoreCase)]
    private static partial Regex SecretField();

    [GeneratedRegex(@"(?<prefix>\bupload_id=)[^&\s""]+", RegexOptions.IgnoreCase)]
    private static partial Regex UploadSession();
}
