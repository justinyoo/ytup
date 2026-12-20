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

    [Theory]
    [InlineData("thumbnails.set", "forbidden", HttpStatusCode.Forbidden, "verified channel")]
    [InlineData("videos.insert", "quotaExceeded", HttpStatusCode.Forbidden, "quota")]
    [InlineData("captions.insert", "insufficientPermissions", HttpStatusCode.Forbidden, "auth login")]
    [InlineData("videos.insert", "invalidDescription", HttpStatusCode.BadRequest, "shorten it to 5,000 bytes")]
    [InlineData("videos.insert", "defaultLanguageNotSet", HttpStatusCode.BadRequest, "Set language")]
    [InlineData("videos.insert", "localizationValidationError", HttpStatusCode.BadRequest, "Check each localization")]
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
