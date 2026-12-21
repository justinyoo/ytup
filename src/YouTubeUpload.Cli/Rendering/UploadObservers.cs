using Spectre.Console;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Cli.Rendering;

/// <summary>Line-by-line progress for logs and redirected output.</summary>
internal sealed class PlainUploadObserver(IAnsiConsole console) : IUploadObserver
{
    private int lastReportedTenth = -1;

    public void OnStepStarted(UploadStep step, int number, int total)
    {
        lastReportedTenth = -1;
        console.MarkupLine($"[[{number}/{total}]] {Markup.Escape(step.Title)}…");
    }

    public void OnUploadProgress(long bytesSent, long totalBytes)
    {
        var percent = totalBytes <= 0 ? 100 : (int)(bytesSent * 100 / totalBytes);
        if (percent / 10 <= lastReportedTenth)
        {
            return;
        }

        lastReportedTenth = percent / 10;
        console.MarkupLine($"      {percent}% ({InputFileGuard.FormatBytes(bytesSent)} of {InputFileGuard.FormatBytes(totalBytes)})");
    }

    public void OnStepCompleted(UploadStep step) => console.MarkupLine("      [green]done[/]");

    public void OnWarning(string message) => console.MarkupLine($"[yellow]warning:[/] {Markup.Escape(message)}");
}

/// <summary>Live progress bars for an interactive terminal.</summary>
internal sealed class LiveUploadObserver(IAnsiConsole console) : IUploadObserver
{
    private readonly List<string> warnings = [];
    private ProgressContext? context;
    private ProgressTask? current;
    private string currentTitle = string.Empty;

    public async Task<T> RunAsync<T>(Func<Task<T>> work)
    {
        try
        {
            return await console.Progress()
                .AutoClear(false)
                .HideCompleted(false)
                .Columns(new TaskDescriptionColumn { Alignment = Justify.Left }, new ProgressBarColumn(), new PercentageColumn(), new RemainingTimeColumn(), new SpinnerColumn())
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

    public void OnStepStarted(UploadStep step, int number, int total)
    {
        currentTitle = $"[[{number}/{total}]] {Markup.Escape(step.Title)}";
        current = context!.AddTask(currentTitle, maxValue: 1);
        current.IsIndeterminate = step.Kind != UploadStepKind.Upload;
    }

    public void OnUploadProgress(long bytesSent, long totalBytes)
    {
        if (current is null)
        {
            return;
        }

        current.MaxValue = Math.Max(1, totalBytes);
        current.Value = bytesSent;
        current.Description = $"{currentTitle} [grey]{InputFileGuard.FormatBytes(bytesSent)} / {InputFileGuard.FormatBytes(totalBytes)}[/]";
    }

    public void OnStepCompleted(UploadStep step)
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
internal sealed class CollectingUploadObserver(IAnsiConsole? verboseErrorConsole = null) : IUploadObserver
{
    private readonly List<string> warnings = [];

    public IReadOnlyList<string> Warnings => warnings;

    public void OnStepStarted(UploadStep step, int number, int total) =>
        verboseErrorConsole?.MarkupLine($"[[{number}/{total}]] {Markup.Escape(step.Title)}…");

    public void OnUploadProgress(long bytesSent, long totalBytes)
    {
    }

    public void OnStepCompleted(UploadStep step) =>
        verboseErrorConsole?.MarkupLine("      [green]done[/]");

    public void OnWarning(string message) => warnings.Add(message);
}
