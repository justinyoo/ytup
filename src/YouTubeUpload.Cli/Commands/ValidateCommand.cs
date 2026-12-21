using System.CommandLine;
using Spectre.Console;
using YouTubeUpload.Cli.Json;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Cli.Rendering;

namespace YouTubeUpload.Cli.Commands;

internal static class ValidateCommand
{
    public static Command Create(CliEnvironment environment)
    {
        var file = new Argument<string>("meta")
        {
            Description = "The JSON metadata file to check.",
        };

        var json = CliJsonWriter.CreateOption();
        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("validate", "Check a metadata file against the schema and YouTube's limits, without uploading anything.")
        {
            file,
            json,
            clientSecret,
        };

        command.SetAction(parseResult =>
        {
            var isJson = parseResult.GetValue(json);
            var paths = environment.ResolveAppPaths();
            var guard = new InputFileGuard(paths, environment.ResolveClientSecretPath(paths, parseResult.GetValue(clientSecret)));
            var metaPath = environment.ResolvePath(parseResult.GetValue(file)!);

            var loaded = MetadataLoader.Load(metaPath, guard);
            if (!loaded.Succeeded)
            {
                if (isJson)
                {
                    CliJsonWriter.Write(
                        environment,
                        new ValidateJsonResponse("validate", Ok: false, metaPath, CliJsonMapper.ToIssues(loaded.Issues)),
                        CliJsonContext.Default.ValidateJsonResponse);
                    return ExitCodes.InvalidInput;
                }

                IssueRenderer.Render(environment.ErrorConsole, loaded.Issues);
                return ExitCodes.InvalidInput;
            }

            var validator = new MetadataValidator(guard, environment.TimeProvider);
            var result = validator.Validate(loaded.Metadata!, ValidationMode.MetadataFile);
            if (isJson)
            {
                CliJsonWriter.Write(
                    environment,
                    new ValidateJsonResponse("validate", Ok: !result.HasErrors, metaPath, CliJsonMapper.ToIssues(result.Issues)),
                    CliJsonContext.Default.ValidateJsonResponse);
                return result.HasErrors ? ExitCodes.InvalidInput : ExitCodes.Success;
            }

            IssueRenderer.Render(result.HasErrors ? environment.ErrorConsole : environment.Console, result.Issues);
            if (result.HasErrors)
            {
                return ExitCodes.InvalidInput;
            }

            environment.Console.MarkupLine($"[green]Valid:[/] {Markup.Escape(metaPath)}");
            return ExitCodes.Success;
        });

        return command;
    }
}
