namespace YouTubeUpload.Core.Auth;

/// <summary>The only OAuth scopes the tool ever requests.</summary>
public static class YouTubeScopes
{
    /// <summary>videos.insert and thumbnails.set.</summary>
    public const string Upload = "https://www.googleapis.com/auth/youtube.upload";

    /// <summary>captions.insert, playlistItems.insert, videos.list, and videos.update.</summary>
    public const string ForceSsl = "https://www.googleapis.com/auth/youtube.force-ssl";

    public static IReadOnlyList<string> All { get; } = [Upload, ForceSsl];

    public static string ShortName(string scope) => scope[(scope.LastIndexOf('/') + 1)..];

    /// <summary>Parses the space-separated <c>scope</c> value of a token response.</summary>
    public static IReadOnlySet<string> Parse(string? scope) =>
        (scope ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
}
