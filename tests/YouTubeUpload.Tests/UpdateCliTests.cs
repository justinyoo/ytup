using Spectre.Console;
using Spectre.Console.Testing;
using YouTubeUpload.Cli;
using YouTubeUpload.Cli.Interactive;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

public sealed class UpdateCliTests : IDisposable
{
    private readonly TestWorkspace workspace = new();
    private readonly TestConsole console = CreateConsole();
    private readonly TestConsole errorConsole = CreateConsole();
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();
    private readonly TrackingConnector connector = new();
    private IDescriptionEditor descriptionEditor = new FixedEditor("Edited in editor");

    public void Dispose()
    {
        workspace.Dispose();
        console.Dispose();
        errorConsole.Dispose();
    }

    [Fact]
    public async Task Update_ByVideoIdAndStudioUrlAppliesMinimalChangesAndIgnoresProfileDefaults()
    {
        // Configure profile defaults that must NEVER overwrite existing video metadata during update.
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetDefaults("default", new ProfileUploadDefaults
        {
            Description = "Default footer that must not apply",
            Tags = ["default-tag"],
            Category = "10",
            Language = "ja",
            Privacy = PrivacyStatus.Public,
        });

        var exitCode = await RunAsync(
            "update",
            "--video-id", "https://studio.youtube.com/video/dQw4w9WgXcQ/edit",
            "--title", "Fixed Title",
            "--yes",
            "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal(["videos.list(dQw4w9WgXcQ)", "videos.update(snippet)"], connector.Client.Calls);
        var payload = Assert.Single(connector.Client.VideoUpdates);
        Assert.Equal("Fixed Title", payload.Snippet!.Title);
        Assert.Equal("Original description", payload.Snippet.Description);
        Assert.Equal(["original", "tag"], payload.Snippet.Tags);
        Assert.Equal("28", payload.Snippet.CategoryId);
        Assert.Equal("en", payload.Snippet.DefaultLanguage);
        Assert.Null(payload.Status);
        Assert.Null(payload.Localizations);
        Assert.Contains("Original Title", console.Output);
        Assert.Contains("Fixed Title", console.Output);
        Assert.Contains("https://youtu.be/dQw4w9WgXcQ", console.Output);
    }

    [Fact]
    public async Task Update_DryRunUsesReadOnlyScopeOnlyAndWritesNothing()
    {
        var exitCode = await RunAsync(
            "update",
            "--video-id", "dQw4w9WgXcQ",
            "--title", "Preview Only",
            "--dry-run",
            "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal(["videos.list(dQw4w9WgXcQ)"], connector.Client.Calls);
        var readCall = Assert.Single(connector.ConnectCalls);
        Assert.Equal([YouTubeScopes.ReadOnly], readCall);
        Assert.Contains("Dry run", console.Output);
        Assert.Contains("Preview Only", console.Output);
    }

    [Fact]
    public async Task Update_ThumbnailOnlyUsesReadOnlyThenUploadWithoutForceSsl()
    {
        workspace.CreatePng("new-thumb.png");

        var exitCode = await RunAsync(
            "update",
            "--video-id", "dQw4w9WgXcQ",
            "--thumbnail", "new-thumb.png",
            "--yes",
            "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal(["videos.list(dQw4w9WgXcQ)", "thumbnails.set(image/png)"], connector.Client.Calls);
        Assert.Equal(2, connector.ConnectCalls.Count);
        Assert.Equal([YouTubeScopes.ReadOnly], connector.ConnectCalls[0]);
        Assert.Equal([YouTubeScopes.Upload], connector.ConnectCalls[1]);
        Assert.DoesNotContain(connector.ConnectCalls, scopes => scopes.Contains(YouTubeScopes.ForceSsl));
    }

    [Fact]
    public async Task Update_RefusesWithoutYesWhenNoInputIsSet()
    {
        var exitCode = await RunAsync(
            "update",
            "--video-id", "dQw4w9WgXcQ",
            "--title", "New Title",
            "--no-input");

        Assert.Equal(ExitCodes.InvalidInput, exitCode);
        Assert.Contains("--yes", errorConsole.Output);
        Assert.Equal(["videos.list(dQw4w9WgXcQ)"], connector.Client.Calls);
    }

    [Fact]
    public async Task Update_ResolvesVideoIdFromLocalFileAndSkipsUnchangedMetaThumbnailAndCaptions()
    {
        var videoPath = workspace.CreateVideo("demo.mp4");
        var thumbPath = workspace.CreatePng("thumb.png");
        workspace.CreateCaption("ko.srt");
        workspace.WriteText("video.json", """
            {
              "video": "demo.mp4",
              "title": "Initial Title",
              "description": "Initial description",
              "tags": ["ytup"],
              "category": "28",
              "language": "en",
              "thumbnail": "thumb.png",
              "captions": [{ "lang": "ko", "file": "ko.srt" }],
              "playlist": "PLexisting123456",
              "publish": { "privacy": "unlisted" }
            }
            """);

        connector.Client.NextVideoId = "abcDEF123_-";
        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--meta", "video.json", "--yes", "--no-input"));

        // Match YouTube's state to what was uploaded.
        connector.Client.CurrentVideo = new VideoDetails
        {
            VideoId = "abcDEF123_-",
            ChannelId = "UCchannel123",
            ChannelTitle = "Test Channel",
            Snippet = new VideoSnippetSettings
            {
                Title = "Initial Title",
                Description = "Initial description",
                Tags = ["ytup"],
                CategoryId = "28",
                DefaultLanguage = "en",
                DefaultAudioLanguage = "en",
            },
            Status = new VideoStatusSettings { PrivacyStatus = "unlisted" },
            Localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal),
        };
        connector.Client.ExistingPlaylistItems["PLexisting123456"] =
        [
            new ExistingPlaylistItem("item-1", "PLexisting123456", "abcDEF123_-"),
        ];

        // Edit only the title in video.json.
        workspace.WriteText("video.json", """
            {
              "video": "demo.mp4",
              "title": "Revised Title",
              "description": "Initial description",
              "tags": ["ytup"],
              "category": "28",
              "language": "en",
              "thumbnail": "thumb.png",
              "captions": [{ "lang": "ko", "file": "ko.srt" }],
              "playlist": "PLexisting123456",
              "publish": { "privacy": "unlisted" }
            }
            """);

        // Re-running upload warns about the changed title and suggests ytup update.
        connector.Client.Calls.Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--meta", "video.json", "--yes", "--no-input"));
        Assert.Empty(connector.Client.Calls);
        Assert.Contains("warning:", console.Output);
        Assert.Contains("title", console.Output);
        Assert.Contains("ytup update --video-id abcDEF123_- --meta video.json", console.Output);

        // Now run ytup update --meta video.json (resolves video ID from video.json's video file, skips unchanged thumb/caption/playlist).
        console.Clear();
        connector.Client.Calls.Clear();
        connector.ConnectCalls.Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("update", "--meta", "video.json", "--yes", "--no-input"));
        Assert.Equal(
            ["videos.list(abcDEF123_-)", "playlistItems.list(PLexisting123456)", "videos.update(snippet)"],
            connector.Client.Calls);
        Assert.Contains("Thumbnail matches", console.Output);
        Assert.Contains("Caption 'ko' matches", console.Output);
        Assert.Contains("already in playlist 'PLexisting123456'", console.Output);

        // After update syncs UploadState, re-running upload emits NO warning.
        var outputOffset = console.Output.Length;
        connector.Client.Calls.Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("upload", "--meta", "video.json", "--yes", "--no-input"));
        var finalOutput = console.Output[outputOffset..];
        Assert.Contains("Nothing to do", finalOutput);
        Assert.DoesNotContain("warning:", finalOutput);
        Assert.True(File.Exists(videoPath));
        Assert.True(File.Exists(thumbPath));
    }

