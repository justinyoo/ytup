using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Tests;

public sealed class ValidationTests : IDisposable
{
    private readonly TestWorkspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Fact]
    public void ValidMetadata_ProducesARequestWithPrivateAsTheDefault()
    {
        var result = Validate(TestData.ValidMetadata(workspace));

        Assert.Empty(result.Issues);
        Assert.Equal(PrivacyStatus.Private, result.Request!.Privacy);
        Assert.Null(result.Request.PublishAt);
        Assert.Equal(4096, result.Request.Video.Length);
    }

    [Fact]
    public void MissingVideoAndTitle_AreErrorsForUploadsButWarningsForMetadataFiles()
    {
        var upload = Validate(new VideoMetadata());
        var file = Validate(new VideoMetadata(), ValidationMode.MetadataFile);

        Assert.Equal(["title", "video"], upload.Issues.Where(i => i.Severity == IssueSeverity.Error).Select(i => i.Field).Order());
        Assert.False(file.HasErrors);
        Assert.Equal(2, file.Issues.Count(i => i.Severity == IssueSeverity.Warning));
    }

    [Theory]
    [InlineData(100, false)]
    [InlineData(101, true)]
    public void Title_IsLimitedTo100Characters(int length, bool expectError)
    {
        var result = Validate(TestData.ValidMetadata(workspace) with { Title = new string('가', length) });

        Assert.Equal(expectError, result.Issues.Any(i => i.Field == "title"));
    }

    [Fact]
    public void Title_CountsCharactersNotUtf16Units()
    {
        var result = Validate(TestData.ValidMetadata(workspace) with { Title = string.Concat(Enumerable.Repeat("🎬", 100)) });

        Assert.DoesNotContain(result.Issues, i => i.Field == "title");
    }

    [Theory]
    [InlineData("title")]
    [InlineData("description")]
    public void AngleBrackets_AreRejected(string field)
    {
        var metadata = TestData.ValidMetadata(workspace);
        metadata = field == "title" ? metadata with { Title = "a <b>" } : metadata with { Description = "x > y" };

        Assert.Contains(Validate(metadata).Issues, i => i.Field == field && i.Message.Contains("< or >"));
    }

    [Theory]
    [InlineData(5000, false)]
    [InlineData(5001, true)]
    public void Description_IsLimitedTo5000Characters(int hangulCharacters, bool expectError)
    {
        var result = Validate(TestData.ValidMetadata(workspace) with { Description = new string('한', hangulCharacters) });

        Assert.Equal(expectError, result.Issues.Any(i => i.Field == "description" && i.Severity == IssueSeverity.Error));
    }

    [Fact]
    public void Description_CountsCharactersNotUtf16Units()
    {
        var result = Validate(TestData.ValidMetadata(workspace) with { Description = string.Concat(Enumerable.Repeat("🎬", 5000)) });

        Assert.False(result.HasErrors);
    }

    [Theory]
    [InlineData(1666, false)]
    [InlineData(1667, true)]
    public void Description_Over5000Utf8BytesIsOnlyAWarning(int hangulCharacters, bool expectWarning)
    {
        // Each Hangul syllable is 3 bytes in UTF-8: 1,666 * 3 = 4,998 bytes, 1,667 * 3 = 5,001 bytes.
        var result = Validate(TestData.ValidMetadata(workspace) with { Description = new string('한', hangulCharacters) });

        Assert.Equal(expectWarning, result.Issues.Any(i => i.Field == "description" && i.Severity == IssueSeverity.Warning));
        Assert.NotNull(result.Request);
    }

    [Fact]
    public void DescriptionFile_IsReadNormalizedAndChecked()
    {
        var file = workspace.WriteText("description.md", "First line\r\nSecond line\r\n\r\n");

        var result = Validate(TestData.ValidMetadata(workspace) with { DescriptionFile = file });

        Assert.Equal("First line\nSecond line", result.Request!.Description);
    }

    [Fact]
    public void DescriptionAndDescriptionFileTogether_AreAnError()
    {
        var file = workspace.WriteText("description.txt", "From file");

        var result = Validate(TestData.ValidMetadata(workspace) with { Description = "Typed", DescriptionFile = file });

        Assert.Contains(result.Issues, i => i.Field == "description" && i.Message.Contains("not both"));
    }

    [Fact]
    public void Tags_CountCommasAndQuotesTheWayYouTubeDoes()
    {
        Assert.Equal(7 + 1 + 9, MetadataValidator.CombinedTagLength(["Foo-Baz", "Foo Baz"]));
    }

    [Theory]
    [InlineData(500, false)]
    [InlineData(501, true)]
    public void Tags_AreLimitedTo500CombinedCharacters(int total, bool expectError)
    {
        // 49 tags of 9 characters plus 49 commas is 490; the 50th tag makes up the rest.
        var tags = Enumerable.Repeat("abcdefghi", 49).Append(new string('z', total - 490)).ToList();
        Assert.Equal(total, MetadataValidator.CombinedTagLength(tags));

        var result = Validate(TestData.ValidMetadata(workspace) with { Tags = tags });

        Assert.Equal(expectError, result.Issues.Any(i => i.Field == "tags"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a,b")]
    [InlineData("<script>")]
    public void Tags_RejectEmptyCommaAndAngleBracketValues(string tag)
    {
        var result = Validate(TestData.ValidMetadata(workspace) with { Tags = ["ok", tag] });

        Assert.Contains(result.Issues, i => i.Field == "tags[1]");
    }

    [Theory]
    [InlineData("a", "single ASCII or Latin-1 character")]
    [InlineData("é", "single ASCII or Latin-1 character")]
    [InlineData("dotnet", "is a duplicate")]
    [InlineData("DotNet", "only in case")]
    public void Tags_ThatYouTubeSilentlyDropsAreWarnings(string tag, string expected)
    {
        var result = Validate(TestData.ValidMetadata(workspace) with { Tags = ["dotnet", tag] });

        var issue = Assert.Single(result.Issues);
        Assert.Equal(("tags[1]", IssueSeverity.Warning), (issue.Field, issue.Severity));
        Assert.Contains(expected, issue.Message);
        Assert.NotNull(result.Request);
    }

    [Theory]
    [InlineData(100, false)]
    [InlineData(101, true)]
    public void Tags_LongerThan100CharactersAreWarnings(int length, bool expectWarning)
    {
        var result = Validate(TestData.ValidMetadata(workspace) with { Tags = [new string('가', length)] });

        Assert.Equal(expectWarning, result.Issues.Any(i => i.Field == "tags[0]" && i.Severity == IssueSeverity.Warning));
        Assert.False(result.HasErrors);
    }

    [Fact]
    public void Tags_ASingleCharacterOutsideLatin1IsKept()
    {
        Assert.Empty(Validate(TestData.ValidMetadata(workspace) with { Tags = ["닷"] }).Issues);
    }

    [Fact]
    public void Tags_AnExactDuplicateIsReportedAsOneEvenAfterACaseVariant()
    {
        var result = Validate(TestData.ValidMetadata(workspace) with { Tags = ["DotNet", "dotnet", "dotnet"] });

        Assert.Contains("only in case", result.Issues.Single(i => i.Field == "tags[1]").Message);
        Assert.Contains("is a duplicate", result.Issues.Single(i => i.Field == "tags[2]").Message);
    }

    [Fact]
    public void Thumbnail_MustBeAJpegOrPngNoLargerThan50MB()
    {
        var tooLarge = workspace.CreatePng("large.png", (int)MetadataLimits.ThumbnailMaxBytes + 1);
        var fake = workspace.WriteText("fake.png", "not an image");
        var gif = workspace.WriteBytes("image.gif", [0x47, 0x49, 0x46, 0x38]);

        Assert.Contains("limit is 50 MB", Validate(TestData.ValidMetadata(workspace) with { Thumbnail = tooLarge }).Issues.Single().Message);
        Assert.Contains("isn't a JPEG or PNG", Validate(TestData.ValidMetadata(workspace) with { Thumbnail = fake }).Issues.Single().Message);
        Assert.Contains("must have one of these extensions", Validate(TestData.ValidMetadata(workspace) with { Thumbnail = gif }).Issues.Single().Message);
    }

    [Fact]
    public void Thumbnail_AtTheLimitIsAccepted()
    {
        var thumbnail = workspace.CreatePng("ok.png", (int)MetadataLimits.ThumbnailMaxBytes);

        Assert.Empty(Validate(TestData.ValidMetadata(workspace) with { Thumbnail = thumbnail }).Issues);
    }

    [Theory]
    [InlineData(VideoCategories.MoviesId, MetadataLimits.MoviesThumbnailMaxBytes, false)]
    [InlineData(VideoCategories.MoviesId, MetadataLimits.MoviesThumbnailMaxBytes + 1, true)]
    [InlineData("28", MetadataLimits.MoviesThumbnailMaxBytes + 1, false)]
    public void Thumbnail_ForTheMoviesCategoryIsLimitedTo2MB(string category, long length, bool expectError)
    {
        var thumbnail = workspace.CreatePng("movie.png", (int)length);

        var result = Validate(TestData.ValidMetadata(workspace) with { Category = category, Thumbnail = thumbnail });

        Assert.Equal(expectError, result.Issues.Any(i => i.Field == "thumbnail" && i.Message.Contains("Movies")));
    }

    [Fact]
    public void Captions_RejectDuplicatesBadLanguagesAndDisallowedExtensions()
    {
        var srt = workspace.CreateCaption();
        var json = workspace.WriteText("captions.json", "{}");

        var result = Validate(TestData.ValidMetadata(workspace) with
        {
            Captions =
            [
                new CaptionMetadata { Lang = "ko", File = srt },
                new CaptionMetadata { Lang = "KO", File = srt },
                new CaptionMetadata { Lang = "korean language", File = srt },
                new CaptionMetadata { Lang = "en", File = json },
            ],
        });

        Assert.Equal(["captions[1]", "captions[2].lang", "captions[3].file"], result.Issues.Select(i => i.Field).Order());
    }

    [Fact]
    public void Captions_WithDifferentNamesForOneLanguageAreAllowed()
    {
        var srt = workspace.CreateCaption();

        var result = Validate(TestData.ValidMetadata(workspace) with
        {
            Captions = [new CaptionMetadata { Lang = "en", File = srt }, new CaptionMetadata { Lang = "en", File = srt, Name = "SDH" }],
        });

        Assert.Equal(2, result.Request!.Captions.Count);
    }

    [Theory]
    [InlineData("28", "28")]
    [InlineData("science & technology", "28")]
    [InlineData("Education", "27")]
    public void Category_AcceptsIdsAndKnownNames(string category, string expectedId)
    {
        Assert.Equal(expectedId, Validate(TestData.ValidMetadata(workspace) with { Category = category }).Request!.CategoryId);
    }

    [Fact]
    public void Category_RejectsUnknownNames()
    {
        Assert.Contains(Validate(TestData.ValidMetadata(workspace) with { Category = "Cooking" }).Issues, i => i.Field == "category");
    }

    [Theory]
    [InlineData("ko", true)]
    [InlineData("en-US", true)]
    [InlineData("zh-Hant", true)]
    [InlineData("korean", false)]
    [InlineData("en_US", false)]
    public void Language_MustLookLikeABcp47Code(string language, bool valid)
    {
        Assert.Equal(valid, !Validate(TestData.ValidMetadata(workspace) with { Language = language }).HasErrors);
    }

    [Theory]
    [InlineData("PLabcdefghij0123456789", "PLabcdefghij0123456789")]
    [InlineData("https://www.youtube.com/playlist?list=PLabcdefghij0123456789&si=x", "PLabcdefghij0123456789")]
    [InlineData("https://www.youtube.com/watch?v=abc&list=PLabcdefghij0123456789", "PLabcdefghij0123456789")]
    public void Playlist_AcceptsIdsAndUrls(string playlist, string expectedId)
    {
        Assert.Equal(expectedId, Validate(TestData.ValidMetadata(workspace) with { Playlist = playlist }).Request!.PlaylistId);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("https://www.youtube.com/watch?v=abc")]
    public void Playlist_RejectsValuesWithoutAPlaylistId(string playlist)
    {
        Assert.Contains(Validate(TestData.ValidMetadata(workspace) with { Playlist = playlist }).Issues, i => i.Field == "playlist");
    }

    [Fact]
    public void PublishAt_MustBeInTheFuture()
    {
        var past = Validate(TestData.ValidMetadata(workspace) with { Publish = new PublishMetadata { At = TestData.Now.AddMinutes(-1) } });
        var future = Validate(TestData.ValidMetadata(workspace) with { Publish = new PublishMetadata { At = TestData.Now.AddDays(1) } });

        Assert.Contains(past.Issues, i => i.Field == "publish.at");
        Assert.Equal(PrivacyStatus.Public, future.Request!.Privacy);
        Assert.Equal(TestData.Now.AddDays(1), future.Request.PublishAt);
    }

    [Theory]
    [InlineData(PrivacyStatus.Private)]
    [InlineData(PrivacyStatus.Unlisted)]
    public void PublishAt_RequiresPublicOrUnsetPrivacy(PrivacyStatus privacy)
    {
        var result = Validate(TestData.ValidMetadata(workspace) with { Publish = new PublishMetadata { Privacy = privacy, At = TestData.Now.AddDays(1) } });

        Assert.Contains(result.Issues, i => i.Field == "publish.privacy");
    }

    [Fact]
    public void UnsetBooleans_StayUnset()
    {
        var request = Validate(TestData.ValidMetadata(workspace) with { SelfDeclaredMadeForKids = false }).Request!;

        Assert.False(request.SelfDeclaredMadeForKids);
        Assert.Null(request.ContainsSyntheticMedia);
        Assert.Null(request.Embeddable);
        Assert.Null(request.PublicStatsViewable);
        Assert.Null(request.License);
    }

    [Fact]
    public void Localizations_RequireLanguageAsErrorOnUploadAndWarningOnValidate()
    {
        var metadata = TestData.ValidMetadata(workspace) with
        {
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["ko"] = new() { Title = "한국어 제목", Description = "한국어 설명" },
            },
        };

        var upload = Validate(metadata, ValidationMode.Upload);
        var file = Validate(metadata, ValidationMode.MetadataFile);

        var uploadIssue = Assert.Single(upload.Issues);
        Assert.Equal(("language", IssueSeverity.Error), (uploadIssue.Field, uploadIssue.Severity));
        Assert.Null(upload.Request);

        var fileIssue = Assert.Single(file.Issues);
        Assert.Equal(("language", IssueSeverity.Warning), (fileIssue.Field, fileIssue.Severity));
        Assert.False(file.HasErrors);
    }

    [Fact]
    public void Localizations_RejectBadCodesDuplicatesAndDefaultLanguageConflictButAllowRegionVariants()
    {
        var metadata = TestData.ValidMetadata(workspace) with
        {
            Language = "en",
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["EN"] = new() { Title = "Duplicate default", Description = "Desc" },
                ["ko"] = new() { Title = "한국어", Description = "설명" },
                ["KO"] = new() { Title = "중복", Description = "설명" },
                ["bad_code"] = new() { Title = "Bad", Description = "Desc" },
                ["en-GB"] = new() { Title = "British title", Description = "British description" },
            },
        };

        var result = Validate(metadata);

        Assert.Equal(["localizations.EN", "localizations.KO", "localizations.bad_code"], result.Issues.Select(i => i.Field).Order(StringComparer.Ordinal));

        var regionOnly = Validate(TestData.ValidMetadata(workspace) with
        {
            Language = "en",
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["en-GB"] = new() { Title = "British title", Description = "British description" },
            },
        });
        Assert.Empty(regionOnly.Issues);
        var entry = Assert.Single(regionOnly.Request!.Localizations);
        Assert.Equal(("en-GB", "British title", "British description"), (entry.Language, entry.Title, entry.Description));
    }

    [Fact]
    public void Localizations_RequireTitleAndDescriptionAndEnforceLimits()
    {
        var descFile = workspace.WriteText("desc-ko.md", "첫째 줄\r\n둘째 줄\r\n\r\n");
        var emptyFile = workspace.WriteText("empty.md", "   \r\n");

        var valid = Validate(TestData.ValidMetadata(workspace) with
        {
            Language = "en",
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["ko"] = new() { Title = "한국어 제목", DescriptionFile = descFile },
            },
        });
        Assert.Empty(valid.Issues);
        Assert.Equal("첫째 줄\n둘째 줄", Assert.Single(valid.Request!.Localizations).Description);

        // Missing description is an error in both Upload and MetadataFile modes.
        var missingDescription = TestData.ValidMetadata(workspace) with
        {
            Language = "en",
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["ko"] = new() { Title = "제목만 있음" },
            },
        };
        Assert.Contains(Validate(missingDescription, ValidationMode.Upload).Issues, i => i.Field == "localizations.ko.description" && i.Severity == IssueSeverity.Error);
        Assert.Contains(Validate(missingDescription, ValidationMode.MetadataFile).Issues, i => i.Field == "localizations.ko.description" && i.Severity == IssueSeverity.Error);

        // Invalid title, empty description file, mutually exclusive fields, angle brackets, and UTF-8 warning.
        var invalid = Validate(TestData.ValidMetadata(workspace) with
        {
            Language = "en",
            Localizations = new Dictionary<string, LocalizationMetadata>
            {
                ["ko"] = new() { Title = new string('가', 101), DescriptionFile = emptyFile },
                ["ja"] = new() { Title = "a < b", Description = "x", DescriptionFile = descFile },
                ["fr"] = new() { Title = "Valid", Description = "bad > desc" },
                ["zh"] = new() { Title = "Valid", Description = new string('한', 1667) },
            },
        });

        Assert.Contains(invalid.Issues, i => i.Field == "localizations.ko.title" && i.Severity == IssueSeverity.Error);
        Assert.Contains(invalid.Issues, i => i.Field == "localizations.ko.description" && i.Severity == IssueSeverity.Error);
        Assert.Contains(invalid.Issues, i => i.Field == "localizations.ja.title" && i.Severity == IssueSeverity.Error);
        Assert.Contains(invalid.Issues, i => i.Field == "localizations.ja.description" && i.Message.Contains("not both"));
        Assert.Contains(invalid.Issues, i => i.Field == "localizations.fr.description" && i.Message.Contains("< or >"));
        Assert.Contains(invalid.Issues, i => i.Field == "localizations.zh.description" && i.Severity == IssueSeverity.Warning);
    }

    private ValidationResult Validate(VideoMetadata metadata, ValidationMode mode = ValidationMode.Upload) =>
        new MetadataValidator(workspace.Guard, TestData.Clock()).Validate(metadata, mode);
}
