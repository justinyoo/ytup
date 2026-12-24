using System.Text.Json;
using Spectre.Console;
using Spectre.Console.Testing;
using YouTubeUpload.Cli;
using YouTubeUpload.Cli.Interactive;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Playlists;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

public sealed class PlaylistCliTests : IDisposable
{
    private readonly TestWorkspace workspace = new();
    private readonly TestConsole console = CreateConsole();
    private readonly TestConsole errorConsole = CreateConsole();
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();
    private readonly TrackingConnector connector = new();
    private IDescriptionEditor descriptionEditor = new FixedEditor("Description from editor");

    public PlaylistCliTests()
    {
        var pl1 = new PlaylistDetails
        {
            PlaylistId = "PL11111111111111",
            ChannelId = "UCchannel123",
            ChannelTitle = "Test Channel",
            Title = "DotNet Deep Dives",
            Description = "All about .NET",
            PrivacyStatus = "public",
            DefaultLanguage = "en",
            ItemCount = 2,
            PublishedAt = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero),
            Localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal)
            {
                ["ko"] = new("ko", "닷넷 딥다이브", "닷넷 시리즈"),
            },
        };
        var pl2 = new PlaylistDetails
        {
            PlaylistId = "PL22222222222222",
            ChannelId = "UCchannel123",
            ChannelTitle = "Test Channel",
            Title = "Private Drafts",
            Description = null,
            PrivacyStatus = "private",
            DefaultLanguage = null,
            ItemCount = 0,
            PublishedAt = new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero),
        };
        connector.Client.MyPlaylists.AddRange([pl2, pl1]);
        connector.Client.PlaylistsById[pl1.PlaylistId] = pl1;
        connector.Client.PlaylistsById[pl2.PlaylistId] = pl2;
        connector.Client.AllPlaylistItems[pl1.PlaylistId] =
        [
            new() { ItemId = "item-1", PlaylistId = pl1.PlaylistId, VideoId = "dQw4w9WgXcQ", ZeroBasedPosition = 0, Title = "Episode 1", PrivacyStatus = "public" },
            new() { ItemId = "item-2", PlaylistId = pl1.PlaylistId, VideoId = "abcDEF123_-", ZeroBasedPosition = 1, Title = "Episode 2", PrivacyStatus = "unlisted" },
        ];
        connector.Client.ExistingPlaylistItems[pl1.PlaylistId] =
        [
            new ExistingPlaylistItem("item-1", pl1.PlaylistId, "dQw4w9WgXcQ"),
        ];
    }

    public void Dispose()
    {
        workspace.Dispose();
        console.Dispose();
        errorConsole.Dispose();
    }

    [Fact]
    public async Task PlaylistList_FiltersByPrivacyWithLimitAndUsesReadOnlyScope()
    {
        var exitCode = await RunAsync("playlist", "list", "--privacy", "public", "--limit", "1", "--no-input", "--json");

        Assert.Equal(ExitCodes.Success, exitCode);
        Assert.Equal(string.Empty, console.Output);
        var scopeCall = Assert.Single(connector.ConnectCalls);
        Assert.Equal([YouTubeScopes.ReadOnly], scopeCall);

        using var doc = JsonDocument.Parse(output.ToString());
        var root = doc.RootElement;
        Assert.Equal("playlist list", root.GetProperty("command").GetString());
        Assert.True(root.GetProperty("ok").GetBoolean());
        Assert.Equal("public", root.GetProperty("privacyFilter").GetString());
        Assert.Equal(1, root.GetProperty("totalCount").GetInt32());
        var item = Assert.Single(root.GetProperty("playlists").EnumerateArray());
        Assert.Equal("PL11111111111111", item.GetProperty("playlistId").GetString());
    }

    [Fact]
    public async Task PlaylistShow_IncludesItemsWithOneBasedPositionsAndRejectsLimitWithoutItems()
    {
        var badExit = await RunAsync("playlist", "show", "--playlist-id", "PL11111111111111", "--limit", "5", "--no-input", "--json");
        Assert.Equal(ExitCodes.InvalidInput, badExit);

        output.GetStringBuilder().Clear();
        var exitCode = await RunAsync(
            "playlist", "show",
            "--playlist-id", "https://studio.youtube.com/playlist/PL11111111111111/videos",
            "--items",
            "--limit", "1",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, exitCode);
        using var doc = JsonDocument.Parse(output.ToString());
        var root = doc.RootElement;
        Assert.Equal("playlist show", root.GetProperty("command").GetString());
        Assert.True(root.GetProperty("itemsIncluded").GetBoolean());
        var firstItem = Assert.Single(root.GetProperty("items").EnumerateArray());
        Assert.Equal(1, firstItem.GetProperty("position").GetInt32());
        Assert.Equal("dQw4w9WgXcQ", firstItem.GetProperty("videoId").GetString());
        Assert.Equal(2, root.GetProperty("quota").GetProperty("readUnits").GetInt32());
    }

    [Fact]
    public async Task PlaylistCreate_DryRunMakesNoNetworkOrDiskWritesAndLiveRequiresYes()
    {
        var dryExit = await RunAsync(
            "playlist", "create",
            "--title", "New Series",
            "--privacy", "unlisted",
            "--language", "en",
            "--localized-title", "ko=새 시리즈",
            "--dry-run",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, dryExit);
        Assert.Empty(connector.ConnectCalls);
        Assert.Empty(connector.Client.Calls);
        Assert.False(Directory.Exists(workspace.Paths.Root));
        using (var doc = JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.Equal("playlist create", root.GetProperty("command").GetString());
            Assert.True(root.GetProperty("dryRun").GetBoolean());
            Assert.Equal(50, root.GetProperty("quota").GetProperty("writeUnits").GetInt32());
        }

        // Without --yes and --no-input, refuses.
        output.GetStringBuilder().Clear();
        var refusedExit = await RunAsync("playlist", "create", "--title", "New Series", "--no-input", "--json");
        Assert.Equal(ExitCodes.InvalidInput, refusedExit);

        // Live create with --yes.
        output.GetStringBuilder().Clear();
        var liveExit = await RunAsync(
            "playlist", "create",
            "--title", "New Series",
            "--description", "Intro",
            "--privacy", "public",
            "--language", "en",
            "--localized-title", "ko=새 시리즈",
            "--yes",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, liveExit);
        Assert.Equal(["playlists.insert"], connector.Client.Calls);
        var scopeCall = Assert.Single(connector.ConnectCalls);
        Assert.Equal([YouTubeScopes.ForceSsl], scopeCall);
        using (var doc = JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.True(root.GetProperty("ok").GetBoolean());
            Assert.False(root.GetProperty("dryRun").GetBoolean());
            Assert.Equal("PLcreated1234567890", root.GetProperty("playlistId").GetString());
            Assert.Equal("https://www.youtube.com/playlist?list=PLcreated1234567890", root.GetProperty("url").GetString());
        }
    }

    [Fact]
    public async Task PlaylistUpdate_PreservesExistingLocalizationsDetectsChannelMismatchAndSupportsReadOnlyDryRun()
    {
        connector.Client.PlaylistsById["PL11111111111111"] = connector.Client.PlaylistsById["PL11111111111111"] with
        {
            ChannelId = "UCother999",
            ChannelTitle = "Other Channel",
        };

        var dryExit = await RunAsync(
            "playlist", "update",
            "--playlist-id", "PL11111111111111",
            "--title", "Renamed Series",
            "--dry-run",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, dryExit);
        Assert.Equal(["playlists.list(PL11111111111111)"], connector.Client.Calls);
        Assert.Equal([YouTubeScopes.ReadOnly], Assert.Single(connector.ConnectCalls));
        using (var doc = JsonDocument.Parse(output.ToString()))
        {
            var root = doc.RootElement;
            Assert.True(root.GetProperty("channelMismatch").GetBoolean());
            Assert.Equal(1, root.GetProperty("quota").GetProperty("readUnits").GetInt32());
            Assert.Equal(50, root.GetProperty("quota").GetProperty("writeUnits").GetInt32());
        }

        // Live update escalates to force-ssl and preserves description + defaultLanguage + localizations.
        output.GetStringBuilder().Clear();
        var liveExit = await RunAsync(
            "playlist", "update",
            "--playlist-id", "PL11111111111111",
            "--title", "Renamed Series",
            "--yes",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, liveExit);
        var payload = Assert.Single(connector.Client.PlaylistUpdates);
        Assert.Equal("Renamed Series", payload.Title);
        Assert.Equal("All about .NET", payload.Description);
        Assert.Equal("en", payload.DefaultLanguage);
        Assert.Null(payload.PrivacyStatus);
        var preservedKo = Assert.Single(payload.Localizations!);
        Assert.Equal("ko", preservedKo.Language);
        Assert.Equal("닷넷 딥다이브", preservedKo.Title);
    }

    [Fact]
    public async Task PlaylistAddRemoveMove_ExecuteAndReportJsonContracts()
    {
        // Add: dQw4w9WgXcQ is already in playlist (skipped), xyz98765432 is added at 1-based position 2 (-> 0-based 1).
        var addExit = await RunAsync(
            "playlist", "add",
            "--playlist-id", "PL11111111111111",
            "--video-id", "dQw4w9WgXcQ", "https://youtu.be/xyz98765432",
            "--position", "2",
            "--yes",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, addExit);
        var inserted = Assert.Single(connector.Client.PlaylistItemInserts);
        Assert.Equal(("PL11111111111111", "xyz98765432", 1), inserted);
        using (var doc = JsonDocument.Parse(output.ToString()))
        {
            Assert.Equal("playlist add", doc.RootElement.GetProperty("command").GetString());
            Assert.Equal(1, doc.RootElement.GetProperty("appliedStepCount").GetInt32());
        }

        // Remove by --item-id.
        output.GetStringBuilder().Clear();
        var removeExit = await RunAsync(
            "playlist", "remove",
            "--playlist-id", "PL11111111111111",
            "--item-id", "item-2",
            "--yes",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, removeExit);
        Assert.Equal(["item-2"], connector.Client.DeletedPlaylistItemIds);
        using (var doc = JsonDocument.Parse(output.ToString()))
        {
            Assert.Equal("playlist remove", doc.RootElement.GetProperty("command").GetString());
            Assert.Equal(1, doc.RootElement.GetProperty("appliedStepCount").GetInt32());
        }

        // Move item-2 to 1-based position 1 (-> 0-based 0).
        output.GetStringBuilder().Clear();
        var moveExit = await RunAsync(
            "playlist", "move",
            "--playlist-id", "PL11111111111111",
            "--video-id", "abcDEF123_-",
            "--position", "1",
            "--yes",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, moveExit);
        var moved = Assert.Single(connector.Client.PlaylistItemMoves);
        Assert.Equal(("item-2", "PL11111111111111", "abcDEF123_-", 0), moved);
        using (var doc = JsonDocument.Parse(output.ToString()))
        {
            Assert.Equal("playlist move", doc.RootElement.GetProperty("command").GetString());
            Assert.Equal(1, doc.RootElement.GetProperty("appliedStepCount").GetInt32());
        }
    }

    [Fact]
    public async Task PlaylistCreate_InteractiveGuidedFlowPromptsAndCreates()
    {
        // Title -> Write description? n -> Privacy (first=Private) -> Add localizations? n -> Confirm? y
        console.Input.PushTextWithEnter("Guided Playlist");
        console.Input.PushTextWithEnter("n");
        console.Input.PushKey(ConsoleKey.Enter);
        console.Input.PushTextWithEnter("n");
        console.Input.PushTextWithEnter("y");

        var exitCode = await RunAsync(interactive: true, "playlist", "create");

        Assert.Equal(ExitCodes.Success, exitCode);
        var inserted = Assert.Single(connector.Client.PlaylistInserts);
        Assert.Equal("Guided Playlist", inserted.Title);
        Assert.Equal("private", inserted.PrivacyStatus);
        Assert.Contains("PLcreated1234567890", console.Output);
    }

    [Fact]
    public async Task PlaylistUpdate_InteractiveFieldPickerUpdatesTitleAndPreservesLocalizations()
    {
        // MultiSelectionPrompt: Space selects Title (first choice), Enter confirms -> Enter new title -> Confirm y
        console.Input.PushKey(ConsoleKey.Spacebar);
        console.Input.PushKey(ConsoleKey.Enter);
        console.Input.PushTextWithEnter("Interactive Renamed");
        console.Input.PushTextWithEnter("y");

        var exitCode = await RunAsync(interactive: true, "playlist", "update", "--playlist-id", "PL11111111111111");

        Assert.Equal(ExitCodes.Success, exitCode);
        var payload = Assert.Single(connector.Client.PlaylistUpdates);
        Assert.Equal("Interactive Renamed", payload.Title);
        Assert.Equal("All about .NET", payload.Description);
        Assert.Single(payload.Localizations!);
    }

    [Fact]
    public async Task PlaylistListAndShow_RenderReadableTablesWithoutJson()
    {
        Assert.Equal(ExitCodes.Success, await RunAsync("playlist", "list", "--no-input"));
        Assert.Contains("DotNet Deep Dives", console.Output);
        Assert.Contains("Private Drafts", console.Output);

        Assert.Equal(ExitCodes.Success, await RunAsync("playlist", "show", "--playlist-id", "PL11111111111111", "--items", "--no-input"));
        Assert.Contains("Episode 1", console.Output);
        Assert.Contains("Episode 2", console.Output);
        Assert.Contains("item-1", console.Output);
    }

    [Fact]
    public async Task BareTokenHints_DoNotCollideBetweenPlaylistAndExistingCommands()
    {
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("playlist", "show", "PL11111111111111"));
        Assert.Contains("--playlist-id", error.ToString());

        error.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("playlist", "remove", "PL11111111111111"));
        Assert.Contains("--playlist-id", error.ToString());

        error.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("auth", "remove", "work"));
        Assert.Contains("--profile", error.ToString());

        error.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("update", "dQw4w9WgXcQ"));
        Assert.Contains("--video-id", error.ToString());
    }

    [Fact]
    public async Task PlaylistStepFailure_EmitsStructuredJsonErrorWithPlaylistIdAndStep()
    {
        connector.Client.FailOn = call => call.StartsWith("playlistItems.update", StringComparison.Ordinal)
            ? new YouTubeApiException("Manual sort required", "manualSortRequired", 400)
            : null;

        var exitCode = await RunAsync(
            "playlist", "move",
            "--playlist-id", "PL11111111111111",
            "--video-id", "abcDEF123_-",
            "--position", "1",
            "--yes",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Error, exitCode);
        using var doc = JsonDocument.Parse(output.ToString());
        var root = doc.RootElement;
        Assert.False(root.GetProperty("ok").GetBoolean());
        Assert.Equal("playlist move", root.GetProperty("command").GetString());
        Assert.Equal("PL11111111111111", root.GetProperty("playlistId").GetString());
        Assert.Contains("Move video abcDEF123_-", root.GetProperty("step").GetString());
    }

    [Fact]
    public async Task SchemaAndValidate_SupportPlaylistFlagAndSampleFixture()
    {
        var samplePath = Path.Combine(TestData.RepositoryRoot, "samples", "playlist.json");

        Assert.Equal(ExitCodes.Success, await RunAsync("schema", "--playlist"));
        using (var schemaDoc = JsonDocument.Parse(output.ToString()))
        {
            Assert.Equal("ytup playlist metadata", schemaDoc.RootElement.GetProperty("title").GetString());
            Assert.Equal(150, schemaDoc.RootElement.GetProperty("properties").GetProperty("title").GetProperty("maxLength").GetInt32());
        }

        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.Success, await RunAsync("validate", "--playlist", samplePath, "--json"));
        using (var valDoc = JsonDocument.Parse(output.ToString()))
        {
            Assert.Equal("validate", valDoc.RootElement.GetProperty("command").GetString());
            Assert.True(valDoc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Empty(valDoc.RootElement.GetProperty("issues").EnumerateArray());
        }

        var invalidMeta = workspace.WriteText("invalid-playlist.json", """{ "title": "Bad", "tags": ["unsupported"] }""");
        output.GetStringBuilder().Clear();
        Assert.Equal(ExitCodes.InvalidInput, await RunAsync("validate", "--playlist", invalidMeta, "--json"));
        using (var errDoc = JsonDocument.Parse(output.ToString()))
        {
            Assert.False(errDoc.RootElement.GetProperty("ok").GetBoolean());
            Assert.Contains("schema --playlist", errDoc.RootElement.GetProperty("issues")[0].GetProperty("message").GetString());
        }
    }

    [Fact]
    public async Task PlaylistCreateAndUpdate_AcceptMetaJsonWithCliOverridePrecedence()
    {
        var samplePath = Path.Combine(TestData.RepositoryRoot, "samples", "playlist.json");

        var createExit = await RunAsync(
            "playlist", "create",
            "--meta", samplePath,
            "--title", "CLI Override Title",
            "--privacy", "unlisted",
            "--dry-run",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, createExit);
        Assert.Empty(connector.ConnectCalls);
        using (var doc = JsonDocument.Parse(output.ToString()))
        {
            var meta = doc.RootElement.GetProperty("metadata");
            Assert.Equal("CLI Override Title", meta.GetProperty("title").GetString());
            Assert.Equal("unlisted", meta.GetProperty("privacy").GetString());
            Assert.True(meta.GetProperty("descriptionCharacters").GetInt32() > 0);
            var loc = Assert.Single(meta.GetProperty("localizations").EnumerateArray());
            Assert.Equal("ko", loc.GetProperty("language").GetString());
            Assert.Equal("샘플 재생목록", loc.GetProperty("title").GetString());
        }

        var updateMetaPath = workspace.WriteText("update-playlist.json", """
            {
              "title": "From JSON",
              "description": "",
              "localizations": {
                "ko": { "title": "JSON 제목", "description": "JSON 설명" }
              }
            }
            """);

        output.GetStringBuilder().Clear();
        var updateExit = await RunAsync(
            "playlist", "update",
            "--playlist-id", "PL11111111111111",
            "--meta", updateMetaPath,
            "--localized-title", "ko=CLI 병합 제목",
            "--yes",
            "--no-input",
            "--json");

        Assert.Equal(ExitCodes.Success, updateExit);
        var payload = Assert.Single(connector.Client.PlaylistUpdates);
        Assert.Equal("From JSON", payload.Title);
        Assert.Null(payload.Description);
        var koLoc = Assert.Single(payload.Localizations!);
        Assert.Equal("CLI 병합 제목", koLoc.Title);
        Assert.Equal("JSON 설명", koLoc.Description);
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
