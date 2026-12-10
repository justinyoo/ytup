using YouTubeUpload.Cli;

using var cancellation = new ConsoleCancellation();
return await CliApplication.RunAsync(args, CliEnvironment.CreateDefault(), cancellation.Token).ConfigureAwait(false);
