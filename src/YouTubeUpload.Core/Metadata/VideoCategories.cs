using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace YouTubeUpload.Core.Metadata;

/// <summary>Well-known, assignable YouTube video categories.</summary>
public static class VideoCategories
{
    /// <summary>The Movies category, whose videos take a smaller custom thumbnail. It isn't in <see cref="Names"/>; pass it as a numeric ID.</summary>
    public const string MoviesId = "30";

    public static IReadOnlyDictionary<string, string> Names { get; } = new Dictionary<string, string>
    {
        ["1"] = "Film & Animation",
        ["2"] = "Autos & Vehicles",
        ["10"] = "Music",
        ["15"] = "Pets & Animals",
        ["17"] = "Sports",
        ["19"] = "Travel & Events",
        ["20"] = "Gaming",
        ["22"] = "People & Blogs",
        ["23"] = "Comedy",
        ["24"] = "Entertainment",
        ["25"] = "News & Politics",
        ["26"] = "Howto & Style",
        ["27"] = "Education",
        ["28"] = "Science & Technology",
        ["29"] = "Nonprofits & Activism",
    };

    /// <summary>Accepts a numeric category ID or a well-known category name (case-insensitive).</summary>
    public static bool TryResolve(string value, [NotNullWhen(true)] out string? categoryId)
    {
        var trimmed = value.Trim();
        if (trimmed.Length is > 0 and <= 4 && trimmed.All(char.IsAsciiDigit))
        {
            categoryId = trimmed;
            return true;
        }

        categoryId = Names.FirstOrDefault(pair => string.Equals(pair.Value, trimmed, StringComparison.OrdinalIgnoreCase)).Key;
        return categoryId is not null;
    }

    public static string Describe(string categoryId) =>
        Names.TryGetValue(categoryId, out var name) ? $"{categoryId} ({name})" : categoryId;
}

/// <summary>Parses a playlist ID, a playlist URL containing <c>list=</c>, or a YouTube Studio playlist URL.</summary>
public static partial class PlaylistReference
{
    public static bool TryParse(string value, [NotNullWhen(true)] out string? playlistId)
    {
        var candidate = value.Trim();
        if (candidate.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || candidate.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            candidate = TryExtractFromUrl(candidate) ?? string.Empty;
        }

        playlistId = PlaylistIdPattern().IsMatch(candidate) ? candidate : null;
        return playlistId is not null;
    }

    private static string? TryExtractFromUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (GetQueryValue(uri.Query, "list") is { Length: > 0 } fromQuery)
        {
            return fromQuery;
        }

        if (string.Equals(uri.Host, "studio.youtube.com", StringComparison.OrdinalIgnoreCase))
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length >= 2 && string.Equals(segments[0], "playlist", StringComparison.OrdinalIgnoreCase))
            {
                return segments[1];
            }
        }

        return null;
    }

    private static string? GetQueryValue(string query, string name)
    {
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0 && pair[..separator] == name)
            {
                return Uri.UnescapeDataString(pair[(separator + 1)..]);
            }
        }

        return null;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{10,64}$")]
    private static partial Regex PlaylistIdPattern();
}
