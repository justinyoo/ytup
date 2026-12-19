using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace YouTubeUpload.Core.Profiles;

public sealed class ProfileException(string message) : Exception(message);

/// <summary>
/// Profile names are case-insensitive kebab-case identifiers using ASCII letters, digits, and single hyphens
/// (leading digits are allowed), normalized to lowercase.
/// </summary>
public static partial class ProfileName
{
    public const string Default = "default";

    public const int MaxLength = 64;

    private static readonly FrozenSet<string> ReservedNames = FrozenSet.Create(StringComparer.Ordinal,
        "con", "prn", "aux", "nul",
        "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9");

    public static bool TryNormalize(string? value, out string normalized, out string error)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            error = "A profile name is required. Use kebab-case with ASCII letters, digits, and hyphens (for example 'work' or '2nd-channel').";
            return false;
        }

        var candidate = value.ToLowerInvariant();
        if (candidate.Length > MaxLength)
        {
            error = $"Profile name '{value}' is too long (at most {MaxLength} characters).";
            return false;
        }

        if (!KebabCasePattern().IsMatch(candidate))
        {
            error = $"'{value}' isn't a valid profile name. Use kebab-case with ASCII letters, digits, and single hyphens (for example 'work' or '2nd-channel').";
            return false;
        }

        if (ReservedNames.Contains(candidate))
        {
            error = $"'{value}' is a reserved operating system name and can't be used as a profile name.";
            return false;
        }

        normalized = candidate;
        error = string.Empty;
        return true;
    }

    /// <exception cref="ProfileException"><paramref name="value"/> isn't a valid profile name.</exception>
    public static string Normalize(string? value) =>
        TryNormalize(value, out var normalized, out var error) ? normalized : throw new ProfileException(error);

    public static bool IsValid(string? value) => TryNormalize(value, out _, out _);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex KebabCasePattern();
}
