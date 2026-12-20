using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace YouTubeUpload.Core.Metadata;

/// <summary>Parses a YouTube video ID or URL (<c>youtu.be</c>, <c>watch?v=</c>, <c>shorts/</c>, <c>live/</c>, <c>embed/</c>, and YouTube Studio URLs).</summary>
public static partial class VideoReference
{
    public static bool TryParse(string value, [NotNullWhen(true)] out string? videoId)
    {
        videoId = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return TryParseUrl(trimmed, out videoId);
        }

        if (VideoIdPattern().IsMatch(trimmed))
        {
            videoId = trimmed;
            return true;
        }

        return false;
    }

    private static bool TryParseUrl(string value, [NotNullWhen(true)] out string? videoId)
    {
        videoId = null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return false;
        }

        var host = uri.Host.ToLowerInvariant();
        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? candidate = null;

        if (host is "youtu.be" or "www.youtu.be")
        {
            if (segments.Length >= 1)
            {
                candidate = segments[0];
            }
        }
        else if (host is "studio.youtube.com")
        {
            if (segments.Length >= 2 && string.Equals(segments[0], "video", StringComparison.OrdinalIgnoreCase))
            {
                candidate = segments[1];
            }
        }
        else if (host is "youtube.com" or "www.youtube.com" or "m.youtube.com" or "music.youtube.com" or "youtube-nocookie.com" or "www.youtube-nocookie.com")
        {
            if (segments.Length == 1 && string.Equals(segments[0], "watch", StringComparison.OrdinalIgnoreCase))
            {
                candidate = GetQueryValue(uri.Query, "v");
            }
            else if (segments.Length >= 2 && segments[0].ToLowerInvariant() is "shorts" or "live" or "embed" or "v")
            {
                candidate = segments[1];
            }
        }

        if (candidate is not null && VideoIdPattern().IsMatch(candidate))
        {
            videoId = candidate;
            return true;
        }

        return false;
    }

    private static string? GetQueryValue(string query, string name)
    {
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0 && string.Equals(pair[..separator], name, StringComparison.Ordinal))
            {
                return Uri.UnescapeDataString(pair[(separator + 1)..]);
            }
        }

        return null;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex VideoIdPattern();
}
