using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

public sealed class UploadTests : IDisposable
{
    private readonly TestWorkspace workspace = new();
    private readonly FakeYouTubeClient client = new();
    private readonly InMemoryStateStore store = new();
    private readonly RecordingObserver observer = new();
    private readonly FakeTimeProvider clock = TestData.Clock();

    public void Dispose() => workspace.Dispose();

    [Fact]
    public void Plan_ForAPrivateUploadNeedsOnlyTheUploadScope()
    {
        var plan = UploadPlanner.Create(Request(new VideoMetadata { Thumbnail = workspace.CreatePng() }), null);

        Assert.Equal([UploadStepKind.Upload, UploadStepKind.Thumbnail], plan.Steps.Select(step => step.Kind));
        Assert.Equal([YouTubeScopes.Upload], plan.RequiredScopes);
        Assert.Equal(1, plan.VideoInsertCalls);
        Assert.Equal(50, plan.QuotaUnits);
    }

    [Fact]
    public void Plan_EscalatesToForceSslOnlyForCaptionsPlaylistsAndPublishing()
    {
        var plan = UploadPlanner.Create(Request(new VideoMetadata
        {
            Captions = [new CaptionMetadata { Lang = "ko", File = workspace.CreateCaption() }],
            Playlist = "PLabcdefghij0123456789",
            Publish = new PublishMetadata { Privacy = PrivacyStatus.Public },
        }), null);

        Assert.Equal(
            [UploadStepKind.Upload, UploadStepKind.Caption, UploadStepKind.Playlist, UploadStepKind.Publish],
            plan.Steps.Select(step => step.Kind));
        Assert.Equal([YouTubeScopes.ForceSsl, YouTubeScopes.Upload], plan.RequiredScopes.Order());
        Assert.Equal(400 + 50 + 51, plan.QuotaUnits);
        Assert.All(plan.RequiredScopes, scope => Assert.Contains(scope, YouTubeScopes.All));
    }

    [Fact]
    public void Plan_SkipsCompletedStepsAndRerunsChangedOnes()
    {
        var request = Request(new VideoMetadata
        {
            Thumbnail = workspace.CreatePng(),
            Captions = [new CaptionMetadata { Lang = "ko", File = workspace.CreateCaption() }],
            Publish = new PublishMetadata { Privacy = PrivacyStatus.Public },
        });
        var state = new UploadState
        {
            VideoPath = "x",
            VideoFingerprint = request.Video.Fingerprint,
            VideoId = "video-123",
            ThumbnailFingerprint = "an older thumbnail",
            Captions = ["ko|"],
            AppliedPrivacy = PrivacyStatus.Private,
        };

        var plan = UploadPlanner.Create(request, state);

        Assert.Equal([UploadStepKind.Thumbnail, UploadStepKind.Publish], plan.Steps.Select(step => step.Kind));
    }

    [Fact]
    public void Plan_IsCompleteWhenEverythingWasApplied()
    {
        var request = Request(new VideoMetadata { Publish = new PublishMetadata { Privacy = PrivacyStatus.Unlisted } });
        var state = new UploadState { VideoPath = "x", VideoFingerprint = "y", VideoId = "video-123", AppliedPrivacy = PrivacyStatus.Unlisted };

        Assert.True(UploadPlanner.Create(request, state).IsComplete);
    }

    [Fact]
    public async Task Execute_RunsEveryStepInOrderAndPublishesLast()
    {
        var request = Request(new VideoMetadata
        {
            Thumbnail = workspace.CreatePng(),
            Captions = [new CaptionMetadata { Lang = "ko", File = workspace.CreateCaption() }, new CaptionMetadata { Lang = "en", File = workspace.CreateCaption("en.vtt") }],
            Playlist = "PLabcdefghij0123456789",
            Publish = new PublishMetadata { Privacy = PrivacyStatus.Public },
        });

        var result = await ExecuteAsync(UploadPlanner.Create(request, null));

        Assert.Equal(
            ["videos.insert", "thumbnails.set(image/png)", "captions.insert(ko)", "captions.insert(en)", "playlistItems.insert(PLabcdefghij0123456789)", "videos.list", "videos.update"],
            client.Calls);
        Assert.Equal("private", client.Inserted!.Status.PrivacyStatus);
        Assert.Equal("public", Assert.Single(client.StatusUpdates).PrivacyStatus);
        Assert.Equal("https://youtu.be/video-123", result.WatchUrl);
        Assert.Equal("https://studio.youtube.com/video/video-123/edit", result.StudioUrl);
        Assert.Contains("progress 4096/4096", observer.Events);
    }

