using Spectre.Console;
using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Cli.Rendering;

internal static class IssueRenderer
{
    public static void Render(IAnsiConsole console, IReadOnlyList<ValidationIssue> issues)
    {
        foreach (var issue in issues.OrderBy(issue => issue.Severity))
        {
            var label = issue.Severity == IssueSeverity.Error ? "[red]error[/]" : "[yellow]warning[/]";
            console.MarkupLine($"{label} [bold]{Markup.Escape(issue.Field)}[/]: {Markup.Escape(issue.Message)}");
        }
    }
}
