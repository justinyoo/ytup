using System.CommandLine;
using Spectre.Console;
using YouTubeUpload.Cli.Json;
using YouTubeUpload.Cli.Rendering;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Playlists;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Cli.Commands;

internal static class ValidateCommand
{
    public static Command Create(CliEnvironment environment)
    {
        var file = new Argument<string>("meta")
        {
            Description = "The JSON metadata file to check.",
        };

        var playlist = new Option<bool>("--playlist")
        {
            Description = "Validate a playlist metadata file against the playlist schema and YouTube playlist limits.",
        };

        var json = CliJsonWriter.CreateOption();
        var clientSecret = AuthCommands.CreateClientSecretOption();

        var command = new Command("validate", "Check a video or playlist metadata file against the schema and YouTube's limits, without calling YouTube.")
        {
            file,
            playlist,
            json,
            clientSecret,
        };

        command.SetAction(parseResult =>
        {
            var isJson = parseResult.GetValue(json);
            var isPlaylist = parseResult.GetValue(playlist);
            var paths = environment.ResolveAppPaths();
            var guard = new InputFileGuard(paths, environment.ResolveClientSecretPath(paths, parseResult.GetValue(clientSecret)));
            var metaPath = environment.ResolvePath(parseResult.GetValue(file)!);

            if (isPlaylist)
            {
                var loadedPlaylist = MetadataLoader.LoadPlaylist(metaPath, guard);
                if (!loadedPlaylist.Succeeded)
                {
                    if (isJson)
                    {
                        CliJsonWriter.Write(
                            environment,
                            new ValidateJsonResponse("validate", Ok: false, metaPath, CliJsonMapper.ToIssues(loadedPlaylist.Issues)),
                            CliJsonContext.Default.ValidateJsonResponse);
                        return ExitCodes.InvalidInput;
                    }

                    IssueRenderer.Render(environment.ErrorConsole, loadedPlaylist.Issues);
                    return ExitCodes.InvalidInput;
                }

                var playlistResult = new PlaylistValidator(guard).ValidateMetadataFile(loadedPlaylist.Metadata!);
                if (isJson)
                {
                    CliJsonWriter.Write(
                        environment,
                        new ValidateJsonResponse("validate", Ok: !playlistResult.HasErrors, metaPath, CliJsonMapper.ToIssues(playlistResult.Issues)),
                        CliJsonContext.Default.ValidateJsonResponse);
                    return playlistResult.HasErrors ? ExitCodes.InvalidInput : ExitCodes.Success;
                }

                IssueRenderer.Render(playlistResult.HasErrors ? environment.ErrorConsole : environment.Console, playlistResult.Issues);
                if (playlistResult.HasErrors)
                {
                    return ExitCodes.InvalidInput;
                }

                environment.Console.MarkupLine($"[green]Valid:[/] {Markup.Escape(metaPath)}");
                return ExitCodes.Success;
            }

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
