using Spectre.Console;
using YouTubeUpload.Cli.Json;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Playlists;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Update;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Cli;

/// <summary>Turns exceptions into redacted messages and exit codes. Ctrl+C is handled by <see cref="CliApplication"/>.</summary>
internal static class ErrorReporter
{
    public static int Report(CliEnvironment environment, Exception exception, bool verbose)
    {
        var console = environment.ErrorConsole;
        var (exitCode, message, hint, _, _, _) = Classify(exception, verbose);

        console.MarkupLine($"[red]error:[/] {Markup.Escape(SecretRedactor.Redact(message))}");
        if (hint is not null)
        {
            console.MarkupLine($"[grey]{Markup.Escape(hint)}[/]");
        }

        if (verbose)
        {
            console.WriteLine(SecretRedactor.Redact(exception.ToString()));
        }

        return exitCode;
    }

    public static int ReportJson(CliEnvironment environment, string command, Exception exception, bool verbose)
    {
        var (exitCode, message, hint, videoId, playlistId, step) = Classify(exception, verbose);
        if (verbose)
        {
            environment.ErrorConsole.WriteLine(SecretRedactor.Redact(exception.ToString()));
        }

        return CliJsonWriter.WriteError(environment, command, exitCode, message, hint, videoId: videoId, playlistId: playlistId, step: step);
    }

    private static (int ExitCode, string Message, string? Hint, string? VideoId, string? PlaylistId, string? Step) Classify(Exception exception, bool verbose) =>
        exception switch
        {
            AuthenticationRequiredException or AuthenticationFailedException or ClientSecretsException or CredentialStoreException or OAuthStateMismatchException
                => (ExitCodes.AuthenticationError, exception.Message, null, null, null, null),
            InputFileRejectedException or ProfileException or CliUsageException
                => (ExitCodes.InvalidInput, exception.Message, null, null, null, null),
            UploadStepFailedException failed
                => (ExitCodes.Error, failed.Message, DescribeResume(failed), failed.VideoId, null, failed.Step.Title),
            UpdateStepFailedException failed
                => (ExitCodes.Error, failed.Message, $"Earlier update steps for video {failed.VideoId} may have already succeeded on YouTube. Fix the problem and run the command again.", failed.VideoId, null, failed.Step.Title),
            PlaylistStepFailedException failed
                => (ExitCodes.Error, failed.Message, DescribePlaylistFailure(failed), null, failed.PlaylistId, failed.Step.Title),
            UploadException or UploadStateException or YouTubeApiException
                => (ExitCodes.Error, exception.Message, null, null, null, null),
            _ => (ExitCodes.Error, $"Unexpected error ({exception.GetType().Name}): {exception.Message}", verbose ? null : "Run with --verbose for details.", null, null, null),
        };

    private static string DescribeResume(UploadStepFailedException failed) => failed.VideoId is null
        ? "Progress is saved. Run the same command again to resume."
        : $"The video ({failed.VideoId}) is still private unless it was already published. Progress is saved; fix the problem and run the same command again to resume.";

    private static string? DescribePlaylistFailure(PlaylistStepFailedException failed) => failed.PlaylistId is null
        ? null
        : $"Earlier steps for playlist {failed.PlaylistId} may have already succeeded on YouTube. Fix the problem and run the command again.";
}
