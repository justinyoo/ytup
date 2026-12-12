using System.Runtime.Versioning;
using Spectre.Console;
using Spectre.Console.Testing;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;
using YouTubeUpload.Cli;
using YouTubeUpload.Cli.Interactive;

namespace YouTubeUpload.Tests;

public sealed class CliTests : IDisposable
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const UnixFileMode OwnerOnlyFolder = OwnerReadWrite | UnixFileMode.UserExecute;
    private const UnixFileMode SharedFile = OwnerReadWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
    private const UnixFileMode SharedFolder = OwnerOnlyFolder | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    private readonly TestWorkspace workspace = new();
    private readonly TestConsole console = CreateConsole();
    private readonly TestConsole errorConsole = CreateConsole();
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();
    private readonly FakeConnector connector = new();
    private IDescriptionEditor descriptionEditor = new FakeEditor("Edited description");

    public void Dispose()
    {
        workspace.Dispose();
        console.Dispose();
        errorConsole.Dispose();
    }

    [Fact]
    public async Task Schema_PrintsTheGeneratedSchemaToStandardOutput()
    {
        Assert.Equal(ExitCodes.Success, await RunAsync("schema"));
        Assert.Equal(MetadataSchema.CreateJson(), output.ToString());
    }

    [Fact]
    public async Task Schema_WritesAFile()
    {
        Assert.Equal(ExitCodes.Success, await RunAsync("schema", "--output", AppInfo.SchemaFileName));
        Assert.Equal(MetadataSchema.CreateJson(), File.ReadAllText(workspace.PathOf(AppInfo.SchemaFileName)));
    }

    [Fact]
    public async Task Validate_AcceptsTheRepositorySample()
    {
        var exitCode = await RunAsync("validate", Path.Combine(TestData.RepositoryRoot, "samples", "video.json"));

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Contains("Valid:", console.Output);
        Assert.DoesNotContain("No video file is set", console.Output);
    }

    [Fact]
    public async Task Validate_ReportsErrorsWithExitCode2()
    {
        workspace.WriteText("bad.json", $$"""{ "title": "{{new string('x', 101)}}", "tags": ["a<b"] }""");

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("validate", "bad.json"));
        Assert.Contains("title", errorConsole.Output);
        Assert.Contains("tags[0]", errorConsole.Output);
    }

    [Fact]
    public async Task Upload_WithoutPromptsFailsOnAMissingTitle()
    {
        workspace.CreateVideo();

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("upload", "--video", "talk.mp4", "--no-input"));
        Assert.Contains("No title is set", errorConsole.Output);
        Assert.False(connector.Connected);
    }

    [Fact]
    public async Task Upload_WithoutPromptsRefusesToRunWithoutYes()
    {
        workspace.CreateVideo();

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("upload", "--video", "talk.mp4", "--title", "Keynote", "--no-input"));
        Assert.Contains("--yes", errorConsole.Output);
        Assert.Contains("Upload summary", console.Output);
        Assert.False(connector.Connected);
    }

    [Fact]
    public async Task Upload_DryRunShowsThePlanWithoutSigningIn()
    {
        workspace.CreateVideo();

        var exitCode = await RunAsync("upload", "--video", "talk.mp4", "--meta", Path.Combine(TestData.RepositoryRoot, "samples", "video.json"), "--dry-run", "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Contains("Upload the video as private", console.Output);
        Assert.Contains("Add the 'en' captions", console.Output);
        Assert.Contains("Add the 'ko' captions", console.Output);
        Assert.Contains("Publish as unlisted", console.Output);
        Assert.Contains("youtube.force-ssl is needed for captions, publishing", console.Output);
        Assert.Contains("Dry run", console.Output);
        Assert.False(connector.Connected);
    }

    [Fact]
    public async Task Upload_OptionsOverrideTheMetadataFileAndEverythingRuns()
    {
        workspace.CreateVideo();
        workspace.CreateCaption("en.srt");
        workspace.WriteText("video.json", """
            { "title": "From JSON", "tags": ["json"], "captions": [{ "lang": "ko", "file": "ko.srt" }], "publish": { "privacy": "unlisted" } }
            """);
        workspace.CreateCaption("ko.srt");

        var exitCode = await RunAsync(
            "upload", "--video", "talk.mp4", "--meta", "video.json",
            "--title", "From options", "--tags", "a,b", "--tags", "c", "--caption", "en=en.srt",
            "--made-for-kids", "false", "--privacy", "public", "--yes", "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Null(connector.Interaction);
        Assert.Equal([YouTubeScopes.ForceSsl, YouTubeScopes.Upload], connector.Scopes!.Order());
        Assert.Equal("From options", connector.Client.Inserted!.Title);
        Assert.Equal(["a", "b", "c"], connector.Client.Inserted.Tags);
        Assert.False(connector.Client.Inserted.Status.SelfDeclaredMadeForKids);
        Assert.Equal(["videos.insert", "captions.insert(ko)", "captions.insert(en)", "videos.list", "videos.update"], connector.Client.Calls);
        Assert.Equal("public", connector.Client.StatusUpdates.Single().PrivacyStatus);
        Assert.Contains("https://youtu.be/video-123", console.Output);
        Assert.Contains("https://studio.youtube.com/video/video-123/edit", console.Output);
    }

    [Fact]
    public async Task Upload_TakesSpaceSeparatedTagsAndCaptionsWithoutMistakingThemForTheVideo()
    {
        workspace.CreateVideo();
        workspace.CreateCaption("ko.srt");
        workspace.CreateCaption("en.vtt");

        var exitCode = await RunAsync(
            "upload", "--title", "Keynote", "--tags", "dotnet", "ai", "-v", "talk.mp4",
            "--caption", "ko=ko.srt", "en=en.vtt", "--yes", "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal(["dotnet", "ai"], connector.Client.Inserted!.Tags);
        Assert.Equal(["videos.insert", "captions.insert(ko)", "captions.insert(en)"], connector.Client.Calls);
    }

    [Fact]
    public async Task Upload_PointsABarePathToTheVideoOption()
    {
        workspace.CreateVideo();

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("upload", "talk.mp4", "--title", "Keynote", "--no-input"));
        Assert.Contains("--video <file>", error.ToString());
        Assert.False(connector.Connected);
    }

    [Fact]
    public async Task Version_PrintsTheVersion()
    {
        Assert.Equal(ExitCodes.Success, await RunAsync("--version"));
        Assert.StartsWith(AppInfo.Version, output.ToString());
    }

    [Fact]
    public async Task Upload_ReportsNothingToDoForAnAlreadyCompletedFile()
    {
        workspace.CreateVideo();
        string[] args = ["upload", "--video", "talk.mp4", "--title", "Keynote", "--yes", "--no-input"];
        Assert.Equal(ExitCodes.Success, await RunAsync(args));
        connector.Client.Calls.Clear();

        Assert.Equal(ExitCodes.Success, await RunAsync(args));
        Assert.Contains("Nothing to do", console.Output);
        Assert.Empty(connector.Client.Calls);
    }

    [Fact]
    public async Task Upload_FailureKeepsProgressAndExplainsHowToResume()
    {
        workspace.CreateVideo();
        workspace.CreateCaption();
        connector.Client.FailOn = call => call.StartsWith("captions.insert", StringComparison.Ordinal)
            ? new YouTubeApiException("captions.insert failed (403 forbidden): denied", "forbidden", 403)
            : null;

        var exitCode = await RunAsync("upload", "--video", "talk.mp4", "--title", "Keynote", "--caption", "ko=ko.srt", "--privacy", "public", "--yes", "--no-input");

        Assert.Equal(ExitCodes.Error, exitCode);
        Assert.Contains("still private", errorConsole.Output);
        Assert.Empty(connector.Client.StatusUpdates);
        Assert.Single(Directory.GetFiles(workspace.Paths.StateDirectory));
    }

    [Fact]
    public async Task Upload_AuthenticationProblemsUseExitCode3()
    {
        workspace.CreateVideo();
        connector.ConnectException = new AuthenticationRequiredException("Not signed in. Run 'auth login' first.");

        Assert.Equal(ExitCodes.AuthenticationError, await RunAsync("upload", "--video", "talk.mp4", "--title", "Keynote", "--yes", "--no-input"));
        Assert.Contains("auth login", errorConsole.Output);
    }

    [Theory]
    [InlineData("--publish-at", "next tuesday")]
    [InlineData("--caption", "ko.srt")]
    public async Task Upload_RejectsMalformedOptionValues(string option, string value)
    {
        workspace.CreateVideo();

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("upload", "--video", "talk.mp4", "--title", "Keynote", option, value, "--no-input"));
        Assert.Contains(option, errorConsole.Output);
    }

    [Fact]
    public async Task UnknownOptions_AreUsageErrors()
    {
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("upload", "--privacy", "secret"));
        Assert.Contains("--help", error.ToString());
    }

    [Theory]
    [InlineData("auth login")]
    [InlineData("auth status")]
    [InlineData("auth logout")]
    [InlineData("upload")]
    [InlineData("validate")]
    public async Task Help_ListsClientSecretAfterTheCommandsOtherOptions(string command)
    {
        Assert.Equal(ExitCodes.Success, await RunAsync([.. command.Split(' '), "--help"]));

        // Option rows start with two spaces; wrapped descriptions are indented further.
        var options = output.ToString().Split('\n')
            .Where(line => line.StartsWith("  -", StringComparison.Ordinal))
            .Select(line => line.Trim())
            .ToList();
        var help = options.FindIndex(option => option.StartsWith("-?, -h, --help", StringComparison.Ordinal));
        Assert.StartsWith("--client-secret", options[help - 1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Upload_GuidedPromptsAskForEverythingThatIsMissing()
    {
        workspace.CreateVideo();
        workspace.CreatePng();
        console.Profile.Capabilities.Interactive = true;
        console.Input.PushTextWithEnter("talk.mp4");
        console.Input.PushTextWithEnter("Prompted title");
        console.Input.PushTextWithEnter("y");
        console.Input.PushTextWithEnter("dotnet, ai");
        console.Input.PushTextWithEnter("\"thumb.png\"");
        console.Input.PushTextWithEnter("");
        console.Input.PushKey(ConsoleKey.DownArrow);
        console.Input.PushKey(ConsoleKey.DownArrow);
        console.Input.PushKey(ConsoleKey.Enter);
        console.Input.PushTextWithEnter("y");

        var exitCode = await RunAsync(interactive: true, "upload");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.NotNull(connector.Interaction);
        var inserted = connector.Client.Inserted!;
        Assert.Equal("Prompted title", inserted.Title);
        Assert.Equal("Edited description", inserted.Description);
        Assert.Equal(["dotnet", "ai"], inserted.Tags);
        Assert.Equal(["videos.insert", "thumbnails.set(image/png)", "videos.list", "videos.update"], connector.Client.Calls);
        Assert.Equal("public", connector.Client.StatusUpdates.Single().PrivacyStatus);
    }

    [Fact]
    public async Task Upload_RestartKeepsSavedProgressUntilTheNewUploadStarts()
    {
        workspace.CreateVideo();
        workspace.CreateCaption();
        string[] args = ["upload", "--video", "talk.mp4", "--title", "Keynote", "--caption", "ko=ko.srt", "--no-input"];
        connector.Client.FailOn = call => call.StartsWith("captions.insert", StringComparison.Ordinal)
            ? new YouTubeApiException("captions.insert failed", "forbidden", 403)
            : null;
        Assert.Equal(ExitCodes.Error, await RunAsync([.. args, "--yes"]));
        var stateFile = Assert.Single(Directory.GetFiles(workspace.Paths.StateDirectory));
        var savedState = File.ReadAllBytes(stateFile);

        Assert.Equal(ExitCodes.Success, await RunAsync([.. args, "--restart", "--dry-run"]));
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync([.. args, "--restart"]));
        Assert.Equal(savedState, File.ReadAllBytes(stateFile));
        Assert.Contains("The earlier video (video-123) stays on YouTube", console.Output);

        connector.Client.FailOn = _ => null;
        connector.Client.Calls.Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync([.. args, "--restart", "--yes"]));
        Assert.Equal(["videos.insert", "captions.insert(ko)"], connector.Client.Calls);
    }

    [Fact]
    public async Task ExternalEditor_RunsTheConfiguredCommandOnATemporaryFileAndDeletesIt()
    {
        var command = OperatingSystem.IsWindows() ? "echo Edited description>" : "printf 'Edited description\\n' >";
        var waited = false;
        var editor = new ExternalDescriptionEditor(
            name => name switch
            {
                "EDITOR" => command,
                "VISUAL" => null,
                _ => Environment.GetEnvironmentVariable(name),
            },
            _ =>
            {
                waited = true;
                return Task.CompletedTask;
            });

        var text = await editor.EditAsync("initial text", TestContext.Current.CancellationToken);

        Assert.Equal("Edited description", text);
        Assert.True(waited);
        Assert.Empty(Directory.GetFiles(Path.GetTempPath(), $"{AppInfo.Name}-description-*.txt"));
    }

    [Fact]
    public async Task Upload_CtrlCAtAPromptStopsWithoutAnError()
    {
        workspace.CreateVideo();
        console.Profile.Capabilities.Interactive = true;
        console.Input.PushTextWithEnter("talk.mp4");
        console.Input.PushTextWithEnter("Prompted title");
        console.Input.PushTextWithEnter("y");
        using var cancellation = new CancellationTokenSource();

        // Ctrl+C while the description editor is open; the tags prompt comes next and has no input to read.
        descriptionEditor = new FakeEditor("Edited description", cancellation.Cancel);

        var exitCode = await RunAsync(interactive: true, cancellation.Token, "upload");

        Assert.Equal(ExitCodes.Cancelled, exitCode);
        Assert.Contains("Tags", console.Output);
        Assert.DoesNotContain("error", console.Output, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(errorConsole.Output);
        Assert.False(connector.Connected);
    }

    [Fact]
    public async Task Upload_CtrlCDuringTheUploadSaysHowToResumeWithoutAnError()
    {
        workspace.CreateVideo();
        using var cancellation = new CancellationTokenSource();
        connector.Client.FailOn = _ =>
        {
            cancellation.Cancel();
            return new OperationCanceledException(cancellation.Token);
        };

        var exitCode = await RunAsync(interactive: false, cancellation.Token, "upload", "--video", "talk.mp4", "--title", "Keynote", "--yes", "--no-input");

        Assert.Equal(ExitCodes.Cancelled, exitCode);
        Assert.Contains("Progress is saved; run the same command again to resume.", console.Output);
        Assert.Empty(errorConsole.Output);
    }

    [Fact]
    public async Task AuthStatus_ShowsTheSignInWithoutTokenValues()
    {
        workspace.CreateClientSecret();
        await StoreSignInAsync();

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "status"));
        Assert.Contains("youtube.upload", console.Output);
        Assert.DoesNotContain("secret-access", console.Output);
        Assert.DoesNotContain("secret-refresh", console.Output);
        Assert.DoesNotContain("GOCSPX", console.Output);
    }

    [Fact]
    public async Task AuthLogout_WithoutASignInHasNothingToDo()
    {
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "logout", "--no-revoke"));
        Assert.Contains("Not signed in", console.Output);
    }

    [Fact]
    public async Task AuthInit_InstallsTheDownloadReadableOnlyByYouAndDeletesIt()
    {
        var download = workspace.WriteClientSecret("Downloads/client_secret_123.json", "123-abc.apps.googleusercontent.com", "GOCSPX-downloaded");
        var content = File.ReadAllText(download);

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", download));

        Assert.Equal(content, File.ReadAllText(workspace.ClientSecretPath));
        Assert.False(File.Exists(download));
        Assert.Contains("123-…", console.Output);
        Assert.Contains("auth login", console.Output);
        Assert.DoesNotContain("GOCSPX", console.Output);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(OwnerReadWrite, File.GetUnixFileMode(workspace.ClientSecretPath));
            Assert.Equal(OwnerOnlyFolder, File.GetUnixFileMode(workspace.Paths.Root));
        }
    }

    [Fact]
    public async Task AuthInit_OffersTheNewestDownloadWhenNoFileIsGiven()
    {
        var older = workspace.WriteClientSecret("Downloads/client_secret_111.json", "111-old.apps.googleusercontent.com", "GOCSPX-old");
        var newer = workspace.WriteClientSecret("Downloads/client_secret_222.json", "222-new.apps.googleusercontent.com", "GOCSPX-new");
        File.SetLastWriteTimeUtc(older, DateTime.UtcNow.AddHours(-1));
        console.Profile.Capabilities.Interactive = true;
        console.Input.PushTextWithEnter("y");

        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "auth", "init"));

        Assert.Contains("222-new", File.ReadAllText(workspace.ClientSecretPath));
        Assert.Contains("1 older client_secret file", console.Output);
        Assert.False(File.Exists(newer));
        Assert.True(File.Exists(older));
    }

    [Fact]
    public async Task AuthInit_WithoutAFileOrPromptsAsksForTheFile()
    {
        workspace.WriteClientSecret("Downloads/client_secret_123.json", "123-abc.apps.googleusercontent.com", "GOCSPX-downloaded");

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "init"));
        Assert.Contains("auth init <file>", errorConsole.Output);
        Assert.False(File.Exists(workspace.ClientSecretPath));
    }

    [Fact]
    public async Task AuthInit_RejectsAWebApplicationClientAndKeepsTheDownload()
    {
        var download = workspace.WriteText("Downloads/client_secret_web.json", """{"web":{"client_id":"123-web.apps.googleusercontent.com","client_secret":"GOCSPX-web"}}""");

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "init", download));
        Assert.Contains("Web application", errorConsole.Output);
        Assert.DoesNotContain("GOCSPX", errorConsole.Output);
        Assert.False(File.Exists(workspace.ClientSecretPath));
        Assert.True(File.Exists(download));
    }

    [Fact]
    public async Task AuthInit_ReplacesADifferentClientOnlyWithForceAndDeletesItsSignIn()
    {
        workspace.CreateClientSecret();
        await StoreSignInAsync();
        var download = workspace.WriteClientSecret("Downloads/client_secret_456.json", "456-def.apps.googleusercontent.com", "GOCSPX-other");

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "init", download));
        Assert.Contains("--force", errorConsole.Output);
        Assert.Contains("123-abc", File.ReadAllText(workspace.ClientSecretPath));

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", download, "--force"));
        Assert.Contains("456-def", File.ReadAllText(workspace.ClientSecretPath));
        Assert.Empty(Directory.GetFiles(workspace.Paths.TokensDirectory));
        Assert.Contains("Deleted the local sign-in", console.Output);
    }

    [Fact]
    public async Task AuthInit_ANewSecretForTheSameClientKeepsTheSignIn()
    {
        workspace.CreateClientSecret("GOCSPX-old-secret");
        await StoreSignInAsync();
        var download = workspace.WriteClientSecret("Downloads/client_secret_123.json", "123-abc.apps.googleusercontent.com", "GOCSPX-rotated");

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", download, "--keep"));

        Assert.Contains("GOCSPX-rotated", File.ReadAllText(workspace.ClientSecretPath));
        Assert.Single(Directory.GetFiles(workspace.Paths.TokensDirectory));
        Assert.True(File.Exists(download));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task AuthInit_WithoutAFileFixesThePermissionsOfTheInstalledClient()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows protects the file with the user profile's ACL.");
        workspace.CreateClientSecret();
        File.SetUnixFileMode(workspace.Paths.Root, SharedFolder);
        File.SetUnixFileMode(workspace.ClientSecretPath, SharedFile);

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init"));

        Assert.Equal(OwnerOnlyFolder, File.GetUnixFileMode(workspace.Paths.Root));
        Assert.Equal(OwnerReadWrite, File.GetUnixFileMode(workspace.ClientSecretPath));
        Assert.Contains("0644 → 0600", console.Output);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task AuthInit_LeavesASettingsFolderThatHoldsOtherFilesAsIsAndWarns()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows protects the folder with the user profile's ACL.");
        workspace.WriteText(Path.Combine(Path.GetFileName(workspace.Paths.Root), "notes.txt"), "not ytup's");
        File.SetUnixFileMode(workspace.Paths.Root, SharedFolder);
        var download = workspace.WriteClientSecret("Downloads/client_secret_123.json", "123-abc.apps.googleusercontent.com", "GOCSPX-downloaded");

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", download));

        Assert.Equal(SharedFolder, File.GetUnixFileMode(workspace.Paths.Root));
        Assert.Equal(OwnerReadWrite, File.GetUnixFileMode(workspace.ClientSecretPath));
        Assert.Contains("chmod 700", errorConsole.Output);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task AuthStatus_WarnsWhenOtherUsersCanReadTheClientFile()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows protects the file with the user profile's ACL.");
        workspace.CreateClientSecret();
        File.SetUnixFileMode(workspace.ClientSecretPath, SharedFile);
        console.Profile.Width = 1000;

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "status"));
        Assert.Contains("client_secret.json is 0644", console.Output);
        Assert.Contains("run 'ytup auth init'", console.Output);
    }

    private Task StoreSignInAsync() =>
        new ProtectedTokenDataStore(workspace.Paths.TokensDirectory).StoreAsync(GoogleAuthenticator.UserId, new Google.Apis.Auth.OAuth2.Responses.TokenResponse
        {
            AccessToken = "ya29.secret-access",
            RefreshToken = "1//secret-refresh-token",
            Scope = YouTubeScopes.Upload,
            ExpiresInSeconds = 3600,
            IssuedUtc = DateTime.UtcNow,
        });

    private Task<int> RunAsync(params string[] args) => RunAsync(interactive: false, args);

    private Task<int> RunAsync(bool interactive, params string[] args) => RunAsync(interactive, CancellationToken.None, args);

    private Task<int> RunAsync(bool interactive, CancellationToken cancellationToken, params string[] args)
    {
        var environment = new CliEnvironment
        {
            Console = console,
            ErrorConsole = errorConsole,
            Output = output,
            Error = error,
            IsInteractive = interactive,
            CurrentDirectory = workspace.Root,
            TimeProvider = TestData.Clock(),
            GetEnvironmentVariable = name => name == AppInfo.HomeEnvironmentVariable ? workspace.Paths.Root : null,
            ConnectorFactory = (_, _) => connector,
            DescriptionEditor = descriptionEditor,
            DownloadsDirectory = workspace.PathOf("Downloads"),
        };

        return CliApplication.RunAsync(args, environment, cancellationToken);
    }

    private static TestConsole CreateConsole()
    {
        var testConsole = new TestConsole();
        testConsole.Profile.Width = 240;
        return testConsole;
    }

    private sealed class FakeConnector : IYouTubeConnector
    {
        public FakeYouTubeClient Client { get; } = new();

        public bool Connected { get; private set; }

        public IReadOnlySet<string>? Scopes { get; private set; }

        public LoginInteraction? Interaction { get; private set; }

        public Exception? ConnectException { get; set; }

        public Task<AuthStatus> GetStatusAsync() => Task.FromResult(new AuthStatus(
            "client_secret.json", true, "123-abc.apps.googleusercontent.com", null, "tokens", false, new HashSet<string>(), false, null, null));

        public Task<IYouTubeClient> ConnectAsync(IReadOnlySet<string> scopes, LoginInteraction? interaction, CancellationToken cancellationToken)
        {
            Connected = true;
            Scopes = scopes;
            Interaction = interaction;
            return ConnectException is null ? Task.FromResult<IYouTubeClient>(Client) : Task.FromException<IYouTubeClient>(ConnectException);
        }
    }

    private sealed class FakeEditor(string text, Action? onEdit = null) : IDescriptionEditor
    {
        public Task<string?> EditAsync(string initialText, CancellationToken cancellationToken)
        {
            onEdit?.Invoke();
            return Task.FromResult<string?>(text);
        }
    }
}