    [Fact]
    public async Task Update_HelpRendersOptionsInTaskOrder()
    {
        Assert.Equal(ExitCodes.Success, await RunAsync("update", "--help"));
        var help = output.ToString();
        Assert.Contains("--video-id", help);
        Assert.Contains("--clear-description", help);
        Assert.Contains("--remove-localization", help);
        Assert.Contains("--force-thumbnail", help);
        Assert.Contains("--remove-playlist", help);
    }

    [Fact]
    public async Task Update_ByVideoIdIgnoresMissingVideoFieldInReusedMetaFile()
    {
        workspace.WriteText("reused.json", """
            {
              "video": "deleted-local-file.mp4",
              "title": "Updated Without Local Video"
            }
            """);

        var exitCode = await RunAsync("update", "--video-id", "dQw4w9WgXcQ", "--meta", "reused.json", "--yes", "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal("Updated Without Local Video", Assert.Single(connector.Client.VideoUpdates).Snippet!.Title);
    }

    [Fact]
    public async Task Update_SupportsCaptionsReplaceAndPlaylistAddRemoveAndClearFlagsAndRemoveLocalization()
    {
        workspace.CreateCaption("ko.srt");
        workspace.CreateCaption("en.srt");
        connector.Client.ExistingCaptions.Add(new ExistingCaptionTrack("cap-ko-1", "ko", null, "standard", false));
        connector.Client.ExistingPlaylistItems["PLadd1234567890"] = [];
        connector.Client.ExistingPlaylistItems["PLdel1234567890"] =
        [
            new ExistingPlaylistItem("pli-999", "PLdel1234567890", "dQw4w9WgXcQ"),
        ];

        var exitCode = await RunAsync(
            "update",
            "--video-id", "dQw4w9WgXcQ",
            "--clear-description",
            "--clear-tags",
            "--remove-localization", "ko",
            "--caption", "ko=ko.srt", "en=en.srt",
            "--playlist", "PLadd1234567890",
            "--remove-playlist", "PLdel1234567890",
            "--yes",
            "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal(
            [
                "videos.list(dQw4w9WgXcQ)",
                "captions.list(dQw4w9WgXcQ)",
                "playlistItems.list(PLadd1234567890)",
                "playlistItems.list(PLdel1234567890)",
                "videos.update(snippet,localizations)",
                "captions.update(cap-ko-1)",
                "captions.insert(en)",
                "playlistItems.insert(PLadd1234567890)",
                "playlistItems.delete(pli-999)",
            ],
            connector.Client.Calls);

        var payload = Assert.Single(connector.Client.VideoUpdates);
        Assert.Null(payload.Snippet!.Description);
        Assert.Empty(payload.Snippet.Tags);
        var locReset = Assert.Single(payload.Localizations!);
        Assert.Equal("en", locReset.Language);
    }

    [Fact]
    public async Task Update_InteractiveModeSelectsFieldsWithCurrentValuesAsDefaults()
    {
        // MultiSelectionPrompt: Space selects first item ("Title"), Enter confirms selection.
        console.Input.PushKey(ConsoleKey.Spacebar);
        console.Input.PushKey(ConsoleKey.Enter);
        // TextPrompt for Title (default is "Original Title"): type new title + Enter.
        console.Input.PushTextWithEnter("Interactive Updated Title");
        // Confirmation prompt [y/N]: confirm with y.
        console.Input.PushTextWithEnter("y");

        var exitCode = await RunAsync(interactive: true, "update", "--video-id", "dQw4w9WgXcQ");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Contains("Current video metadata", console.Output);
        Assert.Equal("Interactive Updated Title", Assert.Single(connector.Client.VideoUpdates).Snippet!.Title);
    }

    [Fact]
    public async Task Update_WarnsOnChannelMismatchAndPointsBareTokenToVideoId()
    {
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("update", "dQw4w9WgXcQ", "--no-input"));
        Assert.Contains("--video-id <id>", error.ToString());

        connector.CustomStatus = new AuthStatus(
            ProfileName.Default,
            "client_secret.json",
            true,
            "123-abc.apps.googleusercontent.com",
            null,
            "tokens",
            true,
            new HashSet<string> { YouTubeScopes.ForceSsl },
            true,
            null,
            null,
            new ProfileIdentity { ChannelId = "UCdifferent", ChannelTitle = "My Other Channel" });

        var exitCode = await RunAsync("update", "--video-id", "dQw4w9WgXcQ", "--title", "Changed", "--dry-run", "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Contains("belongs to channel 'Test Channel'", console.Output);
    }

    [Fact]
    public async Task Update_ErrorsWhenLocalVideoHasNoSavedUploadInProfile()
    {
        workspace.CreateVideo("never-uploaded.mp4");

        var exitCode = await RunAsync("update", "--video", "never-uploaded.mp4", "--title", "New", "--yes", "--no-input");

        Assert.Equal(ExitCodes.InvalidInput, exitCode);
        Assert.Contains("No completed upload was found", errorConsole.Output);
        Assert.Empty(connector.Client.Calls);
    }

    [Fact]
    public async Task Upload_RerunWithLegacyStateWithoutAppliedMetadataDoesNotWarn()
    {
        var videoPath = workspace.CreateVideo("legacy.mp4");
        var snapshot = workspace.Guard.Inspect(videoPath, InputFileKind.Video);
        var stateStore = new ProtectedUploadStateStore(workspace.Paths, ProfileName.Default);
        stateStore.Save(UploadState.KeyFor(snapshot, ProfileName.Default), new UploadState
        {
            VideoPath = snapshot.DisplayPath,
            VideoFingerprint = snapshot.Fingerprint,
            VideoId = "dQw4w9WgXcQ",
            AppliedPrivacy = PrivacyStatus.Private,
            AppliedMetadata = null,
        });

        var exitCode = await RunAsync("upload", "--video", "legacy.mp4", "--title", "Different Title", "--yes", "--no-input");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Contains("Nothing to do", console.Output);
        Assert.DoesNotContain("warning:", console.Output);
    }

    [Fact]
    public async Task Update_JsonCoversDryRunDiffLiveExecutionNoOpAndErrors()
    {
        // Dry-run diff JSON.
        var exitCode = await RunAsync("update", "--video-id", "dQw4w9WgXcQ", "--title", "Updated JSON Title", "--dry-run", "--no-input", "--json");
        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal(string.Empty, console.Output);
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.Equal("update", root.GetProperty("command").GetString());
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.True(root.GetProperty("dryRun").GetBoolean());
            Assert.False(root.GetProperty("isNoOp").GetBoolean());
            Assert.Equal("dQw4w9WgXcQ", root.GetProperty("videoId").GetString());
            var change = Assert.Single(root.GetProperty("changes").EnumerateArray());
            Assert.Equal("Title", change.GetProperty("field").GetString());
            Assert.Equal("Updated JSON Title", change.GetProperty("new").GetString());
            Assert.Equal(50, root.GetProperty("quota").GetProperty("writeUnits").GetInt32());
            Assert.Equal(1, root.GetProperty("quota").GetProperty("readUnits").GetInt32());
        }

        // Live update JSON.
        output.GetStringBuilder().Clear();
        exitCode = await RunAsync("update", "--video-id", "dQw4w9WgXcQ", "--title", "Updated JSON Title", "--yes", "--no-input", "--json");
        Assert.Equal(ExitCodes.Success, exitCode);
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.False(root.GetProperty("dryRun").GetBoolean());
            Assert.Equal(1, root.GetProperty("appliedStepCount").GetInt32());
            Assert.Equal("https://youtu.be/dQw4w9WgXcQ", root.GetProperty("watchUrl").GetString());
        }

