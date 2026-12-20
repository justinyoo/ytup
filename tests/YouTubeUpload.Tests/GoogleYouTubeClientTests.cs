using System.Net;
using Google;
using Google.Apis.Json;
using Google.Apis.Requests;
using YouTubeUpload.Core.Api;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

public sealed class GoogleYouTubeClientTests
{
    [Fact]
    public void StatusSerialization_LeavesUnsetFieldsOutInsteadOfSendingFalse()
    {
        var json = NewtonsoftJsonSerializer.Instance.Serialize(GoogleYouTubeClient.ToApiStatus(new VideoStatusSettings
        {
            PrivacyStatus = "private",
            SelfDeclaredMadeForKids = false,
        }));

        Assert.Contains("\"privacyStatus\":\"private\"", json);
        Assert.Contains("\"selfDeclaredMadeForKids\":false", json);
        Assert.DoesNotContain("embeddable", json);
        Assert.DoesNotContain("publicStatsViewable", json);
        Assert.DoesNotContain("containsSyntheticMedia", json);
        Assert.DoesNotContain("publishAt", json);
        Assert.DoesNotContain("\"madeForKids\"", json);
    }

    [Fact]
    public void StatusSerialization_SendsTheScheduleAsRfc3339()
    {
        var json = NewtonsoftJsonSerializer.Instance.Serialize(GoogleYouTubeClient.ToApiStatus(new VideoStatusSettings
        {
            PrivacyStatus = "private",
            PublishAt = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(9)),
        }));

        Assert.Contains("\"publishAt\":\"2026-12-01T00:00:00Z\"", json);
    }

    [Fact]
    public void BuildInsertPayload_OmitsLocalizationsAndUsesSnippetStatusPartWhenEmpty()
    {
        var (video, part) = GoogleYouTubeClient.BuildInsertPayload(new VideoInsertRequest(
            "Title",
            "Description",
            [],
            null,
            "en",
            "en",
            new VideoStatusSettings { PrivacyStatus = "private" }));

        Assert.Equal("snippet,status", part);
        Assert.Null(video.Localizations);
        Assert.DoesNotContain("localizations", NewtonsoftJsonSerializer.Instance.Serialize(video));
    }

    [Fact]
    public void BuildInsertPayload_IncludesLocalizationsPartAndEntriesWhenProvided()
    {
        var (video, part) = GoogleYouTubeClient.BuildInsertPayload(new VideoInsertRequest(
            "English title",
            "English description",
            [],
            "28",
            "en",
            "en",
            new VideoStatusSettings { PrivacyStatus = "private" },
            [new LocalizedMetadata("ko", "한국어 제목", "한국어 설명")]));

        Assert.Equal("snippet,status,localizations", part);
        var json = NewtonsoftJsonSerializer.Instance.Serialize(video);
        Assert.Contains("\"localizations\"", json);
        Assert.Contains("\"ko\"", json);
        Assert.Contains("\"title\":\"한국어 제목\"", json);
        Assert.Contains("\"description\":\"한국어 설명\"", json);
    }

    [Fact]
    public void BuildUpdatePayload_SendsOnlyIncludedPartsAndPreservesAudioLanguageAndClearsEmptyFields()
    {
        var (video, part) = GoogleYouTubeClient.BuildUpdatePayload(new VideoUpdatePayload
        {
            VideoId = "dQw4w9WgXcQ",
            Snippet = new VideoSnippetSettings
            {
                Title = "Updated",
                Description = null,
                Tags = [],
                CategoryId = "28",
                DefaultLanguage = "ko",
                DefaultAudioLanguage = "ko",
            },
        });

        Assert.Equal("snippet", part);
        var json = NewtonsoftJsonSerializer.Instance.Serialize(video);
        Assert.Contains("\"id\":\"dQw4w9WgXcQ\"", json);
        Assert.Contains("\"title\":\"Updated\"", json);
        Assert.Contains("\"description\":\"\"", json);
        Assert.Contains("\"categoryId\":\"28\"", json);
        Assert.Contains("\"defaultAudioLanguage\":\"ko\"", json);
        Assert.DoesNotContain("\"tags\"", json);
        Assert.DoesNotContain("\"status\"", json);
        Assert.DoesNotContain("\"localizations\"", json);
    }

    [Fact]
    public void BuildUpdatePayload_CombinesChangedPartsIntoSingleRequest()
    {
        var (video, part) = GoogleYouTubeClient.BuildUpdatePayload(new VideoUpdatePayload
        {
            VideoId = "dQw4w9WgXcQ",
            Snippet = new VideoSnippetSettings
            {
                Title = "Updated",
                Description = "Desc",
                Tags = ["dotnet"],
                CategoryId = "28",
                DefaultLanguage = "en",
                DefaultAudioLanguage = "en",
            },
            Status = new VideoStatusSettings
            {
                PrivacyStatus = "private",
                Embeddable = true,
                License = "youtube",
                PublicStatsViewable = true,
            },
            Localizations = [new LocalizedMetadata("ko", "한국어", "한국어 설명")],
        });

        Assert.Equal("snippet,status,localizations", part);
        var json = NewtonsoftJsonSerializer.Instance.Serialize(video);
        Assert.Contains("\"privacyStatus\":\"private\"", json);
        Assert.Contains("\"embeddable\":true", json);
        Assert.Contains("\"ko\"", json);
    }

    [Theory]
    [InlineData("thumbnails.set", "forbidden", HttpStatusCode.Forbidden, "verified channel")]
    [InlineData("videos.insert", "quotaExceeded", HttpStatusCode.Forbidden, "quota")]
    [InlineData("captions.insert", "insufficientPermissions", HttpStatusCode.Forbidden, "auth login")]
    [InlineData("videos.insert", "invalidDescription", HttpStatusCode.BadRequest, "shorten it to 5,000 bytes")]
    [InlineData("videos.insert", "defaultLanguageNotSet", HttpStatusCode.BadRequest, "Set language")]
    [InlineData("videos.insert", "localizationValidationError", HttpStatusCode.BadRequest, "Check each localization")]
    [InlineData("videos.update", "UPDATE_TITLE_NOT_ALLOWED_DURING_TEST_AND_COMPARE", HttpStatusCode.BadRequest, "Title Test & Compare")]
    [InlineData("videos.update", "forbiddenPrivacySetting", HttpStatusCode.Forbidden, "forced-private")]
    [InlineData("videos.update", "forbiddenLicenseSetting", HttpStatusCode.Forbidden, "license")]
    [InlineData("videos.update", "invalidVideoMetadata", HttpStatusCode.BadRequest, "language code")]
    [InlineData("playlistItems.delete", "playlistOperationUnsupported", HttpStatusCode.BadRequest, "system playlists")]
    [InlineData("captions.update", "forbidden", HttpStatusCode.Forbidden, "ASR")]
    [InlineData("videos.list", "videoNotFound", HttpStatusCode.NotFound, "signed-in channel")]
    public void Translate_AddsActionableHints(string operation, string reason, HttpStatusCode status, string hint)
    {
        var exception = new GoogleApiException("youtube", "failed")
        {
            HttpStatusCode = status,
            Error = new RequestError { Code = (int)status, Message = "The request failed.", Errors = [new SingleError { Reason = reason, Message = "x" }] },
        };

        var translated = Assert.IsType<YouTubeApiException>(GoogleYouTubeClient.Translate(exception, operation));

        Assert.Equal(reason, translated.Reason);
        Assert.Contains(hint, translated.Message);
        Assert.StartsWith(operation, translated.Message);
    }
}
