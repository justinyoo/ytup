using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Tests;

public sealed class MetadataTests
{
    [Fact]
    public void Parse_AcceptsTheDocumentedExampleWithSchemaCommentsAndTrailingCommas()
    {
        const string json = """
            {
              "$schema": "./youtube-upload-net.schema.json",
              // A comment
              "title": ".NET Conf 2026 Seoul 키노트",
              "tags": ["dotnet", "ai"],
              "thumbnail": "thumb.png",
              "captions": [{ "lang": "ko", "file": "ko.srt" }],
              "selfDeclaredMadeForKids": false,
              "publish": { "privacy": "public", "at": "2026-12-01T09:00:00+09:00" },
            }
            """;
        var baseDirectory = Path.Combine(Path.GetTempPath(), "videos");

        var metadata = MetadataLoader.Parse(json, baseDirectory);

        Assert.Equal(".NET Conf 2026 Seoul 키노트", metadata.Title);
        Assert.Equal(["dotnet", "ai"], metadata.Tags);
        Assert.Equal(Path.Combine(baseDirectory, "thumb.png"), metadata.Thumbnail);
        Assert.Equal(Path.Combine(baseDirectory, "ko.srt"), Assert.Single(metadata.Captions!).File);
        Assert.False(metadata.SelfDeclaredMadeForKids);
        Assert.Equal(PrivacyStatus.Public, metadata.Publish?.Privacy);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(9)), metadata.Publish?.At);
        Assert.Null(metadata.ContainsSyntheticMedia);
    }

    [Fact]
    public void Load_ReportsUnknownPropertiesInsteadOfIgnoringThem()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.WriteText("video.json", """{ "titel": "typo" }""");

        var result = MetadataLoader.Load(path, workspace.Guard);

        var issue = Assert.Single(result.Issues);
        Assert.False(result.Succeeded);
        Assert.Contains("Unknown property 'titel'", issue.Message);
    }

    [Fact]
    public void Load_ReportsAMissingRequiredCaptionField()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.WriteText("video.json", """{ "captions": [ { "lang": "ko" } ] }""");

        var result = MetadataLoader.Load(path, workspace.Guard);

        Assert.Contains("file", Assert.Single(result.Issues).Message);
    }

    [Fact]
    public void Load_ReportsAnInvalidPrivacyValueWithTheAllowedValues()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.WriteText("video.json", """{ "publish": { "privacy": "secret" } }""");

        var issue = Assert.Single(MetadataLoader.Load(path, workspace.Guard).Issues);

        Assert.Equal("publish.privacy", issue.Field);
        Assert.Contains("private, unlisted, public", issue.Message);
    }

    [Fact]
    public void Load_ResolvesRelativePathsAgainstTheJsonFolderNotTheCurrentDirectory()
    {
        using var workspace = new TestWorkspace();
        var path = workspace.WriteText(Path.Combine("project", "meta", "video.json"),
            """{ "video": "../media/talk.mp4", "descriptionFile": "description.md", "captions": [ { "lang": "en", "file": "subs/en.vtt" } ] }""");
        var folder = Path.GetDirectoryName(path)!;

        var metadata = MetadataLoader.Load(path, workspace.Guard).Metadata!;

        Assert.Equal(Path.GetFullPath(Path.Combine(folder, "..", "media", "talk.mp4")), metadata.Video);
        Assert.Equal(Path.Combine(folder, "description.md"), metadata.DescriptionFile);
        Assert.Equal(Path.Combine(folder, "subs", "en.vtt"), metadata.Captions![0].File);
    }

    [Fact]
    public void Merge_PrefersHigherSourcesFieldByField()
    {
        var options = new VideoMetadata { Title = "From options" };
        var file = new VideoMetadata { Title = "From file", Language = "ko", Tags = ["a"] };
        var prompts = new VideoMetadata { Title = "From prompt", Language = "en", Playlist = "PL0123456789", Tags = ["b"] };

        var merged = MetadataMerger.Merge(MetadataMerger.Merge(options, file), prompts);

        Assert.Equal("From options", merged.Title);
        Assert.Equal("ko", merged.Language);
        Assert.Equal(["a"], merged.Tags);
        Assert.Equal("PL0123456789", merged.Playlist);
    }

    [Fact]
    public void Merge_TreatsDescriptionAndDescriptionFileAsOneField()
    {
        var options = new VideoMetadata { Description = "Typed" };
        var file = new VideoMetadata { DescriptionFile = "description.md" };

        var merged = MetadataMerger.Merge(options, file);

        Assert.Equal("Typed", merged.Description);
        Assert.Null(merged.DescriptionFile);
    }

    [Fact]
    public void Merge_ReplacesCaptionsByLanguageAndKeepsTheOthers()
    {
        var options = new VideoMetadata { Captions = [new CaptionMetadata { Lang = "KO", File = "new-ko.srt" }] };
        var file = new VideoMetadata
        {
            Captions =
            [
                new CaptionMetadata { Lang = "ko", File = "ko.srt" },
                new CaptionMetadata { Lang = "en", File = "en.srt" },
            ],
        };

        var merged = MetadataMerger.Merge(options, file).Captions!;

        Assert.Equal(["en.srt", "new-ko.srt"], merged.Select(caption => caption.File));
    }

    [Fact]
    public void Merge_TakesThePublishDecisionFromOneSource()
    {
        var options = new VideoMetadata { Publish = new PublishMetadata { Privacy = PrivacyStatus.Private } };
        var file = new VideoMetadata { Publish = new PublishMetadata { Privacy = PrivacyStatus.Public, At = TestData.Now.AddDays(1) } };

        var merged = MetadataMerger.Merge(options, file);

        Assert.Equal(PrivacyStatus.Private, merged.Publish?.Privacy);
        Assert.Null(merged.Publish?.At);
    }
}
