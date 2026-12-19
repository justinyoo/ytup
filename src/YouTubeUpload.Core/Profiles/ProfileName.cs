using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace YouTubeUpload.Core.Profiles;

public sealed class ProfileException(string message) : Exception(message);

/// <summary>
/// Profile names are case-insensitive kebab-case identifiers using ASCII letters, digits, and single hyphens
/// (leading digits are allowed). Matching and storage keys use lowercase, while display preserves the casing the user entered
/// (except the built-in <c>default</c> profile, which is always lowercase).
/// </summary>
public static partial class ProfileName
{
    public const string Default = "default";

    public const int MaxLength = 64;

    private static readonly FrozenSet<string> ReservedNames = FrozenSet.Create(StringComparer.Ordinal,
        "con", "prn", "aux", "nul",
        "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
        "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9");

    public static bool TryValidate(string? value, out string displayName, out string key, out string error)
    {
        displayName = string.Empty;
        key = string.Empty;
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

        key = candidate;
        displayName = candidate == Default ? Default : value;
        error = string.Empty;
        return true;
    }

    public static bool TryNormalize(string? value, out string normalized, out string error) =>
        TryValidate(value, out _, out normalized, out error);

    /// <summary>Returns the canonical lowercase lookup/storage key.</summary>
    /// <exception cref="ProfileException"><paramref name="value"/> isn't a valid profile name.</exception>
    public static string Normalize(string? value) =>
        TryValidate(value, out _, out var key, out var error) ? key : throw new ProfileException(error);

    /// <summary>Validates <paramref name="value"/> and preserves its original casing (except <c>default</c>).</summary>
    /// <exception cref="ProfileException"><paramref name="value"/> isn't a valid profile name.</exception>
    public static string Validate(string? value) =>
        TryValidate(value, out var displayName, out _, out var error) ? displayName : throw new ProfileException(error);

    public static bool IsValid(string? value) => TryValidate(value, out _, out _, out _);

    public static bool Equals(string? left, string? right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex KebabCasePattern();
}
