using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Update;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

public sealed class UpdateTests : IDisposable
{
    private readonly TestWorkspace workspace = new();
    private readonly FakeTimeProvider clock = TestData.Clock();
    private readonly FakeYouTubeClient client = new();
    private readonly InMemoryStateStore stateStore = new();
    private readonly RecordingUpdateObserver observer = new();

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("  abc_DEF-123  ", "abc_DEF-123")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?t=42", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PL1234567890", "dQw4w9WgXcQ")]
    [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/shorts/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ?feature=share", "dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/embed/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
    [InlineData("https://studio.youtube.com/video/dQw4w9WgXcQ/edit", "dQw4w9WgXcQ")]
    [InlineData("https://studio.youtube.com/video/dQw4w9WgXcQ/translations", "dQw4w9WgXcQ")]
    public void VideoReference_ParsesValidIdsAndUrls(string input, string expected)
    {
        Assert.True(VideoReference.TryParse(input, out var videoId));
        Assert.Equal(expected, videoId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short")]
    [InlineData("way-too-long-video-id")]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?list=PL1234567890")]
    [InlineData("https://studio.youtube.com/channel/UC123")]
    public void VideoReference_RejectsInvalidValues(string input)
    {
        Assert.False(VideoReference.TryParse(input, out _));
    }

    [Fact]
    public void Validator_HandlesClearFlagsJsonEmptyAndConflicts()
    {
        var validator = new UpdateValidator(workspace.Guard, clock);

        // JSON empty string / empty array trigger explicit clear on update.
        var fromJson = validator.Validate(new UpdateInput
        {
            FromFile = new VideoMetadata { Description = "", Tags = [] },
        });
        Assert.False(fromJson.HasErrors);
        Assert.True(fromJson.Patch!.ClearDescription);
        Assert.True(fromJson.Patch.ClearTags);

        // Combining --clear-description with --description is rejected.
        var descConflict = validator.Validate(new UpdateInput
        {
            FromOptions = new VideoMetadata { Description = "Hello" },
            ClearDescription = true,
        });
        Assert.True(descConflict.HasErrors);
        Assert.Contains(descConflict.Issues, i => i.Field == "description");

        // CLI empty --description asks user to use --clear-description.
        var emptyCliDesc = validator.Validate(new UpdateInput
        {
            FromOptions = new VideoMetadata { Description = "" },
        });
        Assert.True(emptyCliDesc.HasErrors);
        Assert.Contains(emptyCliDesc.Issues, i => i.Message.Contains("--clear-description"));

        // Same language in localizations and --remove-localization is rejected.
        var locConflict = validator.Validate(new UpdateInput
        {
            FromOptions = new VideoMetadata
            {
                Localizations = new Dictionary<string, LocalizationMetadata>
                {
                    ["ko"] = new() { Title = "제목" },
                },
            },
            RemoveLocalizations = ["KO"],
        });
        Assert.True(locConflict.HasErrors);

        // Same playlist in add and remove is rejected.
        var plConflict = validator.Validate(new UpdateInput
        {
            AddPlaylistsFromOptions = ["PLabcdefghij012345"],
            RemovePlaylists = ["https://www.youtube.com/playlist?list=PLabcdefghij012345"],
        });
        Assert.True(plConflict.HasErrors);
    }

    [Fact]
    public void Planner_SnippetOnlyUpdatePreservesAudioLanguageCategoryTagsAndOmitsStatusAndLocalizations()
    {
        var current = SampleVideo();
        var result = UpdatePlanner.Create(current, new UpdatePatch { Title = "New Title" });

        Assert.False(result.HasErrors);
        var plan = result.Plan!;
        Assert.Single(plan.Changes);
        Assert.Equal("Title", plan.Changes[0].Field);
        Assert.Equal("Original Title", plan.Changes[0].Current);
        Assert.Equal("New Title", plan.Changes[0].New);

        var payload = plan.VideoPayload!;
        Assert.NotNull(payload.Snippet);
        Assert.Null(payload.Status);
        Assert.Null(payload.Localizations);

        Assert.Equal("New Title", payload.Snippet.Title);
        Assert.Equal("Original description", payload.Snippet.Description);
        Assert.Equal(["dotnet", "ai"], payload.Snippet.Tags);
        Assert.Equal("28", payload.Snippet.CategoryId);
        Assert.Equal("en", payload.Snippet.DefaultLanguage);
        Assert.Equal("ko", payload.Snippet.DefaultAudioLanguage);

        Assert.Single(plan.Steps);
        Assert.Equal(UpdateStepKind.VideoMetadata, plan.Steps[0].Kind);
        Assert.Equal(50, plan.WriteQuotaUnits);
        Assert.Equal(1, plan.ReadQuotaUnits);
        Assert.Equal([YouTubeScopes.ForceSsl], plan.WriteRequiredScopes);
    }

    [Fact]
    public void Planner_StatusOnlyUpdateCarriesOverForcedPrivatePrivacyAndAllMutableFields()
    {
        var current = SampleVideo() with
        {
            Status = new VideoStatusSettings
            {
                PrivacyStatus = "private",
                PublishAt = TestData.Now.AddDays(3),
                Embeddable = true,
                License = "creativeCommon",
                PublicStatsViewable = true,
                SelfDeclaredMadeForKids = false,
                ContainsSyntheticMedia = false,
            },
        };

        var result = UpdatePlanner.Create(current, new UpdatePatch { ContainsSyntheticMedia = true });

        Assert.False(result.HasErrors);
        var payload = result.Plan!.VideoPayload!;
        Assert.Null(payload.Snippet);
        Assert.Null(payload.Localizations);
        Assert.NotNull(payload.Status);

        // Forced-private / members-only rule: privacyStatus and existing schedule + all mutable fields are preserved.
        Assert.Equal("private", payload.Status.PrivacyStatus);
        Assert.Equal(TestData.Now.AddDays(3), payload.Status.PublishAt);
        Assert.True(payload.Status.Embeddable);
        Assert.Equal("creativeCommon", payload.Status.License);
        Assert.True(payload.Status.PublicStatsViewable);
        Assert.False(payload.Status.SelfDeclaredMadeForKids);
        Assert.True(payload.Status.ContainsSyntheticMedia);
    }

    [Fact]
    public void Planner_SettingPrivacyWithoutPublishAtCancelsExistingSchedule()
    {
        var current = SampleVideo() with
        {
            Status = new VideoStatusSettings
            {
                PrivacyStatus = "private",
                PublishAt = TestData.Now.AddDays(2),
            },
        };

        var result = UpdatePlanner.Create(current, new UpdatePatch
        {
            Publish = new PublishPatch(PrivacyStatus.Private, null),
        });

        Assert.False(result.HasErrors);
        var status = result.Plan!.VideoPayload!.Status!;
        Assert.Equal("private", status.PrivacyStatus);
        Assert.Null(status.PublishAt);
    }

    [Fact]
    public void Planner_DetectsNoOpWhenValuesMatchCurrentVideo()
    {
        var current = SampleVideo();
        var result = UpdatePlanner.Create(current, new UpdatePatch
        {
            Title = "Original Title",
            Description = "Original description",
            Tags = ["dotnet", "ai"],
            CategoryId = "28",
            Embeddable = true,
        });

        Assert.False(result.HasErrors);
        Assert.True(result.Plan!.IsNoOp);
        Assert.Null(result.Plan.VideoPayload);
        Assert.Empty(result.Plan.Steps);
    }

    [Fact]
    public void Planner_ClearsDescriptionAndTagsWhenRequested()
    {
        var current = SampleVideo();
        var result = UpdatePlanner.Create(current, new UpdatePatch
        {
            ClearDescription = true,
            ClearTags = true,
        });

        Assert.False(result.HasErrors);
        var snippet = result.Plan!.VideoPayload!.Snippet!;
        Assert.Null(snippet.Description);
        Assert.Empty(snippet.Tags);
        Assert.Contains(result.Plan.Changes, c => c.Field == "Description" && c.New == "(empty)");
        Assert.Contains(result.Plan.Changes, c => c.Field == "Tags" && c.New == "(none)");
    }

    [Fact]
    public void Planner_LocalizationsMergePartialEditPreservesExistingDescriptionAndOtherLanguages()
    {
        var current = SampleVideo() with
        {
            Localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal)
            {
                ["ko"] = new("ko", "구 한국어 제목", "기존 한국어 설명"),
                ["ja"] = new("ja", "日本語タイトル", "日本語の説明"),
            },
        };

        // Update only ko title; ja and ko description must stay intact.
        var result = UpdatePlanner.Create(current, new UpdatePatch
        {
            Localizations = [new LocalizationPatch("KO", "새 한국어 제목", null)],
        });

        Assert.False(result.HasErrors);
        var payload = result.Plan!.VideoPayload!;
        Assert.Null(payload.Snippet);
        Assert.Null(payload.Status);
        var locs = payload.Localizations!;
        Assert.Equal(2, locs.Count);
        Assert.Contains(locs, l => l.Language == "ko" && l.Title == "새 한국어 제목" && l.Description == "기존 한국어 설명");
        Assert.Contains(locs, l => l.Language == "ja" && l.Title == "日本語タイトル" && l.Description == "日本語の説明");
    }

    [Fact]
    public void Planner_LocalizationsRequireBothFieldsForNewLanguageAndDefaultLanguageOnVideo()
    {
        var noDefaultLang = SampleVideo() with
        {
            Snippet = SampleVideo().Snippet with { DefaultLanguage = null },
            Localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal),
        };

        var missingDesc = UpdatePlanner.Create(noDefaultLang, new UpdatePatch
        {
            Localizations = [new LocalizationPatch("ja", "日本語", null)],
        });
        Assert.True(missingDesc.HasErrors);
        Assert.Contains(missingDesc.Issues, i => i.Field == "localizations.ja.description");

        var missingDefault = UpdatePlanner.Create(noDefaultLang, new UpdatePatch
        {
            Localizations = [new LocalizationPatch("ja", "日本語", "説明")],
        });
        Assert.True(missingDefault.HasErrors);
        Assert.Contains(missingDefault.Issues, i => i.Field == "language");
    }

    [Fact]
    public void Planner_RemovingAllNonDefaultLocalizationsSendsDefaultLanguageResetEntry()
    {
        var current = SampleVideo() with
        {
            Localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal)
            {
                ["ko"] = new("ko", "한국어", "한국어 설명"),
            },
        };

        var result = UpdatePlanner.Create(current, new UpdatePatch
        {
            RemoveLocalizations = ["ko"],
        });

        Assert.False(result.HasErrors);
        var payload = result.Plan!.VideoPayload!;
        Assert.Empty(result.Plan.ResultingNonDefaultLocalizations);
        // YouTube ignores empty localizations map; sending only default language clears all non-default localizations.
        var entry = Assert.Single(payload.Localizations!);
        Assert.Equal("en", entry.Language);
        Assert.Equal("Original Title", entry.Title);
        Assert.Equal("Original description", entry.Description);
    }

    [Fact]
    public void Planner_SkipsUnchangedMetaThumbnailUnlessForcedOrFromCli_AndRequiresOnlyUploadScope()
    {
        var thumbPath = workspace.CreatePng();
        var thumb = workspace.Guard.Inspect(thumbPath, InputFileKind.Thumbnail);
        var savedState = new UploadState
        {
            VideoPath = "talk.mp4",
            VideoFingerprint = "fp",
            VideoId = "dQw4w9WgXcQ",
            ThumbnailFingerprint = thumb.Fingerprint,
        };

        // From --meta with same fingerprint -> skipped.
        var skipped = UpdatePlanner.Create(SampleVideo(), new UpdatePatch
        {
            Thumbnail = thumb,
            ThumbnailFromCli = false,
            ForceThumbnail = false,
        }, savedState);
        Assert.False(skipped.HasErrors);
        Assert.True(skipped.Plan!.IsNoOp);
        Assert.Contains(skipped.Plan.Notes, n => n.Contains("skipped"));

        // From --meta with --force-thumbnail -> runs with upload scope only (not force-ssl).
        var forced = UpdatePlanner.Create(SampleVideo(), new UpdatePatch
        {
            Thumbnail = thumb,
            ThumbnailFromCli = false,
            ForceThumbnail = true,
        }, savedState);
        Assert.False(forced.HasErrors);
        Assert.Single(forced.Plan!.Steps);
        Assert.Equal(UpdateStepKind.Thumbnail, forced.Plan.Steps[0].Kind);
        Assert.Equal([YouTubeScopes.Upload], forced.Plan.WriteRequiredScopes);

        // Movies category enforces 2 MiB thumbnail limit against current video's category.
        var bigThumbPath = workspace.CreatePng("big.png", (int)MetadataLimits.MoviesThumbnailMaxBytes + 1024);
        var bigThumb = workspace.Guard.Inspect(bigThumbPath, InputFileKind.Thumbnail);
        var moviesVideo = SampleVideo() with { Snippet = SampleVideo().Snippet with { CategoryId = VideoCategories.MoviesId } };
        var rejected = UpdatePlanner.Create(moviesVideo, new UpdatePatch { Thumbnail = bigThumb, ThumbnailFromCli = true });
        Assert.True(rejected.HasErrors);
        Assert.Contains(rejected.Issues, i => i.Field == "thumbnail");
    }

    [Fact]
    public void Planner_MatchesNonAsrCaptionsForUpdateIgnoresAsrAndSkipsUnchangedMetaCaptions()
    {
        var koFile = workspace.Guard.Inspect(workspace.CreateCaption("ko.srt"), InputFileKind.Caption);
        var enFile = workspace.Guard.Inspect(workspace.CreateCaption("en.srt"), InputFileKind.Caption);
        var koTrack = new CaptionTrack("ko", null, koFile);
        var enTrack = new CaptionTrack("en", null, enFile);

        var existingCaptions = new List<ExistingCaptionTrack>
        {
            new("cap-asr", "en", null, "ASR", false),
            new("cap-ko", "ko", null, "standard", false),
        };

        // ko matches standard track -> captions.update (450); en only has ASR -> captions.insert (400).
        var result = UpdatePlanner.Create(
            SampleVideo(),
            new UpdatePatch
            {
                Captions = [new CaptionPatch(koTrack, FromCli: true), new CaptionPatch(enTrack, FromCli: true)],
            },
            savedState: null,
            existingCaptions: existingCaptions);

        Assert.False(result.HasErrors);
        var steps = result.Plan!.Steps;
        Assert.Equal(2, steps.Count);
        Assert.Equal(UpdateStepKind.CaptionUpdate, steps[0].Kind);
        Assert.Equal("cap-ko", steps[0].CaptionId);
        Assert.Equal(450, steps[0].QuotaUnits);
        Assert.Equal(UpdateStepKind.CaptionInsert, steps[1].Kind);
        Assert.Equal(400, steps[1].QuotaUnits);
        Assert.Equal(51, result.Plan.ReadQuotaUnits); // videos.list (1) + captions.list (50)

        // From --meta with matching saved fingerprint -> skipped and NeedsCaptionsRead is false.
        var savedState = new UploadState
        {
            VideoPath = "talk.mp4",
            VideoFingerprint = "fp",
            VideoId = "dQw4w9WgXcQ",
            CaptionFingerprints = new Dictionary<string, string>(StringComparer.Ordinal) { [koTrack.Key] = koFile.Fingerprint },
        };
        var metaPatch = new UpdatePatch { Captions = [new CaptionPatch(koTrack, FromCli: false)] };
        Assert.False(metaPatch.NeedsCaptionsRead(savedState));
        var skipped = UpdatePlanner.Create(SampleVideo(), metaPatch, savedState);
        Assert.True(skipped.Plan!.IsNoOp);
    }

    [Fact]
    public void Planner_AddsNewPlaylistsSkipsExistingAndDeletesRemovedPlaylists()
    {
        var existing = new Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>(StringComparer.Ordinal)
        {
            ["PLalready123456"] = [new ExistingPlaylistItem("item-1", "PLalready123456", "dQw4w9WgXcQ")],
            ["PLnew1234567890"] = [],
            ["PLremove1234567"] = [new ExistingPlaylistItem("item-del", "PLremove1234567", "dQw4w9WgXcQ")],
            ["PLabsent1234567"] = [],
        };

        var result = UpdatePlanner.Create(
            SampleVideo(),
            new UpdatePatch
            {
                AddPlaylists = ["PLalready123456", "PLnew1234567890"],
                RemovePlaylists = ["PLremove1234567", "PLabsent1234567"],
            },
            existingPlaylistItems: existing);

        Assert.False(result.HasErrors);
        var plan = result.Plan!;
        Assert.Equal(2, plan.Steps.Count);
        Assert.Equal(UpdateStepKind.PlaylistInsert, plan.Steps[0].Kind);
        Assert.Equal("PLnew1234567890", plan.Steps[0].PlaylistId);
        Assert.Equal(UpdateStepKind.PlaylistDelete, plan.Steps[1].Kind);
        Assert.Equal("item-del", plan.Steps[1].PlaylistItemId);
        Assert.Contains(plan.Notes, n => n.Contains("PLalready123456"));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("PLabsent1234567"));
    }

    [Fact]
    public async Task Orchestrator_ExecutesStepsInOrderAndSynchronizesUploadState()
    {
        var thumb = workspace.Guard.Inspect(workspace.CreatePng(), InputFileKind.Thumbnail);
        var koCaption = new CaptionTrack("ko", null, workspace.Guard.Inspect(workspace.CreateCaption("ko.srt"), InputFileKind.Caption));
        var stateKey = new string('a', 64);
        var initialState = new UploadState
        {
            VideoPath = "talk.mp4",
            VideoFingerprint = "fp",
            VideoId = "dQw4w9WgXcQ",
            AppliedPrivacy = PrivacyStatus.Unlisted,
            Playlists = ["PLremove1234567"],
            AppliedMetadata = new AppliedMetadataState
            {
                TitleHash = AppliedMetadataState.HashText("Original Title"),
                DescriptionHash = AppliedMetadataState.HashDescription("Original description"),
                TagsHash = AppliedMetadataState.HashTags(["dotnet", "ai"]),
                CategoryId = "28",
                Language = "en",
                LocalizationsHash = AppliedMetadataState.HashLocalizations([]),
            },
        };
        stateStore.Save(stateKey, initialState);

        var planResult = UpdatePlanner.Create(
            SampleVideo(),
            new UpdatePatch
            {
                Title = "Updated Title",
                Thumbnail = thumb,
                ThumbnailFromCli = true,
                Captions = [new CaptionPatch(koCaption, FromCli: true)],
                AddPlaylists = ["PLnew1234567890"],
                RemovePlaylists = ["PLremove1234567"],
                Publish = new PublishPatch(PrivacyStatus.Public, null),
            },
            initialState,
            existingCaptions: [new ExistingCaptionTrack("cap-ko", "ko", null, "standard", false)],
            existingPlaylistItems: new Dictionary<string, IReadOnlyList<ExistingPlaylistItem>>(StringComparer.Ordinal)
            {
                ["PLnew1234567890"] = [],
                ["PLremove1234567"] = [new ExistingPlaylistItem("item-del", "PLremove1234567", "dQw4w9WgXcQ")],
            });

        var orchestrator = new UpdateOrchestrator(client, stateStore, workspace.Guard, clock, observer);
        var result = await orchestrator.ExecuteAsync(planResult.Plan!, new StoredUploadState(stateKey, initialState), TestContext.Current.CancellationToken);

        Assert.Equal("dQw4w9WgXcQ", result.VideoId);
        Assert.Equal(5, result.AppliedStepCount);
        Assert.Equal(
            [
                "videos.update(snippet,status)",
                "thumbnails.set(image/png)",
                "captions.update(cap-ko)",
                "playlistItems.insert(PLnew1234567890)",
                "playlistItems.delete(item-del)",
            ],
            client.Calls);

        var updatedState = stateStore.Load(stateKey)!;
        Assert.Equal(AppliedMetadataState.HashText("Updated Title"), updatedState.AppliedMetadata!.TitleHash);
        Assert.Equal(thumb.Fingerprint, updatedState.ThumbnailFingerprint);
        Assert.Equal(koCaption.File.Fingerprint, updatedState.CaptionFingerprints![koCaption.Key]);
        Assert.Equal(["PLnew1234567890"], updatedState.Playlists);
        Assert.Equal(PrivacyStatus.Public, updatedState.AppliedPrivacy);
    }

    [Fact]
    public void Planner_RejectsReplacementCaptionOver20MiB()
    {
        var path = workspace.PathOf("huge.srt");
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        {
            fs.SetLength(MetadataLimits.CaptionUpdateMaxBytes + 1024);
        }

        var hugeCaption = new CaptionTrack("ko", null, workspace.Guard.Inspect(path, InputFileKind.Caption));
        var result = UpdatePlanner.Create(
            SampleVideo(),
            new UpdatePatch { Captions = [new CaptionPatch(hugeCaption, FromCli: true)] },
            existingCaptions: [new ExistingCaptionTrack("cap-ko", "ko", null, "standard", false)]);

        Assert.True(result.HasErrors);
        Assert.Contains(result.Issues, i => i.Message.Contains("captions.update"));
    }

    [Fact]
    public async Task Orchestrator_RejectsScheduleThatPassedBeforeUpdateRuns()
    {
        var planResult = UpdatePlanner.Create(SampleVideo(), new UpdatePatch
        {
            Publish = new PublishPatch(PrivacyStatus.Public, TestData.Now.AddMinutes(30)),
        });
        clock.Now = TestData.Now.AddHours(1);

        var orchestrator = new UpdateOrchestrator(client, stateStore, workspace.Guard, clock, observer);
        var failure = await Assert.ThrowsAsync<UpdateStepFailedException>(() =>
            orchestrator.ExecuteAsync(planResult.Plan!, null, TestContext.Current.CancellationToken));

        Assert.Equal(UpdateStepKind.VideoMetadata, failure.Step.Kind);
        Assert.IsType<UploadException>(failure.InnerException);
        Assert.Empty(client.VideoUpdates);
    }

    [Fact]
    public void ProtectedUploadStateStore_FindByVideoIdReturnsMostRecentMatchingState()
    {
        var store = new ProtectedUploadStateStore(workspace.Paths, "work");
        var key1 = new string('1', 64);
        var key2 = new string('2', 64);
        store.Save(key1, new UploadState
        {
            VideoPath = "older.mp4",
            VideoFingerprint = "fp1",
            VideoId = "dQw4w9WgXcQ",
            UpdatedAt = TestData.Now.AddHours(-2),
        });
        store.Save(key2, new UploadState
        {
            VideoPath = "newer.mp4",
            VideoFingerprint = "fp2",
            VideoId = "dQw4w9WgXcQ",
            UpdatedAt = TestData.Now.AddHours(-1),
        });

        var found = store.FindByVideoId("dQw4w9WgXcQ");

        Assert.NotNull(found);
        Assert.Equal(key2, found.Key);
        Assert.Equal("newer.mp4", found.State.VideoPath);
        Assert.Null(store.FindByVideoId("nonexistent"));
    }

    private static VideoDetails SampleVideo() => new()
    {
        VideoId = "dQw4w9WgXcQ",
        ChannelId = "UC123",
        ChannelTitle = "Test Channel",
        Snippet = new VideoSnippetSettings
        {
            Title = "Original Title",
            Description = "Original description",
            Tags = ["dotnet", "ai"],
            CategoryId = "28",
            DefaultLanguage = "en",
            DefaultAudioLanguage = "ko",
        },
        Status = new VideoStatusSettings
        {
            PrivacyStatus = "unlisted",
            Embeddable = true,
            License = "youtube",
            PublicStatsViewable = true,
            SelfDeclaredMadeForKids = false,
            ContainsSyntheticMedia = false,
        },
        Localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal),
    };
}
