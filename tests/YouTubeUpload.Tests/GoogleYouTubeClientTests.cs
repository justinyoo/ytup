using System.Net;
using Google;
using Google.Apis.Json;
using Google.Apis.Requests;
using YouTubeUpload.Core.Api;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Playlists;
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

    [Fact]
    public void BuildPlaylistInsertPayload_OmitsLocalizationsWhenEmptyAndIncludesWhenProvided()
    {
        var (basic, basicPart) = GoogleYouTubeClient.BuildPlaylistInsertPayload(new PlaylistInsertRequest
        {
            Title = "My Playlist",
            Description = "Notes",
            PrivacyStatus = "private",
        });

        Assert.Equal("snippet,status", basicPart);
        Assert.Null(basic.Localizations);
        var basicJson = NewtonsoftJsonSerializer.Instance.Serialize(basic);
        Assert.Contains("\"title\":\"My Playlist\"", basicJson);
        Assert.Contains("\"privacyStatus\":\"private\"", basicJson);
        Assert.DoesNotContain("\"localizations\"", basicJson);

        var (localized, localizedPart) = GoogleYouTubeClient.BuildPlaylistInsertPayload(new PlaylistInsertRequest
        {
            Title = "My Playlist",
            Description = "English",
            PrivacyStatus = "unlisted",
            DefaultLanguage = "en",
            Localizations = [new LocalizedMetadata("ko", "내 재생목록", string.Empty)],
        });

        Assert.Equal("snippet,status,localizations", localizedPart);
        var localizedJson = NewtonsoftJsonSerializer.Instance.Serialize(localized);
        Assert.Contains("\"defaultLanguage\":\"en\"", localizedJson);
        Assert.Contains("\"ko\"", localizedJson);
        Assert.Contains("\"title\":\"내 재생목록\"", localizedJson);
    }

    [Fact]
    public void BuildPlaylistUpdatePayload_AlwaysIncludesSnippetPreservesLocalizationsAndOmitsStatusWhenUnchanged()
    {
        var (preserved, preservedPart) = GoogleYouTubeClient.BuildPlaylistUpdatePayload(new PlaylistUpdatePayload
        {
            PlaylistId = "PL1234567890",
            Title = "Renamed",
            Description = "Kept description",
            DefaultLanguage = "en",
            PrivacyStatus = null,
            Localizations = [new LocalizedMetadata("ko", "한국어 제목", "한국어 설명")],
        });

        Assert.Equal("snippet,localizations", preservedPart);
        var preservedJson = NewtonsoftJsonSerializer.Instance.Serialize(preserved);
        Assert.Contains("\"id\":\"PL1234567890\"", preservedJson);
        Assert.Contains("\"title\":\"Renamed\"", preservedJson);
        Assert.Contains("\"description\":\"Kept description\"", preservedJson);
        Assert.DoesNotContain("\"status\"", preservedJson);
        Assert.Contains("\"localizations\"", preservedJson);

        var (cleared, clearedPart) = GoogleYouTubeClient.BuildPlaylistUpdatePayload(new PlaylistUpdatePayload
        {
            PlaylistId = "PL1234567890",
            Title = "Renamed",
            Description = null,
            DefaultLanguage = null,
            PrivacyStatus = "public",
            Localizations = null,
        });

        Assert.Equal("snippet,status", clearedPart);
        var clearedJson = NewtonsoftJsonSerializer.Instance.Serialize(cleared);
        Assert.Contains("\"description\":\"\"", clearedJson);
        Assert.Contains("\"privacyStatus\":\"public\"", clearedJson);
        Assert.DoesNotContain("\"localizations\"", clearedJson);
        Assert.DoesNotContain("\"defaultLanguage\"", clearedJson);
    }

    [Fact]
    public void BuildPlaylistItemPayloads_SetPositionAndSnippetOnlyToPreserveItemNotes()
    {
        var (insertItem, insertPart) = GoogleYouTubeClient.BuildPlaylistItemInsertPayload("PL1234567890", "dQw4w9WgXcQ", 0);
        Assert.Equal("snippet", insertPart);
        var insertJson = NewtonsoftJsonSerializer.Instance.Serialize(insertItem);
        Assert.Contains("\"playlistId\":\"PL1234567890\"", insertJson);
        Assert.Contains("\"videoId\":\"dQw4w9WgXcQ\"", insertJson);
        Assert.Contains("\"position\":0", insertJson);

        var (updateItem, updatePart) = GoogleYouTubeClient.BuildPlaylistItemUpdatePayload("UEx123", "PL1234567890", "dQw4w9WgXcQ", 2);
        Assert.Equal("snippet", updatePart);
        var updateJson = NewtonsoftJsonSerializer.Instance.Serialize(updateItem);
        Assert.Contains("\"id\":\"UEx123\"", updateJson);
        Assert.Contains("\"position\":2", updateJson);
        Assert.DoesNotContain("\"contentDetails\"", updateJson);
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
    [InlineData("playlists.update", "playlistOperationUnsupported", HttpStatusCode.BadRequest, "standard user playlists")]
    [InlineData("playlists.update", "playlistForbidden", HttpStatusCode.Forbidden, "signed-in channel")]
    [InlineData("playlistItems.delete", "playlistItemNotFound", HttpStatusCode.NotFound, "playlist item ID")]
    [InlineData("playlistItems.insert", "playlistContainsMaximumNumberOfVideos", HttpStatusCode.Forbidden, "5,000")]
    [InlineData("playlistItems.update", "manualSortRequired", HttpStatusCode.BadRequest, "Manual in YouTube Studio")]
    [InlineData("playlistItems.update", "playlistItemsNotAccessible", HttpStatusCode.Forbidden, "Manual in YouTube Studio")]
    [InlineData("playlistItems.insert", "videoNotFound", HttpStatusCode.NotFound, "exists and is accessible")]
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
