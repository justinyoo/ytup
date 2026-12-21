using System.Runtime.Versioning;
using Spectre.Console;
using Spectre.Console.Testing;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;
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
    private readonly Dictionary<string, string?> extraEnv = new(StringComparer.Ordinal);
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
        Assert.Contains("Localizations", console.Output);
        Assert.Contains("ko: ytup 샘플 동영상", console.Output);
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
    [InlineData("auth remove")]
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
        console.Input.PushTextWithEnter("n");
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

        Assert.Contains("Install it? [Y/n] (Y):", console.Output);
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

    [Fact]
    public async Task AuthLogin_UsesProfileDefaultsToForceSslAndSupportsUploadOnlyOptIn()
    {
        workspace.CreateClientSecret();
        connector.CustomLoginResult = new LoginResult(
            new HashSet<string>([YouTubeScopes.ForceSsl, YouTubeScopes.OpenId, YouTubeScopes.Email]),
            UsedBrowser: true,
            new ProfileIdentity
            {
                AccountEmail = "work@example.com",
                ChannelId = "UCwork",
                ChannelTitle = "Work Tech",
                ChannelHandle = "@worktech",
            });

        // First profile automatically becomes active.
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "login", "--profile", "Work-KR"));
        Assert.Equal("Work-KR", connector.LastProfile);
        Assert.Equal([YouTubeScopes.ForceSsl], connector.LoginRequiredScopes);
        Assert.Contains("Signed in to profile 'Work-KR'", console.Output);
        Assert.Contains("Active profile set to 'Work-KR'", console.Output);
        Assert.Contains("work@example.com", console.Output);
        Assert.Contains("Work Tech (@worktech)", console.Output);

        // Adding a second profile keeps Work-KR active and hints auth switch; --switch switches immediately.
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "login", "--profile", "Side-Channel"));
        Assert.Contains("ytup auth switch --profile Side-Channel", console.Output);
        Assert.Equal("Work-KR", new ProfileStore(workspace.Paths).GetActiveProfile());

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "login", "--profile", "Side-Channel", "--switch"));
        Assert.Contains("Active profile is now 'Side-Channel'", console.Output);
        Assert.Equal("Side-Channel", new ProfileStore(workspace.Paths).GetActiveProfile());

        // Switch back to Work-KR for the remaining checks.
        new ProfileStore(workspace.Paths).SetActiveProfile("Work-KR");

        // --upload-only requests only youtube.upload (plus identity scopes).
        connector.CustomLoginResult = new LoginResult(
            new HashSet<string>([YouTubeScopes.Upload, YouTubeScopes.ReadOnly, YouTubeScopes.OpenId, YouTubeScopes.Email]),
            UsedBrowser: true,
            null);
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "login", "--upload-only"));
        Assert.Equal([YouTubeScopes.Upload], connector.LoginRequiredScopes);

        // Already holding youtube.force-ssl with --upload-only explains how to narrow permissions.
        connector.CustomLoginResult = new LoginResult(
            new HashSet<string>([YouTubeScopes.ForceSsl, YouTubeScopes.OpenId, YouTubeScopes.Email]),
            UsedBrowser: false,
            null);
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "login", "--upload-only", "--profile", "Work-KR"));
        Assert.Contains("auth logout --profile Work-KR", console.Output);

        // Removed --force-ssl option is rejected.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "login", "--force-ssl"));
    }

    [Fact]
    public async Task AuthLogin_PromptsProfileNameOnFirstSignInAndShowsSelectionMenuWhenAlreadySignedIn()
    {
        workspace.CreateClientSecret();
        var profileStore = new ProfileStore(workspace.Paths);

        // 1. First interactive login (0 profiles): prompts for profile name (suggesting 'default'), accepts 'matdaAIga' and activates it.
        connector.CustomLoginResult = new LoginResult(
            new HashSet<string>([YouTubeScopes.ForceSsl, YouTubeScopes.OpenId, YouTubeScopes.Email]),
            UsedBrowser: true,
            new ProfileIdentity { AccountEmail = "first@example.com", ChannelId = "UC1", ChannelTitle = "First Channel" });
        console.Profile.Capabilities.Interactive = true;
        console.Input.PushTextWithEnter("matdaAIga");
        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "auth", "login"));
        Assert.Equal("matdaAIga", connector.LastProfile);
        Assert.Equal("matdaAIga", profileStore.GetActiveProfile());
        Assert.Contains("Profile name", console.Output);
        Assert.Contains("Active profile set to 'matdaAIga'", console.Output);

        // 2. Non-interactive when active profile is already signed in: prints --force hint without prompting.
        var existingResult = new LoginResult(
            new HashSet<string>([YouTubeScopes.ForceSsl, YouTubeScopes.OpenId, YouTubeScopes.Email]),
            UsedBrowser: false,
            new ProfileIdentity { AccountEmail = "old@example.com", ChannelId = "UCold", ChannelTitle = "Old Channel" });
        var freshResult = new LoginResult(
            new HashSet<string>([YouTubeScopes.ForceSsl, YouTubeScopes.OpenId, YouTubeScopes.Email]),
            UsedBrowser: true,
            new ProfileIdentity { AccountEmail = "new@example.com", ChannelId = "UCnew", ChannelTitle = "New Channel", ChannelHandle = "@newch" });
        connector.LoginHandler = (_, force) => force ? freshResult : existingResult;

        connector.LoginCallCount = 0;
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "login"));
        Assert.Equal(1, connector.LoginCallCount);
        Assert.Contains("Already signed in", console.Output);
        Assert.Contains("Use --force to sign in again.", console.Output);

        // 3. Interactive without --profile when already signed in -> 3-choice menu:
        //    Choice 1 (Enter) = Cancel (keep current sign-in).
        connector.LoginCallCount = 0;
        console.Input.PushKey(ConsoleKey.Enter);
        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "auth", "login"));
        Assert.Equal(1, connector.LoginCallCount);

        //    Choice 2 (Down, Enter) = Add a new profile (suggests 'default' since only 'matdaAIga' exists; pressing Enter accepts 'default'),
        //    then asks whether to switch to 'default' -> answer 'n' keeps 'matdaAIga' active.
        connector.LoginCallCount = 0;
        connector.LoginHandler = (_, _) =>
            connector.LoginCallCount == 1 ? existingResult : freshResult;
        console.Input.PushKey(ConsoleKey.DownArrow);
        console.Input.PushKey(ConsoleKey.Enter);
        console.Input.PushTextWithEnter(""); // Accept suggested default ('default')
        console.Input.PushTextWithEnter("n"); // Keep 'matdaAIga' active
        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "auth", "login"));
        Assert.Equal(2, connector.LoginCallCount);
        Assert.Equal("default", connector.LastProfile);
        Assert.True(profileStore.Exists("default"));
        Assert.Equal("matdaAIga", profileStore.GetActiveProfile()); // Keeps existing active profile
        Assert.Contains("Switch active profile to 'default'? [y/N] (N):", console.Output);
        Assert.Contains("ytup auth switch --profile default", console.Output);

        //    Logging into a non-active profile interactively and answering 'y' to the switch prompt activates it.
        connector.LoginCallCount = 0;
        connector.LoginHandler = (_, _) => freshResult;
        console.Input.PushTextWithEnter("y"); // Switch active profile to 'work-two'
        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "auth", "login", "--profile", "work-two"));
        Assert.Equal("work-two", profileStore.GetActiveProfile());
        Assert.Contains("Switch active profile to 'work-two'? [y/N] (N):", console.Output);
        Assert.Contains("Active profile is now 'work-two'", console.Output);
        profileStore.SetActiveProfile("matdaAIga");

        //    Choice 3 (Down, Down, Enter) = Sign in again for 'matdaAIga'.
        connector.LoginCallCount = 0;
        connector.LoginHandler = (_, force) => force ? freshResult : existingResult;
        console.Input.PushKey(ConsoleKey.DownArrow);
        console.Input.PushKey(ConsoleKey.DownArrow);
        console.Input.PushKey(ConsoleKey.Enter);
        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "auth", "login"));
        Assert.Equal(2, connector.LoginCallCount);
        Assert.True(connector.LoginForceSignIn);
        Assert.Contains("New Channel (@newch)", console.Output);

        // 4. Explicit --profile when already signed in still asks [y/N] (N) confirmation.
        connector.LoginCallCount = 0;
        console.Input.PushTextWithEnter("");
        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "auth", "login", "--profile", "matdaAIga"));
        Assert.Equal(1, connector.LoginCallCount);
        Assert.Contains("Sign in again for profile 'matdaAIga'? [y/N] (N):", console.Output);

        // 5. --force: signs in immediately without prompting.
        connector.LoginCallCount = 0;
        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "auth", "login", "--force"));
        Assert.Equal(1, connector.LoginCallCount);
        Assert.True(connector.LoginForceSignIn);
    }

    [Fact]
    public async Task AuthSwitch_SwitchesExistingProfileAndRejectsUnknownOrInvalidNames()
    {
        // Bare positional name points to --profile <name>.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "switch", "work"));
        Assert.Contains("--profile <name>", error.ToString());

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "switch", "--profile", "bad_name"));
        Assert.Contains("kebab-case", errorConsole.Output);

        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "switch", "--profile", "missing-profile"));
        Assert.Contains("doesn't exist", errorConsole.Output);
        Assert.Contains("auth login --profile missing-profile", errorConsole.Output);

        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetIdentity("2nd-channel", new ProfileIdentity { AccountEmail = "two@example.com", ChannelTitle = "Second" });
        await StoreSignInAsync("2nd-channel");

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "switch", "--profile", "2ND-Channel"));
        Assert.Equal("2nd-channel", profileStore.GetActiveProfile());
        Assert.Contains("Active profile is now '2nd-channel'", console.Output);
        Assert.Contains("Second", console.Output);
        Assert.Contains("two@example.com", console.Output);

        extraEnv[AppInfo.ProfileEnvironmentVariable] = "default";
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "switch", "--profile", "2nd-channel"));
        Assert.Contains(AppInfo.ProfileEnvironmentVariable, errorConsole.Output);
    }

    [Fact]
    public async Task AuthList_MarksActiveProfileAndShowsAccountsChannelsClientsAndDefaults()
    {
        workspace.CreateClientSecret();
        workspace.WriteClientSecret(
            Path.GetRelativePath(workspace.Root, workspace.Paths.ProfileClientSecretPath("work")),
            "456-work.apps.googleusercontent.com",
            "GOCSPX-work");
        await StoreSignInAsync("default");
        await StoreSignInAsync("work");

        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetIdentity("default", new ProfileIdentity { AccountEmail = "me@example.com", ChannelTitle = "Personal", ChannelHandle = "@personal" });
        profileStore.SetIdentity("work", new ProfileIdentity { AccountEmail = "work@example.com", ChannelTitle = "Work Channel", ChannelHandle = "@workch" });
        profileStore.SetDefaults("work", new ProfileUploadDefaults { Language = "ko", Privacy = PrivacyStatus.Unlisted });
        profileStore.SetActiveProfile("work");
        extraEnv[AppInfo.ProfileEnvironmentVariable] = "default";

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "list"));
        Assert.Contains("* work", console.Output);
        Assert.Contains("me@example.com", console.Output);
        Assert.Contains("Personal (@personal)", console.Output);
        Assert.Contains("work@example.com", console.Output);
        Assert.Contains("Work Channel (@workch)", console.Output);
        Assert.Contains("profile", console.Output);
        Assert.Contains("shared", console.Output);
        Assert.Contains("language, privacy", console.Output);
        Assert.Contains(AppInfo.ProfileEnvironmentVariable, console.Output);
    }

    [Fact]
    public async Task AuthStatus_ShowsActiveProfileOnlyWithAccountChannelAndOtherProfileGuidance()
    {
        workspace.CreateClientSecret();
        await StoreSignInAsync("default");
        await StoreSignInAsync("work");
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetIdentity("default", new ProfileIdentity { AccountEmail = "personal@example.com", ChannelTitle = "Personal Channel" });
        profileStore.SetIdentity("work", new ProfileIdentity { AccountEmail = "work@example.com", ChannelTitle = "Work Channel", ChannelHandle = "@work" });
        profileStore.SetDefaults("work", new ProfileUploadDefaults { Privacy = PrivacyStatus.Unlisted });
        profileStore.SetActiveProfile("work");

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "status"));
        Assert.Contains("work (active)", console.Output);
        Assert.Contains("work@example.com", console.Output);
        Assert.Contains("Work Channel (@work)", console.Output);
        Assert.DoesNotContain("personal@example.com", console.Output);
        Assert.Contains("ytup auth list", console.Output);
        Assert.Contains("ytup auth status --profile <name>", console.Output);

        console.Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "status", "--profile", "default"));
        Assert.Contains("default (from --profile)", console.Output);
        Assert.Contains("personal@example.com", console.Output);
        Assert.Contains("Personal Channel", console.Output);
    }

    [Fact]
    public async Task AuthLogout_ProfileDeletesOnlyThatProfileAndAllSignsOutEveryProfile()
    {
        await StoreSignInAsync("default");
        await StoreSignInAsync("work");
        await StoreSignInAsync("side");
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetIdentity("work", new ProfileIdentity { AccountEmail = "work@example.com", ChannelTitle = "Work" });
        profileStore.SetDefaults("work", new ProfileUploadDefaults { Language = "ko" });
        profileStore.SetIdentity("side", new ProfileIdentity { AccountEmail = "side@example.com", ChannelTitle = "Side" });

        // Mutually exclusive check
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "logout", "--all", "--profile", "work"));
        Assert.Contains("not both", errorConsole.Output);

        // Single profile logout
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "logout", "--profile", "work", "--no-revoke"));
        Assert.Contains("Signed out of profile 'work'", console.Output);
        var tokenStore = new ProtectedTokenDataStore(workspace.Paths.TokensDirectory);
        Assert.False(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("work"));
        Assert.True(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("default"));
        Assert.True(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("side"));
        Assert.Null(profileStore.LoadProfile("work")?.Identity);
        Assert.Equal("ko", profileStore.LoadProfile("work")?.Defaults?.Language);

        // Logout --all
        console.Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "logout", "--all", "--no-revoke"));
        Assert.Contains("Signed out of 2 profiles (default, side)", console.Output);
        Assert.Empty(Directory.GetFiles(workspace.Paths.TokensDirectory));
        Assert.Null(profileStore.LoadProfile("side")?.Identity);

        // Logout --all when nobody is signed in
        console.Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "logout", "--all", "--no-revoke"));
        Assert.Contains("Not signed in to any profile", console.Output);
    }

    [Fact]
    public async Task AuthInit_PerProfileClientAndSharedReplacementIsolateSignIns()
    {
        var sharedDownload = workspace.WriteClientSecret("Downloads/shared1.json", "111-shared.apps.googleusercontent.com", "GOCSPX-s1");
        var workDownload = workspace.WriteClientSecret("Downloads/work1.json", "222-work.apps.googleusercontent.com", "GOCSPX-w1");

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", sharedDownload, "--keep"));
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", workDownload, "--profile", "work", "--keep"));

        Assert.True(File.Exists(workspace.Paths.DefaultClientSecretPath));
        Assert.True(File.Exists(workspace.Paths.ProfileClientSecretPath("work")));
        Assert.Contains("auth login --profile work", console.Output);

        await StoreSignInAsync("default");
        await StoreSignInAsync("work");
        var tokenStore = new ProtectedTokenDataStore(workspace.Paths.TokensDirectory);

        // Replacing the shared client deletes default's token, NOT work's token (which uses work's own client).
        var sharedDownload2 = workspace.WriteClientSecret("Downloads/shared2.json", "333-shared2.apps.googleusercontent.com", "GOCSPX-s2");
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", sharedDownload2, "--force"));
        Assert.False(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("default"));
        Assert.True(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("work"));

        // Replacing work's per-profile client deletes ONLY work's token, NOT default's new token.
        await StoreSignInAsync("default");
        var workDownload2 = workspace.WriteClientSecret("Downloads/work2.json", "444-work2.apps.googleusercontent.com", "GOCSPX-w2");
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", workDownload2, "--profile", "work", "--force"));
        Assert.True(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("default"));
        Assert.False(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("work"));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task AuthInit_RecognizesConfigAndProfilesAsOwnEntriesAndWarnsOnLooseProfileClient()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows protects the file with the user profile's ACL.");
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetActiveProfile("work");
        profileStore.SetDefaults("work", new ProfileUploadDefaults { Language = "ko" });
        File.SetUnixFileMode(workspace.Paths.Root, SharedFolder);

        var download = workspace.WriteClientSecret("Downloads/client_secret_work.json", "222-work.apps.googleusercontent.com", "GOCSPX-w");
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", download, "--profile", "work"));

        // Root has only ytup-owned entries (config.json, profiles/), so it is tightened without warnings.
        Assert.Equal(OwnerOnlyFolder, File.GetUnixFileMode(workspace.Paths.Root));
        Assert.Equal(OwnerReadWrite, File.GetUnixFileMode(workspace.Paths.ProfileClientSecretPath("work")));
        Assert.Empty(errorConsole.Output);

        // Loosening the per-profile client is detected by auth status --profile work.
        File.SetUnixFileMode(workspace.Paths.ProfileClientSecretPath("work"), SharedFile);
        console.Clear();
        console.Profile.Width = 1000;
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "status", "--profile", "work"));
        Assert.Contains("run 'ytup auth init --profile work'", console.Output);
    }

    [Fact]
    public async Task Defaults_ShowSetMergeValidateAndClearPerProfile()
    {
        // Fresh install (0 profiles): read-only, creates nothing (both bare 'defaults' and 'defaults show').
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults"));
        Assert.Contains("No profiles configured yet", console.Output);
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "show"));
        Assert.False(Directory.Exists(workspace.Paths.Root));

        // defaults set without active profile or --profile fails cleanly.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("defaults", "set", "--language", "ko"));
        Assert.Contains("No active profile", errorConsole.Output);

        // Invalid defaults rejected without saving.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("defaults", "set", "--profile", "work", "--category", "not-a-category", "--language", "bad!!"));
        Assert.Contains("category", errorConsole.Output);
        Assert.Contains("language", errorConsole.Output);
        Assert.False(File.Exists(workspace.Paths.ProfileMetadataPath("work")));

        // Set description-file and metadata fields on profile 'work'.
        var footer = workspace.WriteText("footer.md", "Subscribe for more!");
        Assert.Equal(ExitCodes.Success, await RunAsync(
            "defaults", "set", "--profile", "work",
            "--description-file", "footer.md",
            "--tags", "dotnet,ai",
            "--category", "Science & Technology",
            "--language", "ko",
            "--playlist", "PL0123456789abcdef",
            "--privacy", "unlisted",
            "--made-for-kids", "false",
            "--synthetic-media", "false",
            "--embeddable", "true",
            "--public-stats-viewable", "true",
            "--license", "creativeCommon"));

        // Incremental merge keeps existing values and switches description-file to inline description.
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "set", "--profile", "work", "--description", "Updated inline footer"));
        var saved = new ProfileStore(workspace.Paths).LoadProfile("work")!.Defaults!;
        Assert.Equal("Updated inline footer", saved.Description);
        Assert.Null(saved.DescriptionFile);
        Assert.Equal(["dotnet", "ai"], saved.Tags);
        Assert.Equal("ko", saved.Language);
        Assert.Equal(PrivacyStatus.Unlisted, saved.Privacy);
        Assert.Equal(VideoLicense.CreativeCommon, saved.License);

        // Show defaults (both bare 'defaults' and 'defaults show')
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "--profile", "work"));
        Assert.Contains("Updated inline footer", console.Output);
        Assert.Contains("28 (Science & Technology)", console.Output);
        Assert.Contains("creativeCommon", console.Output);

        using var showConsole = CreateConsole();
        var showEnv = new CliEnvironment
        {
            Console = showConsole,
            ErrorConsole = errorConsole,
            Output = output,
            Error = error,
            IsInteractive = false,
            CurrentDirectory = workspace.Root,
            TimeProvider = TestData.Clock(),
            GetEnvironmentVariable = name => name == AppInfo.HomeEnvironmentVariable ? workspace.Paths.Root : null,
            ConnectorFactory = (_, _, _) => connector,
            DescriptionEditor = descriptionEditor,
            DownloadsDirectory = workspace.PathOf("Downloads"),
        };
        Assert.Equal(ExitCodes.Success, await CliApplication.RunAsync(["defaults", "show", "--profile", "work"], showEnv, TestContext.Current.CancellationToken));
        Assert.Contains("Updated inline footer", showConsole.Output);
        Assert.Contains("28 (Science & Technology)", showConsole.Output);
        Assert.Contains("creativeCommon", showConsole.Output);

        // Clear specific fields
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "clear", "--profile", "work", "--description", "--tags"));
        var afterPartialClear = new ProfileStore(workspace.Paths).LoadProfile("work")!.Defaults!;
        Assert.Null(afterPartialClear.Description);
        Assert.Null(afterPartialClear.Tags);
        Assert.Equal("ko", afterPartialClear.Language);

        // Clear validation errors
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("defaults", "clear", "--profile", "work"));
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("defaults", "clear", "--profile", "work", "--all", "--language"));

        // Clear all
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "clear", "--profile", "work", "--all"));
        Assert.Null(new ProfileStore(workspace.Paths).LoadProfile("work")?.Defaults);
        Assert.True(File.Exists(footer));
    }

    [Fact]
    public async Task Upload_SameVideoUploadsIndependentlyToDifferentProfilesAndRecordsChannel()
    {
        workspace.CreateVideo();
        connector.Client.InsertedChannelId = "UCdefault";
        connector.Client.InsertedChannelTitle = "Personal Channel";

        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--video", "talk.mp4", "--title", "Keynote", "--yes", "--no-input"));
        Assert.Equal("default", connector.LastProfile);
        Assert.Equal("Personal Channel", new ProfileStore(workspace.Paths).LoadProfile("default")?.Identity?.ChannelTitle);

        // Uploading the same file again to 'work' runs a fresh upload instead of reporting "Nothing to do".
        connector.Client.Calls.Clear();
        connector.Client.InsertedChannelId = "UCwork";
        connector.Client.InsertedChannelTitle = "Work Channel";

        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--profile", "work", "--video", "talk.mp4", "--title", "Keynote", "--yes", "--no-input"));
        Assert.Equal("work", connector.LastProfile);
        Assert.Equal(["videos.insert"], connector.Client.Calls);
        Assert.Equal("Work Channel", new ProfileStore(workspace.Paths).LoadProfile("work")?.Identity?.ChannelTitle);
    }

    [Fact]
    public async Task Upload_AppliesProfileDefaultsWithPrecedenceAndSwitchesWithActiveProfile()
    {
        workspace.CreateVideo();
        workspace.WriteText("default-footer.md", "Default profile footer");
        workspace.WriteText("meta.json", """{ "title": "From JSON", "language": "en" }""");

        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetDefaults("work", new ProfileUploadDefaults
        {
            DescriptionFile = workspace.PathOf("default-footer.md"),
            Tags = ["work-tag"],
            Category = "28",
            Language = "ko",
            Playlist = "PLworkplaylist12345",
            Privacy = PrivacyStatus.Unlisted,
            SelfDeclaredMadeForKids = false,
            License = VideoLicense.CreativeCommon,
        });
        profileStore.SetActiveProfile("work");

        // CLI option (--tags) > JSON (--meta language) > profile defaults (descriptionFile, category, playlist, privacy, madeForKids, license).
        Assert.Equal(ExitCodes.Success, await RunAsync(
            "upload", "--video", "talk.mp4", "--meta", "meta.json",
            "--tags", "cli-tag", "--yes", "--no-input"));

        Assert.Equal("work", connector.LastProfile);
        var inserted = connector.Client.Inserted!;
        Assert.Equal("From JSON", inserted.Title);
        Assert.Equal("Default profile footer", inserted.Description);
        Assert.Equal(["cli-tag"], inserted.Tags);
        Assert.Equal("28", inserted.CategoryId);
        Assert.Equal("en", inserted.DefaultLanguage);
        Assert.False(inserted.Status.SelfDeclaredMadeForKids);
        Assert.Equal("creativeCommon", inserted.Status.License);
        Assert.Contains("playlistItems.insert(PLworkplaylist12345)", connector.Client.Calls);
        Assert.Equal("unlisted", Assert.Single(connector.Client.StatusUpdates).PrivacyStatus);
    }

    [Fact]
    public async Task Upload_GuidedPromptsHonorProfileDefaultsAndEscapeChannelTitleInConfirmation()
    {
        workspace.CreateVideo();
        workspace.WriteText("desc.txt", "Channel template description");
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetDefaults("work", new ProfileUploadDefaults
        {
            DescriptionFile = workspace.PathOf("desc.txt"),
            Tags = ["dotnet", "kr"],
            Language = "ko",
            Privacy = PrivacyStatus.Unlisted,
        });
        profileStore.SetActiveProfile("work");

        connector.CustomStatus = new AuthStatus(
            "work",
            workspace.ClientSecretPath,
            true,
            "123-abc.apps.googleusercontent.com",
            null,
            workspace.Paths.TokensDirectory,
            SignedIn: true,
            new HashSet<string>([YouTubeScopes.Upload, YouTubeScopes.ForceSsl]),
            HasRefreshToken: true,
            DateTimeOffset.UtcNow.AddHours(1),
            null,
            new ProfileIdentity
            {
                AccountEmail = "work@example.com",
                ChannelId = "UCwork",
                ChannelTitle = "[Dev] Work Channel",
                ChannelHandle = "@devwork",
            });

        console.Profile.Capabilities.Interactive = true;
        console.Input.PushTextWithEnter("talk.mp4"); // Video
        console.Input.PushTextWithEnter("Guided with defaults"); // Title
        console.Input.PushTextWithEnter("n"); // Skip editor -> keeps profile default descriptionFile
        console.Input.PushTextWithEnter(""); // Empty tags -> keeps profile default tags
        console.Input.PushTextWithEnter(""); // No thumbnail
        console.Input.PushTextWithEnter(""); // No captions
        console.Input.PushTextWithEnter("n"); // No localizations
        console.Input.PushKey(ConsoleKey.Enter); // First choice is profile default (Unlisted)
        console.Input.PushTextWithEnter("y"); // Confirm upload

        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "upload"));

        Assert.Contains("Profile", console.Output);
        Assert.Contains("[Dev] Work Channel (@devwork)", console.Output);
        Assert.Contains("work@example.com", console.Output);
        Assert.Contains("Upload to 'work' ([Dev] Work Channel (@devwork)) with these settings?", console.Output);
        Assert.Equal("Channel template description", connector.Client.Inserted!.Description);
        Assert.Equal(["dotnet", "kr"], connector.Client.Inserted.Tags);
        Assert.Equal("ko", connector.Client.Inserted.DefaultLanguage);
        Assert.Equal("unlisted", Assert.Single(connector.Client.StatusUpdates).PrivacyStatus);
    }

    [Fact]
    public async Task Upload_DryRunWithEmptyAppHomeWritesNothing()
    {
        workspace.CreateVideo();

        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--video", "talk.mp4", "--title", "Dry", "--dry-run", "--no-input"));
        Assert.False(Directory.Exists(workspace.Paths.Root));
    }

    [Fact]
    public async Task Upload_ResolvesProfilePrecedenceAndUsesPerProfileClientSecret()
    {
        workspace.CreateVideo();
        workspace.CreateClientSecret();
        var workSecret = workspace.WriteClientSecret(
            Path.GetRelativePath(workspace.Root, workspace.Paths.ProfileClientSecretPath("work")),
            "222-work.apps.googleusercontent.com",
            "GOCSPX-work");
        var envSecret = workspace.WriteClientSecret(
            Path.GetRelativePath(workspace.Root, workspace.Paths.ProfileClientSecretPath("env-ch")),
            "333-env.apps.googleusercontent.com",
            "GOCSPX-env");

        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetActiveProfile("work");

        // Active profile from config.json -> work (uses work's per-profile client_secret.json).
        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--video", "talk.mp4", "--title", "One", "--dry-run", "--no-input"));
        Assert.Equal("work", connector.LastProfile);
        Assert.Equal(workSecret, connector.LastClientSecretPath);

        // YTUP_PROFILE overrides active profile -> Env-Ch (casing preserved while matching env-ch folder).
        extraEnv[AppInfo.ProfileEnvironmentVariable] = "Env-Ch";
        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--video", "talk.mp4", "--title", "Two", "--dry-run", "--no-input"));
        Assert.Equal("Env-Ch", connector.LastProfile);
        Assert.Equal(envSecret, connector.LastClientSecretPath);

        // --profile overrides YTUP_PROFILE -> default (falls back to shared client_secret.json).
        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--profile", "DEFAULT", "--video", "talk.mp4", "--title", "Three", "--dry-run", "--no-input"));
        Assert.Equal("default", connector.LastProfile);
        Assert.Equal(workspace.ClientSecretPath, connector.LastClientSecretPath);
    }

    [Fact]
    public async Task Upload_RecordsChannelFromVideosInsertEvenWhenLaterStepFails()
    {
        workspace.CreateVideo();
        workspace.CreateCaption();
        connector.Client.InsertedChannelId = "UCpartial";
        connector.Client.InsertedChannelTitle = "Partial Channel";
        connector.Client.FailOn = call => call.StartsWith("captions.insert", StringComparison.Ordinal)
            ? new YouTubeApiException("captions.insert failed", "forbidden", 403)
            : null;

        var exitCode = await RunAsync(
            "upload", "--profile", "work", "--video", "talk.mp4", "--title", "Keynote",
            "--caption", "ko=ko.srt", "--yes", "--no-input");

        Assert.Equal(ExitCodes.Error, exitCode);
        var identity = new ProfileStore(workspace.Paths).LoadProfile("work")?.Identity;
        Assert.Equal("UCpartial", identity?.ChannelId);
        Assert.Equal("Partial Channel", identity?.ChannelTitle);
    }

    [Fact]
    public async Task Upload_GuidedEditorPreFillsProfileDefaultDescriptionAndOverwritesOnSave()
    {
        workspace.CreateVideo();
        workspace.WriteText("template.md", "Channel footer template");
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetDefaults("default", new ProfileUploadDefaults
        {
            DescriptionFile = workspace.PathOf("template.md"),
        });

        var editor = new FakeEditor("Video body\n\nChannel footer template");
        descriptionEditor = editor;
        console.Profile.Capabilities.Interactive = true;
        console.Input.PushTextWithEnter("talk.mp4");
        console.Input.PushTextWithEnter("Prefill test");
        console.Input.PushTextWithEnter("y"); // Open editor -> pre-filled with template.md
        console.Input.PushTextWithEnter("");  // No tags
        console.Input.PushTextWithEnter("");  // No thumbnail
        console.Input.PushTextWithEnter("");  // No captions
        console.Input.PushTextWithEnter("n"); // No localizations
        console.Input.PushKey(ConsoleKey.Enter); // Private
        console.Input.PushTextWithEnter("y"); // Confirm

        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "upload"));
        Assert.Equal("Channel footer template", editor.LastInitialText);
        Assert.Equal("Video body\n\nChannel footer template", connector.Client.Inserted!.Description);
    }

    [Fact]
    public async Task Upload_SummaryMarksForceSslTokenAsAlreadyGrantedForPrivateUploads()
    {
        workspace.CreateVideo();
        connector.CustomStatus = new AuthStatus(
            "default",
            workspace.ClientSecretPath,
            true,
            "123-abc.apps.googleusercontent.com",
            null,
            workspace.Paths.TokensDirectory,
            SignedIn: true,
            new HashSet<string>([YouTubeScopes.ForceSsl, YouTubeScopes.OpenId, YouTubeScopes.Email]),
            HasRefreshToken: true,
            DateTimeOffset.UtcNow.AddHours(1),
            null);

        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--video", "talk.mp4", "--title", "Private", "--dry-run", "--no-input"));
        Assert.Contains("Already granted.", console.Output);
        Assert.DoesNotContain("lacks youtube.upload", console.Output);
    }

    [Fact]
    public async Task ProfileCasing_IsPreservedInDisplayWhileLookupsAreCaseInsensitive()
    {
        workspace.CreateClientSecret();
        workspace.CreateVideo();
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetIdentity("matdaAIga", new ProfileIdentity
        {
            AccountEmail = "matda@example.com",
            ChannelId = "UCmatda",
            ChannelTitle = "MatdaAIga Channel",
            ChannelHandle = "@matdaaiga",
        });
        await StoreSignInAsync("matdaAIga");

        // Lookup with lowercase displays 'matdaAIga' in auth status.
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "status", "--profile", "matdaaiga"));
        Assert.Contains("matdaAIga (from --profile)", console.Output);
        Assert.DoesNotContain("matdaaiga (from --profile)", console.Output);
        Assert.Contains("matda@example.com", console.Output);

        // auth list displays 'matdaAIga'.
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "list"));
        Assert.Contains("matdaAIga", console.Output);

        // auth switch with lowercase activates and displays 'matdaAIga'.
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "switch", "--profile", "matdaaiga"));
        Assert.Contains("Active profile is now 'matdaAIga'", console.Output);

        // defaults set/show with lowercase preserves 'matdaAIga'.
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "set", "--profile", "matdaaiga", "--language", "ko"));
        Assert.Contains("Saved upload defaults for profile 'matdaAIga'.", console.Output);
        Assert.Equal("matdaAIga", profileStore.LoadProfile("matdaaiga")!.Name);

        // upload with lowercase resolves and displays 'matdaAIga' and shares the same state.
        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--profile", "MATDAAIGA", "--video", "talk.mp4", "--title", "Case test", "--yes", "--no-input"));
        Assert.Equal("matdaAIga", connector.LastProfile);
        Assert.Contains("matdaAIga", console.Output);

        // auth logout --all reports 'matdaAIga' and removes the token stored under 'matdaaiga'.
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "logout", "--all", "--no-revoke"));
        Assert.Contains("Signed out of 1 profile (matdaAIga)", console.Output);
        Assert.Empty(Directory.GetFiles(workspace.Paths.TokensDirectory));
    }

    [Fact]
    public async Task AuthLogin_ExplicitProfileUpdatesStaleLowercaseNameOnFreshOrForcedLogin()
    {
        workspace.CreateClientSecret();
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetDefaults("matdaaiga", new ProfileUploadDefaults { Language = "ko" });
        profileStore.SetActiveProfile("matdaaiga");

        // Fresh login (no stored token) with explicit mixed casing updates stale lowercase name in profile.json and config.json.
        connector.CustomLoginResult = new LoginResult(
            new HashSet<string>([YouTubeScopes.ForceSsl, YouTubeScopes.OpenId, YouTubeScopes.Email]),
            UsedBrowser: true,
            new ProfileIdentity { AccountEmail = "matda@example.com", ChannelTitle = "MatdaAIga" });

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "login", "--profile", "matdaAIga"));
        Assert.Equal("matdaAIga", connector.LastProfile);
        Assert.Contains("Signed in to profile 'matdaAIga'", console.Output);
        Assert.Equal("matdaAIga", profileStore.LoadProfile("matdaaiga")!.Name);
        Assert.Equal("matdaAIga", profileStore.GetActiveProfile());

        // Subsequent lowercase status lookup displays 'matdaAIga'.
        await StoreSignInAsync("matdaAIga");
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "status", "--profile", "matdaaiga"));
        Assert.Contains("matdaAIga (active, from --profile)", console.Output);
    }

    [Fact]
    public async Task AuthList_ShowsEmptyMessageWhenNoProfilesExistAndListsOnlyConfiguredProfiles()
    {
        // Empty YTUP_HOME -> no profiles, writes nothing.
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "list"));
        Assert.Contains("No profiles configured yet", console.Output);
        Assert.False(Directory.Exists(workspace.Paths.Root));

        // Creating only 'matdaAIga' lists only '* matdaAIga' (no unconfigured 'default' row).
        workspace.CreateClientSecret();
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetIdentity("matdaAIga", new ProfileIdentity { AccountEmail = "ai@example.com", ChannelTitle = "MatdaAIga" });
        profileStore.SetActiveProfile("matdaAIga");
        await StoreSignInAsync("matdaAIga");

        using var secondConsole = CreateConsole();
        var env = new CliEnvironment
        {
            Console = secondConsole,
            ErrorConsole = errorConsole,
            Output = output,
            Error = error,
            IsInteractive = false,
            CurrentDirectory = workspace.Root,
            TimeProvider = TestData.Clock(),
            GetEnvironmentVariable = name => name == AppInfo.HomeEnvironmentVariable ? workspace.Paths.Root : null,
            ConnectorFactory = (_, _, _) => connector,
            DescriptionEditor = descriptionEditor,
            DownloadsDirectory = workspace.PathOf("Downloads"),
        };
        Assert.Equal(ExitCodes.Success, await CliApplication.RunAsync(["auth", "list"], env, TestContext.Current.CancellationToken));
        Assert.Contains("* matdaAIga", secondConsole.Output);
        Assert.DoesNotContain("default", secondConsole.Output);
    }

    [Fact]
    public async Task AuthRemove_DeletesAnyProfileIncludingDefaultSwitchesOrClearsActiveAndHonorsConfirmation()
    {
        workspace.CreateClientSecret();
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetIdentity("matdaAIga", new ProfileIdentity { AccountEmail = "ai@example.com", ChannelTitle = "MatdaAIga" });
        profileStore.SetDefaults("matdaAIga", new ProfileUploadDefaults { Language = "ko" });
        profileStore.SetActiveProfile("matdaAIga");
        await StoreSignInAsync("matdaAIga");
        await StoreSignInAsync("default");

        // Bare positional name points to --profile <name>.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "remove", "matdaAIga", "--force"));
        Assert.Contains("--profile <name>", error.ToString());

        // Unknown profile fails cleanly.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "remove", "--profile", "no-such-profile", "--force"));
        Assert.Contains("doesn't exist", errorConsole.Output);

        // Non-interactive without --force refuses.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "remove", "--profile", "matdaaiga"));
        Assert.Contains("--force", errorConsole.Output);
        Assert.True(profileStore.Exists("matdaAIga"));

        // Interactive decline keeps everything intact.
        console.Profile.Capabilities.Interactive = true;
        console.Input.PushTextWithEnter("n");
        Assert.Equal(ExitCodes.Error, await RunAsync(interactive: true, "auth", "remove", "--profile", "matdaaiga", "--no-revoke"));
        Assert.Contains("Remove profile 'matdaAIga'? [y/N] (N):", console.Output);
        Assert.True(profileStore.Exists("matdaAIga"));

        // Interactive confirm deletes 'matdaAIga', switches active to remaining 'default', warns on YTUP_PROFILE.
        extraEnv[AppInfo.ProfileEnvironmentVariable] = "matdaAIga";
        console.Input.PushTextWithEnter("y");
        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "auth", "remove", "--profile", "matdaaiga", "--no-revoke"));
        Assert.Contains("Removed profile 'matdaAIga'.", console.Output);
        Assert.Contains("Active profile switched to 'default'.", console.Output);
        Assert.Contains(AppInfo.ProfileEnvironmentVariable, errorConsole.Output);

        var tokenStore = new ProtectedTokenDataStore(workspace.Paths.TokensDirectory);
        Assert.False(profileStore.Exists("matdaAIga"));
        Assert.False(Directory.Exists(workspace.Paths.ProfileDirectory("matdaaiga")));
        Assert.False(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("matdaaiga"));
        Assert.True(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("default"));
        Assert.Equal("default", profileStore.GetActiveProfile());

        // 'default' can also be removed like any other profile; removing the last profile leaves none.
        extraEnv.Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "remove", "--profile", "default", "--force", "--no-revoke"));
        Assert.Contains("Removed profile 'default'.", console.Output);
        Assert.Contains("No profiles remain.", console.Output);
        Assert.False(profileStore.Exists("default"));
        Assert.Null(profileStore.GetActiveProfile());
        Assert.Empty(profileStore.ListProfiles());
    }

    [Fact]
    public async Task AuthStatus_NeverPrintsIdTokenOrClientSecret()
    {
        workspace.CreateClientSecret("GOCSPX-super-secret");
        var header = System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes("""{"alg":"RS256"}"""));
        var payload = System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes("""{"email":"safe@example.com"}"""));
        var fakeIdToken = $"{header}.{payload}.super-secret-signature";
        await StoreSignInAsync("default", $"{YouTubeScopes.Upload} {YouTubeScopes.OpenId} {YouTubeScopes.Email}", fakeIdToken);

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "status"));
        Assert.Contains("safe@example.com", console.Output);
        Assert.DoesNotContain("super-secret-signature", console.Output);
        Assert.DoesNotContain("GOCSPX-super-secret", console.Output);
    }

    [Fact]
    public async Task Upload_LocalizationsFromMetaAndCliOptionsMergeAndRenderInSummary()
    {
        workspace.CreateVideo();
        workspace.WriteText("desc-ko.md", "한국어 설명 파일 내용");
        workspace.WriteText("video.json", """
            {
              "video": "talk.mp4",
              "title": "English title",
              "description": "English description",
              "language": "en",
              "localizations": {
                "ko": { "title": "기존 한국어 제목", "descriptionFile": "desc-ko.md" },
                "ja": { "title": "日本語タイトル", "description": "日本語の説明" }
              }
            }
            """);

        var exitCode = await RunAsync(
            "upload", "--meta", "video.json",
            "--localized-title", "ko=수정된 한국어 제목", "fr=Titre français",
            "--localized-description", "fr=Description en français",
            "--yes", "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Contains("Localizations", console.Output);
        Assert.Contains("ko: 수정된 한국어 제목", console.Output);
        Assert.Contains("ja: 日本語タイトル", console.Output);
        Assert.Contains("fr: Titre français", console.Output);

        var inserted = connector.Client.Inserted!;
        Assert.Equal("en", inserted.DefaultLanguage);
        Assert.Equal(
            [
                new LocalizedMetadata("ko", "수정된 한국어 제목", "한국어 설명 파일 내용"),
                new LocalizedMetadata("ja", "日本語タイトル", "日本語の説明"),
                new LocalizedMetadata("fr", "Titre français", "Description en français"),
            ],
            inserted.Localizations);
    }

    [Fact]
    public async Task Upload_LocalizationsValidateWarnsWithoutLanguageAndUploadUsesProfileDefaultLanguage()
    {
        workspace.CreateVideo();
        workspace.WriteText("video.json", """
            {
              "video": "talk.mp4",
              "title": "English title",
              "localizations": {
                "ko": { "title": "한국어 제목", "description": "한국어 설명" }
              }
            }
            """);

        // validate warns (doesn't fail) when language is omitted because defaults or --language can provide it.
        Assert.Equal(ExitCodes.Success, await RunAsync("validate", "video.json"));
        Assert.Contains("warning language:", console.Output);

        // upload without language or profile default fails with exit code 2.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("upload", "--meta", "video.json", "--yes", "--no-input"));
        Assert.Contains("No language is set", errorConsole.Output);

        // Once profile defaults provide language, upload succeeds and sends the localization.
        new ProfileStore(workspace.Paths).SetDefaults("default", new ProfileUploadDefaults { Language = "en" });
        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--meta", "video.json", "--yes", "--no-input"));
        Assert.Equal("en", connector.Client.Inserted!.DefaultLanguage);
        Assert.Single(connector.Client.Inserted.Localizations!);
    }

    [Fact]
    public async Task Upload_RejectsMalformedDuplicateAndIncompleteLocalizedCliOptions()
    {
        workspace.CreateVideo();

        // Malformed lang=value.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync(
            "upload", "--video", "talk.mp4", "--title", "Keynote", "--language", "en",
            "--localized-title", "ko-without-equals", "--yes", "--no-input"));
        Assert.Contains("--localized-title", errorConsole.Output);

        // Duplicate language within the same option.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync(
            "upload", "--video", "talk.mp4", "--title", "Keynote", "--language", "en",
            "--localized-title", "ko=하나", "KO=둘", "--localized-description", "ko=설명", "--yes", "--no-input"));
        Assert.Contains("more than one", errorConsole.Output);

        // Missing localized description fails validation.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync(
            "upload", "--video", "talk.mp4", "--title", "Keynote", "--language", "en",
            "--localized-title", "ko=제목만", "--yes", "--no-input"));
        Assert.Contains("localizations.ko.description", errorConsole.Output);
    }

    [Fact]
    public async Task Upload_GuidedPromptsAddLocalizationsViaEditorAndFile()
    {
        workspace.CreateVideo();
        workspace.WriteText("desc-ja.md", "日本語ファイル説明");
        descriptionEditor = new SequenceEditor("English edited description", "한국어 에디터 설명");

        console.Profile.Capabilities.Interactive = true;
        console.Input.PushTextWithEnter("talk.mp4");           // Video
        console.Input.PushTextWithEnter("English title");      // Title
        console.Input.PushTextWithEnter("y");                  // Top-level description in editor
        console.Input.PushTextWithEnter("");                   // Tags
        console.Input.PushTextWithEnter("");                   // Thumbnail
        console.Input.PushTextWithEnter("");                   // Captions
        console.Input.PushTextWithEnter("y");                  // Add localizations?
        console.Input.PushTextWithEnter("en");                 // Default language
        console.Input.PushTextWithEnter("ko");                 // First localized language
        console.Input.PushTextWithEnter("Korean title");       // Title (ko)
        console.Input.PushKey(ConsoleKey.Enter);               // Description (ko): Write in editor
        console.Input.PushTextWithEnter("ja");                 // Second localized language
        console.Input.PushTextWithEnter("Japanese title");     // Title (ja)
        console.Input.PushKey(ConsoleKey.DownArrow);           // Description (ja): Use a .txt or .md file
        console.Input.PushKey(ConsoleKey.Enter);
        console.Input.PushTextWithEnter("desc-ja.md");         // Description file (ja)
        console.Input.PushTextWithEnter("");                   // Finish localizations
        console.Input.PushKey(ConsoleKey.Enter);               // Visibility: Private
        console.Input.PushTextWithEnter("y");                  // Confirm upload

        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "upload"));

        var inserted = connector.Client.Inserted!;
        Assert.Equal("en", inserted.DefaultLanguage);
        Assert.Equal("English edited description", inserted.Description);
        Assert.Equal(
            [
                new LocalizedMetadata("ko", "Korean title", "한국어 에디터 설명"),
                new LocalizedMetadata("ja", "Japanese title", "日本語ファイル説明"),
            ],
            inserted.Localizations);
    }

    [Fact]
    public async Task Upload_InteractiveNonGuidedPromptsForMissingDefaultLanguageWhenLocalizationsSet()
    {
        workspace.CreateVideo();
        workspace.WriteText("video.json", """
            {
              "video": "talk.mp4",
              "title": "English title",
              "localizations": {
                "ko": { "title": "한국어 제목", "description": "한국어 설명" }
              }
            }
            """);

        console.Profile.Capabilities.Interactive = true;
        console.Input.PushTextWithEnter("en"); // Prompted missing default language
        console.Input.PushTextWithEnter("y");  // Confirm upload

        Assert.Equal(ExitCodes.Success, await RunAsync(interactive: true, "upload", "--meta", "video.json"));
        Assert.Equal("en", connector.Client.Inserted!.DefaultLanguage);
        Assert.Single(connector.Client.Inserted.Localizations!);
    }

    [Fact]
    public async Task AuthInit_DryRunPreviewsInstallAndReplacementWithoutMutatingFilesOrTokens()
    {
        var download = workspace.WriteText(
            "downloaded_client.json",
            """{"installed":{"client_id":"111-first.apps.googleusercontent.com","client_secret":"GOCSPX-one","auth_uri":"https://accounts.google.com/o/oauth2/auth","token_uri":"https://oauth2.googleapis.com/token"}}""");

        // Fresh install dry-run leaves ~/.ytup untouched and keeps the downloaded file.
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", download, "--no-input", "--dry-run"));
        Assert.Contains("Would install", console.Output);
        Assert.Contains("Would delete the downloaded file", console.Output);
        Assert.Contains("Dry run:", console.Output);
        Assert.False(File.Exists(workspace.Paths.DefaultClientSecretPath));
        Assert.True(File.Exists(download));

        // Install for real, sign in, then dry-run replacing with a different client ID without --force.
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", download, "--keep", "--no-input"));
        await StoreSignInAsync("default");
        new ProfileStore(workspace.Paths).SetActiveProfile("default");

        var replacement = workspace.WriteText(
            "replacement_client.json",
            """{"installed":{"client_id":"222-second.apps.googleusercontent.com","client_secret":"GOCSPX-two","auth_uri":"https://accounts.google.com/o/oauth2/auth","token_uri":"https://oauth2.googleapis.com/token"}}""");

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", replacement, "--no-input", "--dry-run"));
        Assert.Contains("Would replace", console.Output);
        Assert.Contains("Would delete the local sign-in", console.Output);
        Assert.Contains("--force", console.Output);
        Assert.Equal("111-first.apps.googleusercontent.com", ClientSecretsLoader.Load(workspace.Paths.DefaultClientSecretPath).ClientId);
        Assert.True(new ProtectedTokenDataStore(workspace.Paths.TokensDirectory).HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("default"));
        Assert.True(File.Exists(replacement));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task AuthInit_DryRunWithoutFilePreviewsPermissionFixesWithoutChmod()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows protects the file with the user profile's ACL.");
        workspace.CreateClientSecret();
        File.SetUnixFileMode(workspace.Paths.Root, SharedFolder);
        File.SetUnixFileMode(workspace.ClientSecretPath, SharedFile);

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", "--dry-run"));
        Assert.Contains("Would remove other users' access", console.Output);
        Assert.Contains("Dry run:", console.Output);
        Assert.Equal(SharedFolder, File.GetUnixFileMode(workspace.Paths.Root));
        Assert.Equal(SharedFile, File.GetUnixFileMode(workspace.ClientSecretPath));
    }

    [Fact]
    public async Task AuthLogout_DryRunPreviewsWithoutDeletingTokens()
    {
        workspace.CreateClientSecret();
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetActiveProfile("default");
        profileStore.EnsureRegistered("work");
        await StoreSignInAsync("default");
        await StoreSignInAsync("work");

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "logout", "--profile", "work", "--dry-run"));
        Assert.Contains("Would sign out of profile 'work' and revoke access at Google.", console.Output);
        Assert.Contains("Dry run:", console.Output);

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "logout", "--all", "--no-revoke", "--dry-run"));
        Assert.Contains("Would sign out of 2 profiles (default, work).", console.Output);

        var tokenStore = new ProtectedTokenDataStore(workspace.Paths.TokensDirectory);
        Assert.True(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("default"));
        Assert.True(tokenStore.HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("work"));
    }

    [Fact]
    public async Task AuthRemove_DryRunPreviewsDeletionAndActiveSwitchWithoutForceOrMutation()
    {
        workspace.CreateClientSecret();
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.EnsureRegistered("default");
        profileStore.SetActiveProfile("work");
        profileStore.SetDefaults("work", new ProfileUploadDefaults { Privacy = PrivacyStatus.Unlisted });
        await StoreSignInAsync("work");

        var video = workspace.CreateVideo();
        var guard = new InputFileGuard(workspace.Paths, workspace.Paths.DefaultClientSecretPath);
        var snapshot = guard.Inspect(video, InputFileKind.Video);
        var stateStore = new ProtectedUploadStateStore(workspace.Paths, "work");
        stateStore.Save(UploadState.KeyFor(snapshot, "work"), new UploadState
        {
            VideoPath = snapshot.FinalPath,
            VideoFingerprint = snapshot.Fingerprint,
            VideoId = "vid12345678",
        });

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "remove", "--profile", "work", "--no-input", "--dry-run"));
        Assert.Contains("Would remove profile 'work' and revoke access at Google.", console.Output);
        Assert.Contains("local sign-in token", console.Output);
        Assert.Contains("upload defaults", console.Output);
        Assert.Contains("1 saved upload progress file", console.Output);
        Assert.Contains("Active profile would switch to 'default'.", console.Output);
        Assert.Contains("Dry run:", console.Output);

        // Nothing on disk changed.
        Assert.True(profileStore.Exists("work"));
        Assert.Equal("work", profileStore.GetActiveProfile());
        Assert.True(new ProtectedTokenDataStore(workspace.Paths.TokensDirectory).HasKey<Google.Apis.Auth.OAuth2.Responses.TokenResponse>("work"));
    }

    [Fact]
    public async Task Defaults_DryRunValidatesAndPreviewsWithoutSaving()
    {
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetActiveProfile("default");

        // Invalid input still fails with exit code 2 even in dry-run.
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("defaults", "set", "--category", "not-a-category", "--dry-run"));

        // Valid defaults set --dry-run renders table but does not persist.
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "set", "--privacy", "unlisted", "--language", "ko", "--dry-run"));
        Assert.Contains("Would save upload defaults for profile 'default'.", console.Output);
        Assert.Contains("Dry run:", console.Output);
        Assert.Null(profileStore.LoadProfile("default")?.Defaults);

        // Persist defaults, then verify defaults clear --dry-run leaves them intact.
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "set", "--privacy", "unlisted", "--language", "ko"));
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "clear", "--privacy", "--dry-run"));
        Assert.Contains("Would clear upload defaults (privacy) for profile 'default'.", console.Output);
        Assert.Equal(PrivacyStatus.Unlisted, profileStore.LoadProfile("default")?.Defaults?.Privacy);
        Assert.Equal("ko", profileStore.LoadProfile("default")?.Defaults?.Language);
    }

    [Theory]
    [InlineData("auth", "status", "--dry-run")]
    [InlineData("auth", "list", "--dry-run")]
    [InlineData("defaults", "show", "--dry-run")]
    [InlineData("schema", "--dry-run")]
    public async Task ReadOnlyCommands_RejectDryRun(params string[] args)
    {
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync(args));
        Assert.Contains("--dry-run", error.ToString());
    }

    [Fact]
    public async Task AuthStatusAndList_JsonEmitsStructuredIdentityWithoutSecrets()
    {
        workspace.CreateClientSecret("GOCSPX-super-secret");
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetActiveProfile("default");
        profileStore.SetIdentity("default", new ProfileIdentity
        {
            AccountEmail = "safe@example.com",
            ChannelId = "UC123",
            ChannelTitle = "Test Channel",
            ChannelHandle = "@test",
        });
        profileStore.SetDefaults("default", new ProfileUploadDefaults { Privacy = PrivacyStatus.Unlisted });
        var header = System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes("""{"alg":"RS256"}"""));
        var payload = System.Buffers.Text.Base64Url.EncodeToString(System.Text.Encoding.UTF8.GetBytes("""{"email":"safe@example.com"}"""));
        await StoreSignInAsync("default", $"{YouTubeScopes.ForceSsl} {YouTubeScopes.OpenId} {YouTubeScopes.Email}", $"{header}.{payload}.secret-sig");

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "status", "--json"));
        Assert.Equal(string.Empty, console.Output);
        var statusRaw = output.ToString();
        Assert.DoesNotContain("GOCSPX-super-secret", statusRaw);
        Assert.DoesNotContain("secret-sig", statusRaw);
        Assert.DoesNotContain("ya29.secret-access", statusRaw);
        Assert.DoesNotContain("1//secret-refresh-token", statusRaw);

        using (var doc = System.Text.Json.JsonDocument.Parse(statusRaw))
        {
            var root = doc.RootElement;
            Assert.Equal("auth status", root.GetProperty("command").GetString());
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.Equal("default", root.GetProperty("profile").GetString());
            Assert.True(root.GetProperty("signedIn").GetBoolean());
            Assert.True(root.GetProperty("hasRefreshToken").GetBoolean());
            Assert.Equal("safe@example.com", root.GetProperty("identity").GetProperty("accountEmail").GetString());
            Assert.Equal("UC123", root.GetProperty("identity").GetProperty("channelId").GetString());
            Assert.Contains("youtube.force-ssl", root.GetProperty("grantedScopes").EnumerateArray().Select(e => e.GetString()));
            Assert.Contains("privacy", root.GetProperty("defaultsConfiguredFields").EnumerateArray().Select(e => e.GetString()));
        }

        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "list", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.Equal("auth list", root.GetProperty("command").GetString());
            Assert.Equal("default", root.GetProperty("activeProfile").GetString());
            var first = Assert.Single(root.GetProperty("profiles").EnumerateArray());
            Assert.Equal("default", first.GetProperty("name").GetString());
            Assert.True(first.GetProperty("isActive").GetBoolean());
            Assert.True(first.GetProperty("signedIn").GetBoolean());
        }
    }

    [Fact]
    public async Task AuthMutatingCommands_JsonCoversInitDryRunLoginSwitchLogoutAndRemove()
    {
        var download = workspace.WriteText(
            "downloaded_client.json",
            """{"installed":{"client_id":"111-first.apps.googleusercontent.com","client_secret":"GOCSPX-one","auth_uri":"https://accounts.google.com/o/oauth2/auth","token_uri":"https://oauth2.googleapis.com/token"}}""");

        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", download, "--no-input", "--dry-run", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.Equal("auth init", root.GetProperty("command").GetString());
            Assert.True(root.GetProperty("dryRun").GetBoolean());
            Assert.Equal("installed", root.GetProperty("change").GetString());
            Assert.True(root.GetProperty("downloadDeleted").GetBoolean());
            Assert.DoesNotContain("GOCSPX-one", output.ToString());
        }

        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "init", download, "--keep", "--no-input", "--json"));
        Assert.True(File.Exists(workspace.Paths.DefaultClientSecretPath));

        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "login", "--profile", "work", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.Equal("auth login", root.GetProperty("command").GetString());
            Assert.Equal("work", root.GetProperty("profile").GetString());
            Assert.True(root.GetProperty("usedBrowser").GetBoolean());
            Assert.True(root.GetProperty("isActive").GetBoolean());
        }

        await StoreSignInAsync("work");
        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "switch", "--profile", "work", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.Equal("auth switch", doc.RootElement.GetProperty("command").GetString());
            Assert.Equal("work", doc.RootElement.GetProperty("profile").GetString());
        }

        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "logout", "--profile", "work", "--dry-run", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.True(doc.RootElement.GetProperty("dryRun").GetBoolean());
            Assert.Equal("work", Assert.Single(doc.RootElement.GetProperty("profiles").EnumerateArray()).GetString());
        }

        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("auth", "remove", "--profile", "work", "--no-input", "--dry-run", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.Equal("auth remove", doc.RootElement.GetProperty("command").GetString());
            Assert.True(doc.RootElement.GetProperty("dryRun").GetBoolean());
            Assert.True(doc.RootElement.GetProperty("requiresForce").GetBoolean());
            Assert.True(doc.RootElement.GetProperty("hasSignIn").GetBoolean());
        }

        Assert.Equal(string.Empty, console.Output);
    }

    [Fact]
    public async Task DefaultsAndValidate_JsonEmitStructuredPayloadsAndValidationIssues()
    {
        new ProfileStore(workspace.Paths).SetActiveProfile("default");

        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "set", "--privacy", "unlisted", "--language", "ko", "--dry-run", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.True(doc.RootElement.GetProperty("dryRun").GetBoolean());
            Assert.Equal("unlisted", doc.RootElement.GetProperty("defaults").GetProperty("privacy").GetString());
            Assert.Equal("ko", doc.RootElement.GetProperty("defaults").GetProperty("language").GetString());
        }

        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "set", "--privacy", "unlisted", "--language", "ko", "--json"));
        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "show", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.True(doc.RootElement.GetProperty("hasDefaults").GetBoolean());
            Assert.Equal("unlisted", doc.RootElement.GetProperty("defaults").GetProperty("privacy").GetString());
        }

        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("defaults", "clear", "--privacy", "--dry-run", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.True(doc.RootElement.GetProperty("dryRun").GetBoolean());
            Assert.Equal("privacy", Assert.Single(doc.RootElement.GetProperty("clearedFields").EnumerateArray()).GetString());
            Assert.Equal("language", Assert.Single(doc.RootElement.GetProperty("remainingFields").EnumerateArray()).GetString());
        }

        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("validate", Path.Combine(TestData.RepositoryRoot, "samples", "video.json"), "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Empty(doc.RootElement.GetProperty("issues").EnumerateArray());
        }

        output.GetStringBuilder().Clear();
        workspace.WriteText("bad.json", """{ "title": "bad<title>" }""");
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("validate", "bad.json", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.False(doc.RootElement.GetProperty("ok").GetBoolean());
            var issues = doc.RootElement.GetProperty("issues").EnumerateArray().ToList();
            Assert.Contains(issues, issue => issue.GetProperty("severity").GetString() == "error" && issue.GetProperty("field").GetString() == "title");
            Assert.Contains(issues, issue => issue.GetProperty("severity").GetString() == "warning" && issue.GetProperty("field").GetString() == "video");
        }
    }

    [Fact]
    public async Task Upload_JsonCoversDryRunLiveExecutionAndStructuredErrors()
    {
        workspace.CreateVideo();

        // Dry-run emits structured plan, quota, and scopes on stdout with zero Spectre output.
        Assert.Equal(ExitCodes.Success, await RunAsync(
            "upload", "--video", "talk.mp4", "--meta", Path.Combine(TestData.RepositoryRoot, "samples", "video.json"),
            "--dry-run", "--no-input", "--json"));
        Assert.Equal(string.Empty, console.Output);
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.Equal("upload", root.GetProperty("command").GetString());
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.True(root.GetProperty("dryRun").GetBoolean());
            Assert.Equal(1, root.GetProperty("quota").GetProperty("videoInsertCalls").GetInt32());
            Assert.Equal(10000, root.GetProperty("quota").GetProperty("dailyLimit").GetInt32());
            Assert.NotEmpty(root.GetProperty("steps").EnumerateArray());
            Assert.Contains("youtube.force-ssl", root.GetProperty("authorization").GetProperty("requiredScopes").EnumerateArray().Select(e => e.GetString()));
        }

        // Missing --yes without prompts emits structured JSON error with exit code 2.
        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("upload", "--video", "talk.mp4", "--title", "Keynote", "--no-input", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.False(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal(ExitCodes.InvalidInput, doc.RootElement.GetProperty("exitCode").GetInt32());
            Assert.Contains("--yes", doc.RootElement.GetProperty("error").GetString());
        }

        // Live upload with --yes --json returns videoId, watchUrl, studioUrl.
        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--video", "talk.mp4", "--title", "Keynote", "--no-input", "--yes", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.False(root.GetProperty("dryRun").GetBoolean());
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("videoId").GetString()));
            Assert.StartsWith("https://youtu.be/", root.GetProperty("watchUrl").GetString());
            Assert.StartsWith("https://studio.youtube.com/video/", root.GetProperty("studioUrl").GetString());
        }

        // Parse error with --json emits structured JSON error envelope.
        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("upload", "--not-a-real-option", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.False(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal(ExitCodes.InvalidInput, doc.RootElement.GetProperty("exitCode").GetInt32());
        }

        // Authentication failure with --json emits exit code 3 JSON error envelope with secrets redacted.
        output.GetStringBuilder().Clear();
        connector.ConnectException = new AuthenticationRequiredException("Not signed in (ya29.leaked-token).");
        Assert.Equal(ExitCodes.AuthenticationError, await RunAsync("upload", "--video", "talk.mp4", "--title", "New", "--restart", "--no-input", "--yes", "--json"));
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.False(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal(ExitCodes.AuthenticationError, doc.RootElement.GetProperty("exitCode").GetInt32());
            Assert.DoesNotContain("ya29.leaked-token", doc.RootElement.GetProperty("error").GetString());
        }
    }

    private Task StoreSignInAsync(string profile = ProfileName.Default, string scope = YouTubeScopes.Upload, string? idToken = null) =>
        new ProtectedTokenDataStore(workspace.Paths.TokensDirectory).StoreAsync(ProfileName.Normalize(profile), new Google.Apis.Auth.OAuth2.Responses.TokenResponse
        {
            AccessToken = "ya29.secret-access",
            RefreshToken = "1//secret-refresh-token",
            IdToken = idToken,
            Scope = scope,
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
            GetEnvironmentVariable = name =>
                extraEnv.TryGetValue(name, out var value)
                    ? value
                    : name == AppInfo.HomeEnvironmentVariable ? workspace.Paths.Root : null,
            ConnectorFactory = (_, clientSecretPath, profile) =>
            {
                connector.LastClientSecretPath = clientSecretPath;
                connector.LastProfile = profile;
                return connector;
            },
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

        public bool LoggedIn { get; private set; }

        public int LoginCallCount { get; set; }

        public Func<IReadOnlyCollection<string>, bool, LoginResult>? LoginHandler { get; set; }

        public string? LastProfile { get; set; }

        public string? LastClientSecretPath { get; set; }

        public IReadOnlySet<string>? Scopes { get; private set; }

        public IReadOnlyCollection<string>? LoginRequiredScopes { get; private set; }

        public bool LoginForceSignIn { get; private set; }

        public LoginInteraction? Interaction { get; private set; }

        public Exception? ConnectException { get; set; }

        public AuthStatus? CustomStatus { get; set; }

        public LoginResult? CustomLoginResult { get; set; }

        public Task<AuthStatus> GetStatusAsync() => Task.FromResult(CustomStatus ?? new AuthStatus(
            LastProfile ?? ProfileName.Default,
            LastClientSecretPath ?? "client_secret.json",
            true,
            "123-abc.apps.googleusercontent.com",
            null,
            "tokens",
            false,
            new HashSet<string>(),
            false,
            null,
            null));

        public Task<LoginResult> LoginAsync(
            IReadOnlyCollection<string> requiredScopes,
            LoginInteraction interaction,
            bool forceSignIn,
            Action<string> warn,
            CancellationToken cancellationToken)
        {
            LoggedIn = true;
            LoginCallCount++;
            LoginRequiredScopes = requiredScopes;
            LoginForceSignIn = forceSignIn;
            Interaction = interaction;
            if (ConnectException is not null)
            {
                return Task.FromException<LoginResult>(ConnectException);
            }

            if (LoginHandler is not null)
            {
                return Task.FromResult(LoginHandler(requiredScopes, forceSignIn));
            }

            return Task.FromResult(CustomLoginResult ?? new LoginResult(
                requiredScopes.Concat(YouTubeScopes.Identity).ToHashSet(StringComparer.Ordinal),
                UsedBrowser: true,
                new ProfileIdentity
                {
                    AccountEmail = "user@example.com",
                    ChannelId = "UC123",
                    ChannelTitle = "Test Channel",
                    ChannelHandle = "@testchannel",
                }));
        }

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
        public string? LastInitialText { get; private set; }

        public Task<string?> EditAsync(string initialText, CancellationToken cancellationToken)
        {
            LastInitialText = initialText;
            onEdit?.Invoke();
            return Task.FromResult<string?>(text);
        }
    }

    private sealed class SequenceEditor(params string?[] responses) : IDescriptionEditor
    {
        private readonly Queue<string?> queue = new(responses);

        public Task<string?> EditAsync(string initialText, CancellationToken cancellationToken) =>
            Task.FromResult(queue.Count > 0 ? queue.Dequeue() : null);
    }
}
