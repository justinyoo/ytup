using System.Net;
using Google;
using Google.Apis.Json;
using Google.Apis.Requests;
using YouTubeUpload.Core.Api;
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

    [Theory]
    [InlineData("thumbnails.set", "forbidden", HttpStatusCode.Forbidden, "verified channel")]
    [InlineData("videos.insert", "quotaExceeded", HttpStatusCode.Forbidden, "quota")]
    [InlineData("captions.insert", "insufficientPermissions", HttpStatusCode.Forbidden, "auth login --force-ssl")]
    [InlineData("videos.insert", "invalidDescription", HttpStatusCode.BadRequest, "shorten it to 5,000 bytes")]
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
