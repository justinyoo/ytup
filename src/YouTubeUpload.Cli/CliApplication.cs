using System.CommandLine;
using YouTubeUpload.Core;
using YouTubeUpload.Cli.Commands;

namespace YouTubeUpload.Cli;

public static class CliApplication
{
    public static async Task<int> RunAsync(string[] args, CliEnvironment environment, CancellationToken cancellationToken = default)
    {
        var verbose = new Option<bool>("--verbose")
        {
            Description = "Show more detail, including error stack traces (tokens and secrets are never shown).",
            Recursive = true,
        };

        var root = new RootCommand("Upload and publish YouTube videos from the terminal: interactive prompts, CLI options, or JSON metadata.")
        {
            verbose,
            AuthCommands.Create(environment),
            UploadCommand.Create(environment, verbose),
            ValidateCommand.Create(environment),
            SchemaCommand.Create(environment),
        };

        var parseResult = root.Parse(args);
        if (parseResult.Errors.Count > 0)
        {
            foreach (var error in parseResult.Errors)
            {
                await environment.Error.WriteLineAsync(error.Message).ConfigureAwait(false);
            }

            await environment.Error.WriteLineAsync($"Run '{AppInfo.CommandName} --help' for usage.").ConfigureAwait(false);
            return ExitCodes.InvalidInput;
        }

        var configuration = new InvocationConfiguration
        {
            Output = environment.Output,
            Error = environment.Error,
            EnableDefaultExceptionHandler = false,
        };

        try
        {
            return await parseResult.InvokeAsync(configuration, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return ErrorReporter.Report(environment, ex, parseResult.GetValue(verbose));
        }
    }
}