    [Fact]
    public async Task Execute_SendsOnlySpecifiedStatusFieldsOnInsert()
    {
        var request = Request(new VideoMetadata { SelfDeclaredMadeForKids = false });

        await ExecuteAsync(UploadPlanner.Create(request, null));

        var status = client.Inserted!.Status;
        Assert.False(status.SelfDeclaredMadeForKids);
        Assert.Null(status.ContainsSyntheticMedia);
        Assert.Null(status.Embeddable);
        Assert.Null(status.PublicStatsViewable);
        Assert.Null(status.License);
        Assert.DoesNotContain("videos.update", client.Calls);
    }

    [Fact]
    public async Task Execute_SendsLocalizationsOnInsertWithoutEscalatingScopeOrQuota()
    {
        var request = Request(new VideoMetadata
        {
            Language = "en",
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["ko"] = new() { Title = "한국어 제목", Description = "한국어 설명" },
            },
        });
        var plan = UploadPlanner.Create(request, null);

        Assert.Equal([YouTubeScopes.Upload], plan.RequiredScopes);
        Assert.Equal(0, plan.QuotaUnits);

        await ExecuteAsync(plan);

        var localization = Assert.Single(client.Inserted!.Localizations!);
        Assert.Equal(("ko", "한국어 제목", "한국어 설명"), (localization.Language, localization.Title, localization.Description));
    }

    [Fact]
    public async Task Execute_PublishPreservesUnspecifiedStatusFields()
    {
        client.CurrentStatus = new VideoStatusSettings
        {
            PrivacyStatus = "private",
            Embeddable = true,
            License = "youtube",
            PublicStatsViewable = true,
            SelfDeclaredMadeForKids = false,
            ContainsSyntheticMedia = null,
        };
        var request = Request(new VideoMetadata { ContainsSyntheticMedia = true, Publish = new PublishMetadata { Privacy = PrivacyStatus.Unlisted } });

        await ExecuteAsync(UploadPlanner.Create(request, null));

        var update = Assert.Single(client.StatusUpdates);
        Assert.Equal("unlisted", update.PrivacyStatus);
        Assert.Null(update.PublishAt);
        Assert.True(update.Embeddable);
        Assert.Equal("youtube", update.License);
        Assert.True(update.PublicStatsViewable);
        Assert.False(update.SelfDeclaredMadeForKids);
        Assert.True(update.ContainsSyntheticMedia);
    }

    [Fact]
    public async Task Execute_SchedulesAsPrivateWithPublishAt()
    {
        var at = TestData.Now.AddDays(1);
        var request = Request(new VideoMetadata { Publish = new PublishMetadata { At = at } });

        var result = await ExecuteAsync(UploadPlanner.Create(request, null));

        var update = Assert.Single(client.StatusUpdates);
        Assert.Equal("private", update.PrivacyStatus);
        Assert.Equal(at, update.PublishAt);
        Assert.Equal(PrivacyStatus.Public, result.Privacy);
        Assert.Equal(at, result.PublishAt);
    }

    [Fact]
    public async Task Execute_KeepsTheVideoPrivateWhenTheScheduleHasPassedDuringTheUpload()
    {
        var request = Request(new VideoMetadata { Publish = new PublishMetadata { At = TestData.Now.AddMinutes(30) } });
        var plan = UploadPlanner.Create(request, null);
        clock.Now = TestData.Now.AddHours(1);

        var exception = await Assert.ThrowsAsync<UploadStepFailedException>(() => ExecuteAsync(plan));

        Assert.Equal(UploadStepKind.Publish, exception.Step.Kind);
        Assert.IsType<UploadException>(exception.InnerException);
        Assert.Empty(client.StatusUpdates);
        Assert.Equal("video-123", store.States[plan.StateKey].VideoId);
    }

    [Fact]
    public async Task Execute_StopsBeforePublishingWhenAnEarlierStepFails_AndARerunResumes()
    {
        var request = Request(new VideoMetadata
        {
            Captions = [new CaptionMetadata { Lang = "ko", File = workspace.CreateCaption() }],
            Publish = new PublishMetadata { Privacy = PrivacyStatus.Public },
        });
        client.FailOn = call => call == "captions.insert(ko)" ? new YouTubeApiException("captions.insert failed", "forbidden", 403) : null;

        var failure = await Assert.ThrowsAsync<UploadStepFailedException>(() => ExecuteAsync(UploadPlanner.Create(request, null)));

        Assert.Equal(UploadStepKind.Caption, failure.Step.Kind);
        Assert.Equal("video-123", failure.VideoId);
        Assert.Empty(client.StatusUpdates);

        client.FailOn = _ => null;
        client.Calls.Clear();
        var state = Assert.Single(store.States).Value;
        await ExecuteAsync(UploadPlanner.Create(request, state));

        Assert.Equal(["captions.insert(ko)", "videos.list", "videos.update"], client.Calls);
    }

    [Fact]
    public async Task Execute_ResumesAnInterruptedUploadWithTheSavedSession()
    {
        var request = Request(new VideoMetadata());
        client.InterruptUpload = true;

        await Assert.ThrowsAsync<UploadStepFailedException>(() => ExecuteAsync(UploadPlanner.Create(request, null)));
        var saved = Assert.Single(store.States).Value;
        Assert.NotNull(saved.UploadSessionUri);
        Assert.Null(saved.VideoId);

        var plan = UploadPlanner.Create(request, saved);
        Assert.True(plan.Steps[0].Resumes);
        await ExecuteAsync(plan);

        Assert.Equal(new Uri(saved.UploadSessionUri), client.ResumedFrom);
        Assert.Equal("video-123", store.States[plan.StateKey].VideoId);
        Assert.Null(store.States[plan.StateKey].UploadSessionUri);
    }

    [Fact]
    public async Task Execute_StartsOverWhenTheSavedSessionExpired()
    {
        var request = Request(new VideoMetadata());
        var state = new UploadState
        {
            VideoPath = "x",
            VideoFingerprint = request.Video.Fingerprint,
            UploadSessionUri = "https://www.googleapis.com/upload/youtube/v3/videos?upload_id=old",
        };
        client.SessionExpired = true;

        await ExecuteAsync(UploadPlanner.Create(request, state));

        Assert.Equal(["videos.insert(resume)", "videos.insert"], client.Calls);
        Assert.Contains(observer.Events, e => e.StartsWith("warning", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Execute_RefusesAVideoFileThatChangedAfterValidation()
    {
        var request = Request(new VideoMetadata());
        File.AppendAllText(request.Video.Path, "tampered");

        var failure = await Assert.ThrowsAsync<UploadStepFailedException>(() => ExecuteAsync(UploadPlanner.Create(request, null)));

        Assert.IsType<UploadException>(failure.InnerException);
        Assert.Empty(client.Calls);
    }

    private UploadRequest Request(VideoMetadata extra)
    {
        var metadata = MetadataMerger.Merge(extra, TestData.ValidMetadata(workspace));
        var result = new MetadataValidator(workspace.Guard, clock).Validate(metadata, ValidationMode.Upload);
        Assert.Empty(result.Issues);
        return result.Request!;
    }

    private Task<UploadResult> ExecuteAsync(UploadPlan plan) =>
        new UploadOrchestrator(client, store, workspace.Guard, clock, observer).ExecuteAsync(plan, CancellationToken.None);
}
