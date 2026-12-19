namespace YouTubeUpload.Core.Auth;

/// <summary>The only OAuth scopes the tool ever requests.</summary>
public static class YouTubeScopes
{
    /// <summary>videos.insert and thumbnails.set.</summary>
    public const string Upload = "https://www.googleapis.com/auth/youtube.upload";

    /// <summary>channels.list (read-only channel title, handle, and ID).</summary>
    public const string ReadOnly = "https://www.googleapis.com/auth/youtube.readonly";

    /// <summary>captions.insert, playlistItems.insert, videos.list, and videos.update.</summary>
    public const string ForceSsl = "https://www.googleapis.com/auth/youtube.force-ssl";

    /// <summary>OpenID Connect subject identifier in the ID token.</summary>
    public const string OpenId = "openid";

    /// <summary>Google account email address in the ID token.</summary>
    public const string Email = "https://www.googleapis.com/auth/userinfo.email";

    public static IReadOnlyList<string> All { get; } = [Upload, ReadOnly, ForceSsl, OpenId, Email];

    /// <summary>Scopes requested at sign-in to identify the Google account and YouTube channel.</summary>
    public static IReadOnlyList<string> Identity { get; } = [ReadOnly, OpenId, Email];

    public static string Normalize(string scope) =>
        string.Equals(scope, "email", StringComparison.OrdinalIgnoreCase) ? Email : scope;

    public static string ShortName(string scope)
    {
        var normalized = Normalize(scope);
        if (normalized == Email)
        {
            return "email";
        }

        if (normalized == OpenId)
        {
            return OpenId;
        }

        return normalized[(normalized.LastIndexOf('/') + 1)..];
    }

    public static bool CanReadChannel(IReadOnlySet<string> granted) =>
        granted.Contains(ReadOnly) || granted.Contains(ForceSsl);

    /// <summary>Parses the space-separated <c>scope</c> value of a token response.</summary>
    public static IReadOnlySet<string> Parse(string? scope) =>
        (scope ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Normalize)
            .ToHashSet(StringComparer.Ordinal);
}
