using Spectre.Console;
using YouTubeUpload.Core.Playlists;

namespace YouTubeUpload.Cli.Rendering;

/// <summary>Line-by-line progress for playlist commands when output isn't an interactive terminal.</summary>
internal sealed class PlainPlaylistObserver(IAnsiConsole console) : IPlaylistObserver
{
    public void OnStepStarted(PlaylistStep step, int number, int total) =>
        console.MarkupLine($"[[{number}/{total}]] {Markup.Escape(step.Title)}…");

    public void OnStepCompleted(PlaylistStep step) => console.MarkupLine("      [green]done[/]");

    public void OnWarning(string message) => console.MarkupLine($"[yellow]warning:[/] {Markup.Escape(message)}");
}

/// <summary>Live progress bars for playlist commands in an interactive terminal.</summary>
internal sealed class LivePlaylistObserver(IAnsiConsole console) : IPlaylistObserver
{
    private readonly List<string> warnings = [];
    private ProgressContext? context;
    private ProgressTask? current;

    public async Task<T> RunAsync<T>(Func<Task<T>> work)
    {
        try
        {
            return await console.Progress()
                .AutoClear(false)
                .HideCompleted(false)
                .Columns(new TaskDescriptionColumn { Alignment = Justify.Left }, new ProgressBarColumn(), new SpinnerColumn())
                .StartAsync(async progressContext =>
                {
                    context = progressContext;
                    return await work().ConfigureAwait(false);
                })
                .ConfigureAwait(false);
        }
        finally
        {
            foreach (var warning in warnings)
            {
                console.MarkupLine($"[yellow]warning:[/] {Markup.Escape(warning)}");
            }
        }
    }

    public void OnStepStarted(PlaylistStep step, int number, int total)
    {
        current = context!.AddTask($"[[{number}/{total}]] {Markup.Escape(step.Title)}", maxValue: 1);
        current.IsIndeterminate = true;
    }

    public void OnStepCompleted(PlaylistStep step)
    {
        if (current is null)
        {
            return;
        }

        current.IsIndeterminate = false;
        current.Value = current.MaxValue;
        current.StopTask();
    }

    public void OnWarning(string message) => warnings.Add(message);
}

/// <summary>Quiet observer for <c>--json</c> mode that captures warnings without writing to standard output.</summary>
internal sealed class CollectingPlaylistObserver(IAnsiConsole? verboseErrorConsole = null) : IPlaylistObserver
{
    private readonly List<string> warnings = [];

    public IReadOnlyList<string> Warnings => warnings;

    public void OnStepStarted(PlaylistStep step, int number, int total) =>
        verboseErrorConsole?.MarkupLine($"[[{number}/{total}]] {Markup.Escape(step.Title)}…");

    public void OnStepCompleted(PlaylistStep step) =>
        verboseErrorConsole?.MarkupLine("      [green]done[/]");

    public void OnWarning(string message) => warnings.Add(message);
}
