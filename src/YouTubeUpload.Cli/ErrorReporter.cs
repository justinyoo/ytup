using Spectre.Console;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Cli;

/// <summary>Turns exceptions into redacted messages and exit codes.</summary>
internal static class ErrorReporter
{
    public static int Report(CliEnvironment environment, Exception exception, bool verbose)
    {
        var console = environment.ErrorConsole;
        var (exitCode, message, hint) = exception switch
        {
            OperationCanceledException => (ExitCodes.Cancelled, "Cancelled.", "Saved progress lets you resume by running the same command again."),
            AuthenticationRequiredException or AuthenticationFailedException or ClientSecretsException or CredentialStoreException or OAuthStateMismatchException
                => (ExitCodes.AuthenticationError, exception.Message, null),
            InputFileRejectedException or CliUsageException => (ExitCodes.InvalidInput, exception.Message, null),
            UploadStepFailedException failed => (ExitCodes.Error, failed.Message, DescribeResume(failed)),
            UploadException or UploadStateException or YouTubeApiException => (ExitCodes.Error, exception.Message, null),
            _ => (ExitCodes.Error, $"Unexpected error ({exception.GetType().Name}): {exception.Message}", verbose ? null : "Run with --verbose for details."),
        };

        console.MarkupLine($"[red]error:[/] {Markup.Escape(SecretRedactor.Redact(message))}");
        if (hint is not null)
        {
            console.MarkupLine($"[grey]{Markup.Escape(hint)}[/]");
        }

        if (verbose && exitCode != ExitCodes.Cancelled)
        {
            console.WriteLine(SecretRedactor.Redact(exception.ToString()));
        }

        return exitCode;
    }

    private static string DescribeResume(UploadStepFailedException failed) => failed.VideoId is null
        ? "Progress is saved. Run the same command again to resume."
        : $"The video ({failed.VideoId}) is still private unless it was already published. Progress is saved; fix the problem and run the same command again to resume.";
}
