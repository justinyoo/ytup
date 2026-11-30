using System.CommandLine;
using System.Text;
using Spectre.Console;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Cli.Commands;

internal static class SchemaCommand
{
    public static Command Create(CliEnvironment environment)
    {
        var output = new Option<string?>("--output", "-o")
        {
            Description = $"Write the schema to this file (for example {AppInfo.SchemaFileName}) instead of standard output.",
            HelpName = "file",
        };

        var command = new Command("schema", "Print the JSON Schema for metadata files. Reference it with \"$schema\" for completion and validation in VS Code.")
        {
            output,
        };

        command.SetAction(async (parseResult, cancellationToken) =>
        {
            var json = MetadataSchema.CreateJson();
            var path = parseResult.GetValue(output);
            if (string.IsNullOrWhiteSpace(path))
            {
                await environment.Output.WriteAsync(json.AsMemory(), cancellationToken).ConfigureAwait(false);
                await environment.Output.FlushAsync(cancellationToken).ConfigureAwait(false);
                return ExitCodes.Success;
            }

            var fullPath = environment.ResolvePath(path);
            await File.WriteAllTextAsync(fullPath, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken).ConfigureAwait(false);
            environment.Console.MarkupLine($"Wrote the schema to [blue]{Markup.Escape(fullPath)}[/].");
            return ExitCodes.Success;
        });

        return command;
    }
}
