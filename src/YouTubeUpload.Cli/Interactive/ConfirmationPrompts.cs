using Spectre.Console;

namespace YouTubeUpload.Cli.Interactive;

/// <summary>Creates <see cref="ConfirmationPrompt"/> instances with the default choice capitalized (<c>[y/N] (N)</c> or <c>[Y/n] (Y)</c>).</summary>
internal static class ConfirmationPrompts
{
    public static ConfirmationPrompt Create(string prompt, bool defaultValue) => new(prompt)
    {
        DefaultValue = defaultValue,
        Yes = defaultValue ? 'Y' : 'y',
        No = defaultValue ? 'n' : 'N',
    };
}
