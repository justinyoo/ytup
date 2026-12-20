using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Cli;

/// <summary>Parses the text forms used by options and prompts.</summary>
internal static class UploadOptionParser
{
    /// <summary>Splits comma-separated tag lists, dropping empty entries.</summary>
    public static IReadOnlyList<string> SplitTags(IEnumerable<string> values) =>
        values.SelectMany(value => value.Split(','))
            .Select(tag => tag.Trim())
            .Where(tag => tag.Length > 0)
            .ToList();

    /// <summary>Parses <c>lang=file</c>; the file is resolved against <paramref name="baseDirectory"/>.</summary>
    public static bool TryParseCaption(string value, string baseDirectory, [NotNullWhen(true)] out CaptionMetadata? caption, out string error)
    {
        var separator = value.IndexOf('=', StringComparison.Ordinal);
        var lang = separator > 0 ? value[..separator].Trim() : string.Empty;
        var file = separator > 0 ? value[(separator + 1)..].Trim().Trim('"', '\'') : string.Empty;
        if (lang.Length == 0 || file.Length == 0)
        {
            caption = null;
            error = $"'{value}' isn't in the form lang=file, for example en=en.srt.";
            return false;
        }

        caption = new CaptionMetadata { Lang = lang, File = Path.GetFullPath(file, baseDirectory) };
        error = string.Empty;
        return true;
    }

    /// <summary>Parses <c>lang=value</c> on the first <c>=</c> for localized titles and inline descriptions.</summary>
    public static bool TryParseLocalizedText(string value, string example, out string lang, out string text, out string error)
    {
        var separator = value.IndexOf('=', StringComparison.Ordinal);
        lang = separator > 0 ? value[..separator].Trim() : string.Empty;
        text = separator > 0 ? value[(separator + 1)..] : string.Empty;
        if (lang.Length == 0 || string.IsNullOrWhiteSpace(text))
        {
            error = $"'{value}' isn't in the form lang=value, for example {example}.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    /// <summary>Parses <c>lang=file</c>; the file is resolved against <paramref name="baseDirectory"/>.</summary>
    public static bool TryParseLocalizedFile(string value, string baseDirectory, out string lang, out string fullPath, out string error)
    {
        var separator = value.IndexOf('=', StringComparison.Ordinal);
        lang = separator > 0 ? value[..separator].Trim() : string.Empty;
        var file = separator > 0 ? value[(separator + 1)..].Trim().Trim('"', '\'') : string.Empty;
        if (lang.Length == 0 || file.Length == 0)
        {
            fullPath = string.Empty;
            error = $"'{value}' isn't in the form lang=file, for example ko=description-ko.md.";
            return false;
        }

        fullPath = Path.GetFullPath(file, baseDirectory);
        error = string.Empty;
        return true;
    }

    /// <summary>Parses an ISO 8601 date and time; without an offset, the local time zone is assumed.</summary>
    public static bool TryParseDateTime(string value, out DateTimeOffset result) =>
        DateTimeOffset.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal | DateTimeStyles.AllowWhiteSpaces, out result);

    public static PrivacyStatus? ParsePrivacy(string? value) => value?.ToLowerInvariant() switch
    {
        null => null,
        "private" => PrivacyStatus.Private,
        "unlisted" => PrivacyStatus.Unlisted,
        "public" => PrivacyStatus.Public,
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    public static VideoLicense? ParseLicense(string? value) => value?.ToLowerInvariant() switch
    {
        null => null,
        "youtube" => VideoLicense.YouTube,
        "creativecommon" => VideoLicense.CreativeCommon,
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };
}
