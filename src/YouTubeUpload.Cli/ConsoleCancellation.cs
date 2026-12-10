using System.Diagnostics;
using System.Runtime.InteropServices;

namespace YouTubeUpload.Cli;

/// <summary>
/// Turns Ctrl+C and SIGTERM into cancellation of the running command, which then stops quietly. Pressing Ctrl+C again ends the
/// process immediately, in case something doesn't respond to cancellation.
/// </summary>
/// <remarks>
/// This replaces System.CommandLine's own handling, which throws an unhandled exception when a second signal arrives while the
/// command is still running (see <see cref="CliApplication"/>).
/// </remarks>
internal sealed class ConsoleCancellation : IDisposable
{
    /// <summary>Signals this close to the first one count as the same request, such as a quick double press.</summary>
    private static readonly TimeSpan RepeatWindow = TimeSpan.FromMilliseconds(500);

    private readonly CancellationTokenSource source = new();
    private readonly PosixSignalRegistration interrupt;
    private readonly PosixSignalRegistration terminate;
    private long firstSignalTimestamp;

    public ConsoleCancellation()
    {
        interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnSignal);
        terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal);
    }

    public CancellationToken Token => source.Token;

    public void Dispose()
    {
        interrupt.Dispose();
        terminate.Dispose();
        source.Dispose();
    }

    private void OnSignal(PosixSignalContext context)
    {
        var now = Stopwatch.GetTimestamp();
        var first = Interlocked.CompareExchange(ref firstSignalTimestamp, now, 0);
        if (first == 0)
        {
            context.Cancel = true;
            _ = source.CancelAsync();
            return;
        }

        if (Stopwatch.GetElapsedTime(first, now) < RepeatWindow)
        {
            context.Cancel = true;
            return;
        }

        // Let the default handling end the process now. A prompt or progress display may have hidden the cursor.
        ShowCursor();
    }

    private static void ShowCursor()
    {
        try
        {
            if (!Console.IsOutputRedirected)
            {
                Console.CursorVisible = true;
            }
        }
        catch (Exception ex) when (ex is IOException or PlatformNotSupportedException or InvalidOperationException)
        {
        }
    }
}
