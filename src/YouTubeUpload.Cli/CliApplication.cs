using System.CommandLine;
using Spectre.Console;
using YouTubeUpload.Core;
using YouTubeUpload.Cli.Commands;
using YouTubeUpload.Cli.Json;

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

        var root = new RootCommand("Upload, update, and publish YouTube videos and manage playlists from the terminal: interactive prompts, CLI options, or JSON metadata.")
        {
            verbose,
            AuthCommands.Create(environment),
            DefaultsCommand.Create(environment),
            UploadCommand.Create(environment, verbose),
            UpdateCommand.Create(environment, verbose),
            PlaylistCommands.Create(environment, verbose),
            ValidateCommand.Create(environment),
            SchemaCommand.Create(environment),
        };

        var parseResult = root.Parse(args);
        var jsonRequested = CliJsonWriter.IsJsonRequested(parseResult, args);
        var commandName = CliJsonWriter.GetCommandName(parseResult);

        if (parseResult.Errors.Count > 0)
        {
            string? hint = null;
            // A bare token after these commands is most likely the primary target option.
            if (parseResult.UnmatchedTokens.Any(token => !token.StartsWith('-')))
            {
                hint = commandName switch
                {
                    "upload" => "Give the video file with --video <file> or -v <file>.",
                    "update" => "Give the video ID or URL with --video-id <id>, or a local file with --video <file>.",
                    "auth switch" or "auth remove" => "Give the profile name with --profile <name>.",
                    "playlist show" or "playlist update" or "playlist add" or "playlist remove" or "playlist move" =>
                        "Give the playlist ID or URL with --playlist-id <id>.",
                    _ => null,
                };
            }

            if (jsonRequested)
            {
                var combined = string.Join(" ", parseResult.Errors.Select(error => error.Message));
                return CliJsonWriter.WriteError(
                    environment,
                    commandName,
                    ExitCodes.InvalidInput,
                    combined,
                    hint ?? $"Run '{AppInfo.Name} --help' for usage.");
            }

            foreach (var error in parseResult.Errors)
            {
                await environment.Error.WriteLineAsync(error.Message).ConfigureAwait(false);
            }

            if (hint is not null)
            {
                await environment.Error.WriteLineAsync(hint).ConfigureAwait(false);
            }

            await environment.Error.WriteLineAsync($"Run '{AppInfo.Name} --help' for usage.").ConfigureAwait(false);
            return ExitCodes.InvalidInput;
        }

        var configuration = new InvocationConfiguration
        {
            Output = environment.Output,
            Error = environment.Error,
            EnableDefaultExceptionHandler = false,

            // Ctrl+C is handled by ConsoleCancellation. System.CommandLine's own handler throws an unhandled exception when a second
            // signal arrives while the command is still running.
            ProcessTerminationTimeout = null,
        };

        try
        {
            return await parseResult.InvokeAsync(configuration, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            // Ctrl+C: stop without an error message. Show the cursor a prompt may have hidden, and end the prompt's line.
            if (environment.IsInteractive)
            {
                environment.Console.Cursor.Show(true);
                environment.Console.WriteLine();
            }

            return ExitCodes.Cancelled;
        }
        catch (Exception ex)
        {
            return jsonRequested
                ? ErrorReporter.ReportJson(environment, commandName, ex, parseResult.GetValue(verbose))
                : ErrorReporter.Report(environment, ex, parseResult.GetValue(verbose));
        }
    }
}
