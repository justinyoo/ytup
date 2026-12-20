using System.Globalization;
using System.Net;
using Google;
using Google.Apis.Services;
using Google.Apis.Upload;
using Google.Apis.YouTube.v3;
using Google.Apis.YouTube.v3.Data;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Core.Api;

/// <summary><see cref="IYouTubeClient"/> on top of the Google.Apis.YouTube.v3 client library.</summary>
public sealed class GoogleYouTubeClient(YouTubeService service) : IYouTubeClient
{
    /// <summary>A multiple of 256 KB; a failed chunk is resent, so it is kept moderate.</summary>
    private const int ChunkSize = 8 * 1024 * 1024;

    public static GoogleYouTubeClient Create(Google.Apis.Http.IConfigurableHttpClientInitializer credential)
    {
        var service = new YouTubeService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = $"{AppInfo.Name}/{AppInfo.Version}",
            GZipEnabled = true,
        });

        // Each upload chunk is one request; the default 100-second timeout is too short on slow connections.
        service.HttpClient.Timeout = TimeSpan.FromMinutes(10);
        return new GoogleYouTubeClient(service);
    }

    public async Task<ChannelInfo?> GetMyChannelAsync(CancellationToken cancellationToken)
    {
        var list = service.Channels.List("snippet");
        list.Mine = true;
        var response = await ExecuteAsync(() => list.ExecuteAsync(cancellationToken), "channels.list").ConfigureAwait(false);
        var channel = response.Items?.FirstOrDefault();
        if (channel is null || string.IsNullOrWhiteSpace(channel.Id))
        {
            return null;
        }

        var title = string.IsNullOrWhiteSpace(channel.Snippet?.Title) ? channel.Id : channel.Snippet.Title;
        var handle = string.IsNullOrWhiteSpace(channel.Snippet?.CustomUrl) ? null : channel.Snippet.CustomUrl;
        return new ChannelInfo(channel.Id, title, handle);
    }

    public async Task<VideoInsertResult> InsertVideoAsync(
        VideoInsertRequest request,
        Stream content,
        Uri? resumeSessionUri,
        Action<Uri> onSessionStarted,
        IProgress<long> progress,
        CancellationToken cancellationToken)
    {
        var (video, part) = BuildInsertPayload(request);

        var upload = service.Videos.Insert(video, part, content, "video/*");
        upload.ChunkSize = ChunkSize;

        Video? uploaded = null;
        upload.UploadSessionData += session => onSessionStarted(session.UploadUri);
        upload.ProgressChanged += p => progress.Report(p.BytesSent);
        upload.ResponseReceived += response => uploaded = response;

        var result = resumeSessionUri is null
            ? await upload.UploadAsync(cancellationToken).ConfigureAwait(false)
            : await upload.ResumeAsync(resumeSessionUri, cancellationToken).ConfigureAwait(false);

        if (result.Status == UploadStatus.Failed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (resumeSessionUri is not null && result.Exception is GoogleApiException { HttpStatusCode: HttpStatusCode.NotFound or HttpStatusCode.Gone })
            {
                throw new UploadSessionExpiredException("The upload session has expired.");
            }

            throw Translate(result.Exception, "videos.insert");
        }

        var videoId = uploaded?.Id ?? throw new YouTubeApiException("YouTube didn't return the new video's ID.", null, null);
        return new VideoInsertResult(videoId, uploaded.Snippet?.ChannelId, uploaded.Snippet?.ChannelTitle);
    }

    public async Task SetThumbnailAsync(string videoId, Stream content, string contentType, CancellationToken cancellationToken)
    {
        var upload = service.Thumbnails.Set(videoId, content, contentType);
        var result = await upload.UploadAsync(cancellationToken).ConfigureAwait(false);
        if (result.Status == UploadStatus.Failed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw Translate(result.Exception, "thumbnails.set");
        }
    }

    public async Task InsertCaptionAsync(string videoId, string language, string? name, Stream content, CancellationToken cancellationToken)
    {
        var caption = new Caption
        {
            Snippet = new CaptionSnippet
            {
                VideoId = videoId,
                Language = language,
                Name = name ?? string.Empty,
                IsDraft = false,
            },
        };

        var upload = service.Captions.Insert(caption, "snippet", content, "application/octet-stream");
        var result = await upload.UploadAsync(cancellationToken).ConfigureAwait(false);
        if (result.Status == UploadStatus.Failed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw Translate(result.Exception, "captions.insert");
        }
    }

    public async Task InsertPlaylistItemAsync(string playlistId, string videoId, CancellationToken cancellationToken)
    {
        var item = new PlaylistItem
        {
            Snippet = new PlaylistItemSnippet
            {
                PlaylistId = playlistId,
                ResourceId = new ResourceId { Kind = "youtube#video", VideoId = videoId },
            },
        };

        await ExecuteAsync(() => service.PlaylistItems.Insert(item, "snippet").ExecuteAsync(cancellationToken), "playlistItems.insert").ConfigureAwait(false);
    }

    public async Task<VideoStatusSettings> GetVideoStatusAsync(string videoId, CancellationToken cancellationToken)
    {
        var list = service.Videos.List("status");
        list.Id = videoId;
        var response = await ExecuteAsync(() => list.ExecuteAsync(cancellationToken), "videos.list").ConfigureAwait(false);
        var status = response.Items?.FirstOrDefault()?.Status
            ?? throw new YouTubeApiException($"YouTube didn't find the video {videoId}.", "videoNotFound", 404);

        return new VideoStatusSettings
        {
            PrivacyStatus = status.PrivacyStatus ?? "private",
            PublishAt = status.PublishAtDateTimeOffset,
            Embeddable = status.Embeddable,
            License = status.License,
            PublicStatsViewable = status.PublicStatsViewable,
            SelfDeclaredMadeForKids = status.SelfDeclaredMadeForKids,
            ContainsSyntheticMedia = status.ContainsSyntheticMedia,
        };
    }

    public async Task UpdateVideoStatusAsync(string videoId, VideoStatusSettings status, CancellationToken cancellationToken)
    {
        var video = new Video { Id = videoId, Status = ToApiStatus(status) };
        await ExecuteAsync(() => service.Videos.Update(video, "status").ExecuteAsync(cancellationToken), "videos.update").ConfigureAwait(false);
    }

    internal static (Video Video, string Part) BuildInsertPayload(VideoInsertRequest request)
    {
        var hasLocalizations = request.Localizations is { Count: > 0 };
        var video = new Video
        {
            Snippet = new VideoSnippet
            {
                Title = request.Title,
                Description = request.Description,
                Tags = request.Tags.Count > 0 ? [.. request.Tags] : null,
                CategoryId = request.CategoryId,
                DefaultLanguage = request.DefaultLanguage,
                DefaultAudioLanguage = request.DefaultAudioLanguage,
            },
            Status = ToApiStatus(request.Status),
            Localizations = hasLocalizations
                ? request.Localizations!.ToDictionary(
                    entry => entry.Language,
                    entry => new VideoLocalization { Title = entry.Title, Description = entry.Description },
                    StringComparer.Ordinal)
                : null,
        };

        return (video, hasLocalizations ? "snippet,status,localizations" : "snippet,status");
    }

    /// <summary>Only set fields are serialized; the client library omits nulls, so unset booleans are never sent as false.</summary>
    internal static VideoStatus ToApiStatus(VideoStatusSettings settings) => new()
    {
        PrivacyStatus = settings.PrivacyStatus,

        // The library would format the offset as "+09"; send unambiguous RFC 3339 UTC instead.
        PublishAtRaw = settings.PublishAt?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
        Embeddable = settings.Embeddable,
        License = settings.License,
        PublicStatsViewable = settings.PublicStatsViewable,
        SelfDeclaredMadeForKids = settings.SelfDeclaredMadeForKids,
        ContainsSyntheticMedia = settings.ContainsSyntheticMedia,
    };

    private static async Task<T> ExecuteAsync<T>(Func<Task<T>> call, string operation)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (GoogleApiException ex)
        {
            throw Translate(ex, operation);
        }
    }

    internal static Exception Translate(Exception? exception, string operation)
    {
        if (exception is not GoogleApiException api)
        {
            return exception is null
                ? new YouTubeApiException($"{operation} failed.", null, null)
                : new YouTubeApiException($"{operation} failed: {SecretRedactor.Redact(exception.Message)}", null, null, exception);
        }

        var reason = api.Error?.Errors?.FirstOrDefault()?.Reason;
        var detail = api.Error?.Message ?? api.Error?.Errors?.FirstOrDefault()?.Message;
        var status = (int)api.HttpStatusCode;

        var hint = (reason, operation) switch
        {
            ("quotaExceeded" or "dailyLimitExceeded" or "rateLimitExceeded" or "userRateLimitExceeded", _) =>
                " The YouTube Data API quota is used up for now (videos.insert has its own daily limit). Try again after the quota resets; saved progress lets you resume.",
            ("uploadLimitExceeded", _) => " The channel has reached its upload limit for now.",
            ("insufficientPermissions" or "ACCESS_TOKEN_SCOPE_INSUFFICIENT", _) =>
                $" The sign-in lacks a needed permission. Run '{AppInfo.Name} auth login'.",
            (_, "thumbnails.set") when status == 403 =>
                " Custom thumbnails need a verified channel (https://www.youtube.com/verify). Verify the channel, or remove the thumbnail and run the command again.",
            ("playlistNotFound", _) => " Check the playlist ID and that the playlist belongs to the signed-in channel.",
            ("captionExists", _) => " A caption track with this language and name already exists on the video.",
            ("invalidPublishAt", _) => " The scheduled time must be in the future.",
            ("invalidDescription", _) => string.Create(CultureInfo.InvariantCulture,
                $" YouTube documents a limit of {MetadataLimits.DescriptionMaxCharacters:N0} characters, but its older API documentation said {MetadataLimits.DescriptionMaxUtf8Bytes:N0} bytes. " +
                $"If the description has many non-ASCII characters, shorten it to {MetadataLimits.DescriptionMaxUtf8Bytes:N0} bytes in UTF-8."),
            ("defaultLanguageNotSet" or "defaultLanguageNotSetError", _) =>
                " Set language (--language or \"language\" in JSON) when using localizations.",
            ("localizationValidationError", _) =>
                " Check each localization's language code, title, and description.",
            ("videoNotFound", _) => " The video may have been deleted. Run the command again with --restart to upload it again.",
            _ => string.Empty,
        };

        var message = $"{operation} failed ({status}{(reason is null ? string.Empty : $" {reason}")}): {SecretRedactor.Redact(detail ?? api.Message)}{hint}";
        return new YouTubeApiException(message, reason, status, api);
    }
}