        // No-op JSON when requested title already matches current video.
        output.GetStringBuilder().Clear();
        exitCode = await RunAsync("update", "--video-id", "dQw4w9WgXcQ", "--title", "Updated JSON Title", "--dry-run", "--no-input", "--json");
        Assert.Equal(ExitCodes.Success, exitCode);
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.True(doc.RootElement.GetProperty("isNoOp").GetBoolean());
        }

        // Invalid video ID emits structured JSON error with exit code 2.
        output.GetStringBuilder().Clear();
        exitCode = await RunAsync("update", "--video-id", "not-a-valid-id", "--title", "X", "--no-input", "--json");
        Assert.Equal(ExitCodes.InvalidInput, exitCode);
        using (var doc = System.Text.Json.JsonDocument.Parse(output.ToString()))
        {
            Assert.False(doc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Equal(ExitCodes.InvalidInput, doc.RootElement.GetProperty("exitCode").GetInt32());
        }
    }

    private Task<int> RunAsync(params string[] args) => RunAsync(interactive: false, args);

    private Task<int> RunAsync(bool interactive, params string[] args)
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
            ConnectorFactory = (_, _, _) => connector,
            DescriptionEditor = descriptionEditor,
            DownloadsDirectory = workspace.PathOf("Downloads"),
        };

        return CliApplication.RunAsync(args, environment, TestContext.Current.CancellationToken);
    }

    private static TestConsole CreateConsole()
    {
        var c = new TestConsole();
        c.Profile.Capabilities.Interactive = true;
        c.Profile.Width = 200;
        return c;
    }

    private sealed class TrackingConnector : IYouTubeConnector
    {
        public FakeYouTubeClient Client { get; } = new();

        public List<IReadOnlySet<string>> ConnectCalls { get; } = [];

        public AuthStatus? CustomStatus { get; set; }

        public Task<AuthStatus> GetStatusAsync() => Task.FromResult(CustomStatus ?? new AuthStatus(
            ProfileName.Default,
            "client_secret.json",
            true,
            "123-abc.apps.googleusercontent.com",
            null,
            "tokens",
            true,
            new HashSet<string> { YouTubeScopes.ReadOnly, YouTubeScopes.Upload },
            true,
            null,
            null,
            new ProfileIdentity { AccountEmail = "user@example.com", ChannelId = "UCchannel123", ChannelTitle = "Test Channel" }));

        public Task<LoginResult> LoginAsync(
            IReadOnlyCollection<string> requiredScopes,
            LoginInteraction interaction,
            bool forceSignIn,
            Action<string> warn,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IYouTubeClient> ConnectAsync(IReadOnlySet<string> scopes, LoginInteraction? interaction, CancellationToken cancellationToken)
        {
            ConnectCalls.Add(scopes);
            return Task.FromResult<IYouTubeClient>(Client);
        }
    }

    private sealed class FixedEditor(string text) : IDescriptionEditor
    {
        public Task<string?> EditAsync(string initialText, CancellationToken cancellationToken) => Task.FromResult<string?>(text);
    }
}
