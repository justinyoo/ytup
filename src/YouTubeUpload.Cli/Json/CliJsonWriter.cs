using System.CommandLine;
using System.CommandLine.Parsing;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Cli.Json;

internal static class CliJsonWriter
{
    public const string OptionName = "--json";

    public static Option<bool> CreateOption() => new(OptionName)
    {
        Description = "Write machine-readable JSON output to standard output.",
    };

    public static void Write<T>(CliEnvironment environment, T payload, JsonTypeInfo<T> typeInfo)
    {
        environment.Output.WriteLine(JsonSerializer.Serialize(payload, typeInfo));
    }

    public static int WriteError(
        CliEnvironment environment,
        string command,
        int exitCode,
        string error,
        string? hint = null,
        IReadOnlyList<ValidationIssue>? issues = null,
        string? videoId = null,
        string? playlistId = null,
        string? step = null)
    {
        var payload = new CliJsonErrorResponse(
            Command: command,
            Ok: false,
            ExitCode: exitCode,
            Error: SecretRedactor.Redact(error),
            Hint: hint is null ? null : SecretRedactor.Redact(hint),
            VideoId: videoId,
            PlaylistId: playlistId,
            Step: step,
            Issues: issues is { Count: > 0 } ? CliJsonMapper.ToIssues(issues) : null);

        Write(environment, payload, CliJsonContext.Default.CliJsonErrorResponse);
        return exitCode;
    }

    public static string GetCommandName(ParseResult parseResult)
    {
        var names = new List<string>();
        CommandResult? current = parseResult.CommandResult;
        while (current is not null && current.Parent is CommandResult parent)
        {
            names.Add(current.Command.Name);
            current = parent;
        }

        names.Reverse();
        return names.Count == 0 ? parseResult.RootCommandResult.Command.Name : string.Join(' ', names);
    }

    public static bool IsJsonRequested(ParseResult parseResult, string[] rawArgs)
    {
        var command = parseResult.CommandResult.Command;
        if (command.Options.OfType<Option<bool>>().FirstOrDefault(option => option.Name == OptionName) is { } jsonOption)
        {
            if (parseResult.Errors.Count == 0)
            {
                return parseResult.GetValue(jsonOption);
            }

            return (parseResult.GetResult(jsonOption) is { Implicit: false })
                || rawArgs.Contains(OptionName, StringComparer.Ordinal);
        }

        return !string.Equals(command.Name, "schema", StringComparison.Ordinal)
            && rawArgs.Contains(OptionName, StringComparer.Ordinal);
    }
}
