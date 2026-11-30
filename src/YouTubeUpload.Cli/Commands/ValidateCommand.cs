using System.CommandLine;
using Spectre.Console;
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

        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("validate", "Check a metadata file against the schema and YouTube's limits, without uploading anything.")
        {
            file,
            clientSecret,
        };

        command.SetAction(parseResult =>
        {
            var paths = environment.ResolveAppPaths();
            var guard = new InputFileGuard(paths, environment.ResolveClientSecretPath(paths, parseResult.GetValue(clientSecret)));
            var metaPath = environment.ResolvePath(parseResult.GetValue(file)!);

            var loaded = MetadataLoader.Load(metaPath, guard);
            if (!loaded.Succeeded)
            {
                IssueRenderer.Render(environment.ErrorConsole, loaded.Issues);
                return ExitCodes.InvalidInput;
            }

            var validator = new MetadataValidator(guard, environment.TimeProvider);
            var result = validator.Validate(loaded.Metadata!, ValidationMode.MetadataFile);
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
