using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Playlists;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Update;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

public sealed class PlaylistTests : IDisposable
{
    private readonly TestWorkspace workspace = new();
    private readonly PlaylistValidator validator;

    public PlaylistTests()
    {
        var guard = new InputFileGuard(workspace.Paths, workspace.Paths.DefaultClientSecretPath);
        validator = new PlaylistValidator(guard);
    }

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("PL1234567890abcd", "PL1234567890abcd")]
    [InlineData("https://www.youtube.com/playlist?list=PL1234567890abcd", "PL1234567890abcd")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL1234567890abcd&index=2", "PL1234567890abcd")]
    [InlineData("https://studio.youtube.com/playlist/PL1234567890abcd/videos", "PL1234567890abcd")]
    [InlineData("https://studio.youtube.com/playlist/PL1234567890abcd/edit", "PL1234567890abcd")]
    public void PlaylistReference_ParsesIdsAndUrlsIncludingStudio(string raw, string expected)
    {
        Assert.True(PlaylistReference.TryParse(raw, out var parsed));
        Assert.Equal(expected, parsed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("https://studio.youtube.com/video/dQw4w9WgXcQ/edit")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    public void PlaylistReference_RejectsInvalidValues(string raw)
    {
        Assert.False(PlaylistReference.TryParse(raw, out _));
    }

    [Fact]
    public void ValidateCreate_Enforces150CharTitleLimitAndInvalidCharsAndOptionalLocalizedDescription()
    {
        var exact150 = new string('a', MetadataLimits.PlaylistTitleMaxCharacters);
        var okResult = validator.ValidateCreate(new PlaylistCreateInput
        {
            Title = exact150,
            Language = "en",
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["ko"] = new() { Title = "한국어 재생목록" },
            },
        });

        Assert.False(okResult.HasErrors);
        Assert.NotNull(okResult.Request);
        Assert.Equal("private", okResult.Request!.PrivacyStatus);
        var koLoc = Assert.Single(okResult.Request.Localizations!);
        Assert.Equal("ko", koLoc.Language);
        Assert.Equal("한국어 재생목록", koLoc.Title);
        Assert.Equal(string.Empty, koLoc.Description);

        var badResult = validator.ValidateCreate(new PlaylistCreateInput
        {
            Title = new string('a', 151),
            Description = "Bad <tag>",
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["ja"] = new() { Title = "Line\u2028Separator" },
            },
        });

        Assert.True(badResult.HasErrors);
        Assert.Contains(badResult.Issues, issue => issue.Field == "title" && issue.Message.Contains("150"));
        Assert.Contains(badResult.Issues, issue => issue.Field == "description" && issue.Message.Contains("< or >"));
        Assert.Contains(badResult.Issues, issue => issue.Field == "language" && issue.Message.Contains("defaultLanguage"));
        Assert.Contains(badResult.Issues, issue => issue.Field == "localizations.ja.title" && issue.Message.Contains("U+2028"));
    }

    [Fact]
    public void ValidateCreate_ReadsDescriptionFileAndWarnsOver5000Utf8Bytes()
    {
        var koreanText = new string('가', 2000); // 2,000 chars (< 5,000), 6,000 UTF-8 bytes (> 5,000)
        var path = workspace.WriteText("desc.md", koreanText);

        var result = validator.ValidateCreate(new PlaylistCreateInput
        {
            Title = "Korean Series",
            DescriptionFile = path,
            Privacy = PrivacyStatus.Unlisted,
        });

        Assert.False(result.HasErrors);
        Assert.Equal(koreanText, result.Request!.Description);
        Assert.Equal("unlisted", result.Request.PrivacyStatus);
        Assert.Contains(result.Issues, issue => issue.Severity == IssueSeverity.Warning && issue.Field == "description");
    }

    [Fact]
    public void PlanUpdate_PreservesUntouchedDescriptionDefaultLanguageAndLocalizations()
    {
        var current = SamplePlaylist();
        var patch = new PlaylistUpdatePatch { Title = "New Title Only" };

        var result = PlaylistPlanner.PlanUpdate(current, patch);

        Assert.False(result.HasErrors);
        var plan = result.Plan!;
        Assert.False(plan.IsNoOp);
        var payload = plan.Payload!;
        Assert.Equal("New Title Only", payload.Title);
        Assert.Equal("Original description", payload.Description);
        Assert.Equal("en", payload.DefaultLanguage);
        Assert.Null(payload.PrivacyStatus); // Status part omitted when privacy unchanged.
        var preservedLoc = Assert.Single(payload.Localizations!);
        Assert.Equal("ko", preservedLoc.Language);
        Assert.Equal("기존 재생목록", preservedLoc.Title);
        Assert.Equal("기존 설명", preservedLoc.Description);
        Assert.Equal(50, plan.WriteQuotaUnits);
        Assert.Equal(1, plan.ReadQuotaUnits);
    }

    [Fact]
    public void PlanUpdate_ClearsAllLocalizationsAndAllowsClearingDefaultLanguage()
    {
        var current = SamplePlaylist();

        var blocked = PlaylistPlanner.PlanUpdate(current, new PlaylistUpdatePatch { ClearLanguage = true });
        Assert.True(blocked.HasErrors);
        Assert.Contains(blocked.Issues, issue => issue.Field == "language" && issue.Message.Contains("Remove all localizations"));

        var cleared = PlaylistPlanner.PlanUpdate(current, new PlaylistUpdatePatch
        {
            ClearLanguage = true,
            RemoveLocalizations = ["ko"],
        });

        Assert.False(cleared.HasErrors);
        var payload = cleared.Plan!.Payload!;
        Assert.Null(payload.DefaultLanguage);
        Assert.Null(payload.Localizations);
    }

    [Fact]
    public void PlanUpdate_DetectsNoOpWhenRequestedValuesMatchCurrent()
    {
        var current = SamplePlaylist();
        var result = PlaylistPlanner.PlanUpdate(current, new PlaylistUpdatePatch
        {
            Title = current.Title,
            Privacy = PrivacyStatus.Unlisted,
        });

        Assert.False(result.HasErrors);
        Assert.True(result.Plan!.IsNoOp);
        Assert.Equal(0, result.Plan.WriteQuotaUnits);
    }

    [Fact]
    public void PlanAddItems_SkipsDuplicatesByDefaultAndAssignsSequentialPositions()
    {
        var current = SamplePlaylist() with { ItemCount = 3 };
        var request = new PlaylistAddItemsRequest(["dQw4w9WgXcQ", "abcDEF123_-", "xyz98765432"], Position: 2, AllowDuplicates: false);
        var existing = new Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>(StringComparer.Ordinal)
        {
            ["dQw4w9WgXcQ"] = [new ExistingPlaylistItem("item-1", current.PlaylistId, "dQw4w9WgXcQ")],
            ["abcDEF123_-"] = [],
            ["xyz98765432"] = [],
        };

        var result = PlaylistPlanner.PlanAddItems(current, request, existing, itemListApiCalls: 3);

        Assert.False(result.HasErrors);
        var plan = result.Plan!;
        Assert.Equal(2, plan.Steps.Count);
        Assert.Equal("abcDEF123_-", plan.Steps[0].VideoId);
        Assert.Equal(2, plan.Steps[0].Position);
        Assert.Equal("xyz98765432", plan.Steps[1].VideoId);
        Assert.Equal(3, plan.Steps[1].Position);
        Assert.Equal(100, plan.WriteQuotaUnits);
        Assert.Equal(4, plan.ReadQuotaUnits);
        Assert.Contains(plan.Notes, note => note.Contains("already in this playlist"));
        Assert.Contains(plan.Notes, note => note.Contains("Manual in YouTube Studio"));
    }

    [Fact]
    public void PlanRemoveItems_ValidatesItemPlaylistOwnershipAndDeduplicatesTargets()
    {
        var current = SamplePlaylist();
        var wrongPlaylist = PlaylistPlanner.PlanRemoveItems(
            current,
            new PlaylistRemoveItemsRequest([], ["item-foreign"]),
            new Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>(StringComparer.Ordinal),
            [new PlaylistItemDetails { ItemId = "item-foreign", PlaylistId = "PLother9999999", VideoId = "dQw4w9WgXcQ" }],
            itemListApiCalls: 1);

        Assert.True(wrongPlaylist.HasErrors);
        Assert.Contains(wrongPlaylist.Issues, issue => issue.Message.Contains("belongs to playlist 'PLother9999999'"));

        var deduped = PlaylistPlanner.PlanRemoveItems(
            current,
            new PlaylistRemoveItemsRequest(["dQw4w9WgXcQ"], ["item-1"]),
            new Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>(StringComparer.Ordinal)
            {
                ["dQw4w9WgXcQ"] = [new ExistingPlaylistItem("item-1", current.PlaylistId, "dQw4w9WgXcQ")],
            },
            [new PlaylistItemDetails { ItemId = "item-1", PlaylistId = current.PlaylistId, VideoId = "dQw4w9WgXcQ", ZeroBasedPosition = 0 }],
            itemListApiCalls: 2);

        Assert.False(deduped.HasErrors);
        Assert.Single(deduped.Plan!.Steps);
        Assert.Equal("item-1", deduped.Plan.Steps[0].PlaylistItemId);
    }

    [Fact]
    public void PlanMoveItem_HandlesAmbiguousDuplicatesOutOfBoundsAndNoOp()
    {
        var current = SamplePlaylist() with { ItemCount = 3 };
        IReadOnlyList<PlaylistItemDetails> items =
        [
            new() { ItemId = "item-a", PlaylistId = current.PlaylistId, VideoId = "dQw4w9WgXcQ", ZeroBasedPosition = 0, Title = "First" },
            new() { ItemId = "item-b", PlaylistId = current.PlaylistId, VideoId = "abcDEF123_-", ZeroBasedPosition = 1, Title = "Second" },
            new() { ItemId = "item-c", PlaylistId = current.PlaylistId, VideoId = "dQw4w9WgXcQ", ZeroBasedPosition = 2, Title = "First Again" },
        ];

        var ambiguous = PlaylistPlanner.PlanMoveItem(current, new PlaylistMoveItemRequest("dQw4w9WgXcQ", null, 1), items, 1);
        Assert.True(ambiguous.HasErrors);
        Assert.Contains(ambiguous.Issues, issue => issue.Message.Contains("--item-id") && issue.Message.Contains("item-a") && issue.Message.Contains("item-c"));

        var outOfRange = PlaylistPlanner.PlanMoveItem(current, new PlaylistMoveItemRequest("abcDEF123_-", null, 4), items, 1);
        Assert.True(outOfRange.HasErrors);
        Assert.Contains(outOfRange.Issues, issue => issue.Field == "--position" && issue.Message.Contains("out of range"));

        var noOp = PlaylistPlanner.PlanMoveItem(current, new PlaylistMoveItemRequest("abcDEF123_-", null, 2), items, 1);
        Assert.False(noOp.HasErrors);
        Assert.True(noOp.Plan!.IsNoOp);

        var validByItemId = PlaylistPlanner.PlanMoveItem(current, new PlaylistMoveItemRequest(null, "item-c", 1), items, 1);
        Assert.False(validByItemId.HasErrors);
        var step = Assert.Single(validByItemId.Plan!.Steps);
        Assert.Equal("item-c", step.PlaylistItemId);
        Assert.Equal(1, step.Position);
    }

    [Fact]
    public async Task Orchestrator_ConvertsOneBasedPositionsToZeroBasedAndWrapsFailures()
    {
        var client = new FakeYouTubeClient();
        var observer = new RecordingPlaylistObserver();
        var orchestrator = new PlaylistOrchestrator(client, observer);
        var current = SamplePlaylist();

        var addPlan = PlaylistPlanner.PlanAddItems(
            current,
            new PlaylistAddItemsRequest(["dQw4w9WgXcQ", "abcDEF123_-"], Position: 1, AllowDuplicates: true),
            null,
            0).Plan!;

        var addResult = await orchestrator.ExecuteItemsAsync(addPlan, TestContext.Current.CancellationToken);
        Assert.Equal(2, addResult.AppliedStepCount);
        Assert.Equal([(current.PlaylistId, "dQw4w9WgXcQ", 0), (current.PlaylistId, "abcDEF123_-", 1)], client.PlaylistItemInserts);

        client.FailOn = call => call.StartsWith("playlistItems.update", StringComparison.Ordinal)
            ? new YouTubeApiException("manual sort required", "manualSortRequired", 400)
            : null;

        var movePlan = PlaylistPlanner.PlanMoveItem(
            current,
            new PlaylistMoveItemRequest("dQw4w9WgXcQ", null, 2),
            [
                new PlaylistItemDetails { ItemId = "item-1", PlaylistId = current.PlaylistId, VideoId = "dQw4w9WgXcQ", ZeroBasedPosition = 0 },
                new PlaylistItemDetails { ItemId = "item-2", PlaylistId = current.PlaylistId, VideoId = "abcDEF123_-", ZeroBasedPosition = 1 },
            ],
            1).Plan!;

        var ex = await Assert.ThrowsAsync<PlaylistStepFailedException>(() =>
            orchestrator.ExecuteItemsAsync(movePlan, TestContext.Current.CancellationToken));
        Assert.Equal(current.PlaylistId, ex.PlaylistId);
        Assert.Equal(PlaylistStepKind.MoveItem, ex.Step.Kind);
    }

    [Fact]
    public void MetadataLoader_LoadsPlaylistMetadataResolvesRelativePathsAndRejectsUnknownOrDuplicateKeys()
    {
        var guard = new InputFileGuard(workspace.Paths, workspace.Paths.DefaultClientSecretPath);
        workspace.WriteText("sub/desc.md", "English playlist desc");
        workspace.WriteText("sub/desc-ko.md", "한국어 재생목록 설명");
        var metaPath = workspace.WriteText("sub/playlist.json", """
            {
              // JSONC comment supported
              "title": "My Series",
              "descriptionFile": "desc.md",
              "privacy": "unlisted",
              "language": "en",
              "localizations": {
                "ko": { "title": "내 시리즈", "descriptionFile": "desc-ko.md", },
              },
            }
            """);

        var loaded = MetadataLoader.LoadPlaylist(metaPath, guard);
        Assert.True(loaded.Succeeded);
        Assert.Equal(Path.GetFullPath(workspace.PathOf("sub/desc.md")), loaded.Metadata!.DescriptionFile);
        Assert.Equal(Path.GetFullPath(workspace.PathOf("sub/desc-ko.md")), loaded.Metadata.Localizations!["ko"].DescriptionFile);

        var fileValidation = validator.ValidateMetadataFile(loaded.Metadata);
        Assert.False(fileValidation.HasErrors);

        var badUnknown = workspace.WriteText("bad-unknown.json", """{ "title": "X", "tags": ["nope"] }""");
        var unknownLoaded = MetadataLoader.LoadPlaylist(badUnknown, guard);
        Assert.False(unknownLoaded.Succeeded);
        Assert.Contains(unknownLoaded.Issues, issue => issue.Message.Contains("schema --playlist"));

        var badDup = workspace.WriteText("bad-dup.json", """{ "localizations": { "ko": { "title": "A" }, "KO": { "title": "B" } } }""");
        var dupLoaded = MetadataLoader.LoadPlaylist(badDup, guard);
        Assert.False(dupLoaded.Succeeded);
        Assert.Contains(dupLoaded.Issues, issue => issue.Message.Contains("Duplicate localization language"));
    }

    [Fact]
    public void ValidateMetadataFile_WarnsOnMissingTitleAndLanguageForLocalizations()
    {
        var result = validator.ValidateMetadataFile(new PlaylistMetadata
        {
            Localizations = new Dictionary<string, PlaylistLocalizationMetadata>
            {
                ["ko"] = new() { Title = "한국어" },
            },
        });

        Assert.False(result.HasErrors);
        Assert.Contains(result.Issues, issue => issue.Severity == IssueSeverity.Warning && issue.Field == "title");
        Assert.Contains(result.Issues, issue => issue.Severity == IssueSeverity.Warning && issue.Field == "language");
    }

    [Fact]
    public void ValidateUpdate_MergesCliOverJsonAndClearsEmptyJsonFields()
    {
        var koFile = workspace.WriteText("ko.md", "파일 한국어 설명");
        var fromFile = new PlaylistMetadata
        {
            Title = "File Title",
            Description = string.Empty,
            Privacy = PrivacyStatus.Public,
            Language = "en",
            Localizations = new Dictionary<string, PlaylistLocalizationMetadata>
            {
                ["ko"] = new() { Title = "파일 제목", DescriptionFile = koFile },
            },
        };

        var result = validator.ValidateUpdate(new PlaylistUpdateInput
        {
            FromFile = fromFile,
            Title = "CLI Title",
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["ko"] = new() { Title = "CLI 제목" },
            },
        });

        Assert.False(result.HasErrors);
        var patch = result.Patch!;
        Assert.Equal("CLI Title", patch.Title);
        Assert.True(patch.ClearDescription);
        Assert.Equal(PrivacyStatus.Public, patch.Privacy);
        Assert.Equal("en", patch.Language);
        var koPatch = Assert.Single(patch.Localizations);
        Assert.Equal("ko", koPatch.Language);
        Assert.Equal("CLI 제목", koPatch.Title);
        Assert.Equal("파일 한국어 설명", koPatch.Description);
    }

    private static PlaylistDetails SamplePlaylist() => new()
    {
        PlaylistId = "PL1234567890abcd",
        ChannelId = "UCchannel123",
        ChannelTitle = "Test Channel",
        Title = "Original Playlist",
        Description = "Original description",
        PrivacyStatus = "unlisted",
        DefaultLanguage = "en",
        ItemCount = 2,
        Localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal)
        {
            ["en"] = new("en", "Original Playlist", "Original description"),
            ["ko"] = new("ko", "기존 재생목록", "기존 설명"),
        },
    };
}
