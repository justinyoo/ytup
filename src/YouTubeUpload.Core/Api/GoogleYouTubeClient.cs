using System.Globalization;
using System.Net;
using Google;
using Google.Apis.Services;
using Google.Apis.Upload;
using Google.Apis.YouTube.v3;
using Google.Apis.YouTube.v3.Data;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Playlists;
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

    public async Task<VideoDetails> GetVideoAsync(string videoId, CancellationToken cancellationToken)
    {
        var list = service.Videos.List("snippet,status,localizations");
        list.Id = videoId;
        var response = await ExecuteAsync(() => list.ExecuteAsync(cancellationToken), "videos.list").ConfigureAwait(false);
        var video = response.Items?.FirstOrDefault()
            ?? throw new YouTubeApiException(
                $"YouTube didn't find the video {videoId}. Check the video ID and that the video belongs to the signed-in channel.",
                "videoNotFound",
                404);

        var snippet = video.Snippet ?? new VideoSnippet();
        var status = video.Status ?? new VideoStatus();
        var localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal);
        if (video.Localizations is not null)
        {
            foreach (var (lang, entry) in video.Localizations)
            {
                if (string.IsNullOrWhiteSpace(lang) || entry is null)
                {
                    continue;
                }

                localizations[lang] = new LocalizedMetadata(
                    lang,
                    entry.Title ?? string.Empty,
                    MetadataValidator.NormalizeText(entry.Description ?? string.Empty));
            }
        }

        return new VideoDetails
        {
            VideoId = string.IsNullOrWhiteSpace(video.Id) ? videoId : video.Id,
            ChannelId = string.IsNullOrWhiteSpace(snippet.ChannelId) ? null : snippet.ChannelId,
            ChannelTitle = string.IsNullOrWhiteSpace(snippet.ChannelTitle) ? null : snippet.ChannelTitle,
            Snippet = new VideoSnippetSettings
            {
                Title = snippet.Title ?? string.Empty,
                Description = string.IsNullOrEmpty(snippet.Description) ? null : MetadataValidator.NormalizeText(snippet.Description),
                Tags = snippet.Tags?.Where(tag => !string.IsNullOrWhiteSpace(tag)).ToList() ?? [],
                CategoryId = string.IsNullOrWhiteSpace(snippet.CategoryId) ? "22" : snippet.CategoryId,
                DefaultLanguage = string.IsNullOrWhiteSpace(snippet.DefaultLanguage) ? null : snippet.DefaultLanguage,
                DefaultAudioLanguage = string.IsNullOrWhiteSpace(snippet.DefaultAudioLanguage) ? null : snippet.DefaultAudioLanguage,
            },
            Status = new VideoStatusSettings
            {
                PrivacyStatus = status.PrivacyStatus ?? "private",
                PublishAt = status.PublishAtDateTimeOffset,
                Embeddable = status.Embeddable,
                License = status.License,
                PublicStatsViewable = status.PublicStatsViewable,
                SelfDeclaredMadeForKids = status.SelfDeclaredMadeForKids,
                ContainsSyntheticMedia = status.ContainsSyntheticMedia,
            },
            Localizations = localizations,
        };
    }

    public async Task UpdateVideoAsync(VideoUpdatePayload payload, CancellationToken cancellationToken)
    {
        var (video, part) = BuildUpdatePayload(payload);
        await ExecuteAsync(() => service.Videos.Update(video, part).ExecuteAsync(cancellationToken), "videos.update").ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ExistingCaptionTrack>> ListCaptionsAsync(string videoId, CancellationToken cancellationToken)
    {
        var list = service.Captions.List("snippet", videoId);
        var response = await ExecuteAsync(() => list.ExecuteAsync(cancellationToken), "captions.list").ConfigureAwait(false);
        var tracks = new List<ExistingCaptionTrack>();
        foreach (var item in response.Items ?? [])
        {
            if (string.IsNullOrWhiteSpace(item.Id) || item.Snippet is null || string.IsNullOrWhiteSpace(item.Snippet.Language))
            {
                continue;
            }

            tracks.Add(new ExistingCaptionTrack(
                item.Id,
                item.Snippet.Language.Trim(),
                string.IsNullOrWhiteSpace(item.Snippet.Name) ? null : item.Snippet.Name.Trim(),
                item.Snippet.TrackKind,
                item.Snippet.IsDraft ?? false));
        }

        return tracks;
    }

    public async Task UpdateCaptionAsync(string captionId, Stream content, CancellationToken cancellationToken)
    {
        var caption = new Caption { Id = captionId };
        var upload = service.Captions.Update(caption, "snippet", content, "application/octet-stream");
        var result = await upload.UploadAsync(cancellationToken).ConfigureAwait(false);
        if (result.Status == UploadStatus.Failed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw Translate(result.Exception, "captions.update");
        }
    }

    public async Task<IReadOnlyList<ExistingPlaylistItem>> ListPlaylistItemsAsync(string playlistId, string videoId, CancellationToken cancellationToken)
    {
        var items = new List<ExistingPlaylistItem>();
        string? pageToken = null;

        do
        {
            var list = service.PlaylistItems.List("id,snippet");
            list.PlaylistId = playlistId;
            list.VideoId = videoId;
            list.MaxResults = 50;
            list.PageToken = pageToken;

            var response = await ExecuteAsync(() => list.ExecuteAsync(cancellationToken), "playlistItems.list").ConfigureAwait(false);
            foreach (var item in response.Items ?? [])
            {
                if (string.IsNullOrWhiteSpace(item.Id))
                {
                    continue;
                }

                items.Add(new ExistingPlaylistItem(
                    item.Id,
                    item.Snippet?.PlaylistId ?? playlistId,
                    item.Snippet?.ResourceId?.VideoId ?? videoId));
            }

            pageToken = response.NextPageToken;
        }
        while (!string.IsNullOrEmpty(pageToken));

        return items;
    }

    public async Task DeletePlaylistItemAsync(string playlistItemId, CancellationToken cancellationToken) =>
        await ExecuteAsync(() => service.PlaylistItems.Delete(playlistItemId).ExecuteAsync(cancellationToken), "playlistItems.delete").ConfigureAwait(false);

    public async Task<PlaylistListResult> ListMyPlaylistsAsync(int? maxItems, CancellationToken cancellationToken)
    {
        var items = new List<PlaylistDetails>();
        var apiCalls = 0;
        string? pageToken = null;

        do
        {
            var remaining = maxItems is { } limit ? Math.Min(50, limit - items.Count) : 50;
            if (remaining <= 0)
            {
                break;
            }

            var list = service.Playlists.List("id,snippet,status,contentDetails,localizations");
            list.Mine = true;
            list.MaxResults = remaining;
            list.PageToken = pageToken;

            apiCalls++;
            var response = await ExecuteAsync(() => list.ExecuteAsync(cancellationToken), "playlists.list").ConfigureAwait(false);
            foreach (var playlist in response.Items ?? [])
            {
                if (string.IsNullOrWhiteSpace(playlist.Id))
                {
                    continue;
                }

                items.Add(MapPlaylistDetails(playlist, playlist.Id));
                if (maxItems is { } cap && items.Count >= cap)
                {
                    break;
                }
            }

            pageToken = response.NextPageToken;
        }
        while (!string.IsNullOrEmpty(pageToken) && (maxItems is null || items.Count < maxItems));

        return new PlaylistListResult(items, apiCalls);
    }

    public async Task<PlaylistDetails> GetPlaylistAsync(string playlistId, CancellationToken cancellationToken)
    {
        var list = service.Playlists.List("id,snippet,status,contentDetails,localizations");
        list.Id = playlistId;
        var response = await ExecuteAsync(() => list.ExecuteAsync(cancellationToken), "playlists.list").ConfigureAwait(false);
        var playlist = response.Items?.FirstOrDefault()
            ?? throw new YouTubeApiException(
                $"YouTube didn't find the playlist {playlistId}. Check the playlist ID and that the playlist is accessible to the signed-in channel.",
                "playlistNotFound",
                404);

        return MapPlaylistDetails(playlist, playlistId);
    }

    public async Task<PlaylistDetails> InsertPlaylistAsync(PlaylistInsertRequest request, CancellationToken cancellationToken)
    {
        var (playlist, part) = BuildPlaylistInsertPayload(request);
        var created = await ExecuteAsync(() => service.Playlists.Insert(playlist, part).ExecuteAsync(cancellationToken), "playlists.insert").ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(created?.Id))
        {
            throw new YouTubeApiException("YouTube didn't return the new playlist's ID.", null, null);
        }

        return MapPlaylistDetails(created, created.Id);
    }

    public async Task<PlaylistDetails> UpdatePlaylistAsync(PlaylistUpdatePayload payload, CancellationToken cancellationToken)
    {
        var (playlist, part) = BuildPlaylistUpdatePayload(payload);
        var updated = await ExecuteAsync(() => service.Playlists.Update(playlist, part).ExecuteAsync(cancellationToken), "playlists.update").ConfigureAwait(false);
        return updated is null
            ? new PlaylistDetails
            {
                PlaylistId = payload.PlaylistId,
                Title = payload.Title,
                Description = string.IsNullOrEmpty(payload.Description) ? null : payload.Description,
                PrivacyStatus = payload.PrivacyStatus ?? "private",
                DefaultLanguage = payload.DefaultLanguage,
            }
            : MapPlaylistDetails(updated, payload.PlaylistId);
    }

    public async Task<PlaylistItemListResult> ListAllPlaylistItemsAsync(string playlistId, int? maxItems, CancellationToken cancellationToken)
    {
        var items = new List<PlaylistItemDetails>();
        var apiCalls = 0;
        string? pageToken = null;

        do
        {
            var remaining = maxItems is { } limit ? Math.Min(50, limit - items.Count) : 50;
            if (remaining <= 0)
            {
                break;
            }

            var list = service.PlaylistItems.List("id,snippet,contentDetails,status");
            list.PlaylistId = playlistId;
            list.MaxResults = remaining;
            list.PageToken = pageToken;

            apiCalls++;
            var response = await ExecuteAsync(() => list.ExecuteAsync(cancellationToken), "playlistItems.list").ConfigureAwait(false);
            foreach (var item in response.Items ?? [])
            {
                if (string.IsNullOrWhiteSpace(item.Id))
                {
                    continue;
                }

                items.Add(MapPlaylistItemDetails(item, playlistId));
                if (maxItems is { } cap && items.Count >= cap)
                {
                    break;
                }
            }

            pageToken = response.NextPageToken;
        }
        while (!string.IsNullOrEmpty(pageToken) && (maxItems is null || items.Count < maxItems));

        return new PlaylistItemListResult(items, apiCalls);
    }

    public async Task<PlaylistItemListResult> GetPlaylistItemsByIdAsync(IReadOnlyList<string> itemIds, CancellationToken cancellationToken)
    {
        if (itemIds.Count == 0)
        {
            return new PlaylistItemListResult([], 0);
        }

        var items = new List<PlaylistItemDetails>();
        var apiCalls = 0;
        foreach (var batch in itemIds.Chunk(50))
        {
            var list = service.PlaylistItems.List("id,snippet,contentDetails,status");
            list.Id = string.Join(',', batch);
            list.MaxResults = batch.Length;

            apiCalls++;
            var response = await ExecuteAsync(() => list.ExecuteAsync(cancellationToken), "playlistItems.list").ConfigureAwait(false);
            foreach (var item in response.Items ?? [])
            {
                if (string.IsNullOrWhiteSpace(item.Id))
                {
                    continue;
                }

                items.Add(MapPlaylistItemDetails(item, item.Snippet?.PlaylistId ?? string.Empty));
            }
        }

        return new PlaylistItemListResult(items, apiCalls);
    }

    public async Task<PlaylistItemDetails> InsertPlaylistItemAsync(
        string playlistId,
        string videoId,
        int? zeroBasedPosition,
        CancellationToken cancellationToken)
    {
        var (item, part) = BuildPlaylistItemInsertPayload(playlistId, videoId, zeroBasedPosition);
        var created = await ExecuteAsync(() => service.PlaylistItems.Insert(item, part).ExecuteAsync(cancellationToken), "playlistItems.insert").ConfigureAwait(false);
        return created is null
            ? new PlaylistItemDetails
            {
                ItemId = string.Empty,
                PlaylistId = playlistId,
                VideoId = videoId,
                ZeroBasedPosition = zeroBasedPosition ?? 0,
            }
            : MapPlaylistItemDetails(created, playlistId);
    }

    public async Task<PlaylistItemDetails> UpdatePlaylistItemPositionAsync(
        string playlistItemId,
        string playlistId,
        string videoId,
        int zeroBasedPosition,
        CancellationToken cancellationToken)
    {
        var (item, part) = BuildPlaylistItemUpdatePayload(playlistItemId, playlistId, videoId, zeroBasedPosition);
        var updated = await ExecuteAsync(() => service.PlaylistItems.Update(item, part).ExecuteAsync(cancellationToken), "playlistItems.update").ConfigureAwait(false);
        return updated is null
            ? new PlaylistItemDetails
            {
                ItemId = playlistItemId,
                PlaylistId = playlistId,
                VideoId = videoId,
                ZeroBasedPosition = zeroBasedPosition,
            }
            : MapPlaylistItemDetails(updated, playlistId);
    }

    internal static (Playlist Playlist, string Part) BuildPlaylistInsertPayload(PlaylistInsertRequest request)
    {
        var hasLocalizations = request.Localizations is { Count: > 0 };
        var playlist = new Playlist
        {
            Snippet = new PlaylistSnippet
            {
                Title = request.Title,
                Description = request.Description,
                DefaultLanguage = request.DefaultLanguage,
            },
            Status = new PlaylistStatus
            {
                PrivacyStatus = request.PrivacyStatus,
            },
            Localizations = hasLocalizations
                ? request.Localizations!.ToDictionary(
                    entry => entry.Language,
                    entry => new PlaylistLocalization { Title = entry.Title, Description = entry.Description },
                    StringComparer.Ordinal)
                : null,
        };

        return (playlist, hasLocalizations ? "snippet,status,localizations" : "snippet,status");
    }

    internal static (Playlist Playlist, string Part) BuildPlaylistUpdatePayload(PlaylistUpdatePayload payload)
    {
        var parts = new List<string>(3) { "snippet" };
        var playlist = new Playlist
        {
            Id = payload.PlaylistId,
            Snippet = new PlaylistSnippet
            {
                Title = payload.Title,
                Description = payload.Description ?? string.Empty,
                DefaultLanguage = payload.DefaultLanguage,
            },
        };

        if (!string.IsNullOrWhiteSpace(payload.PrivacyStatus))
        {
            parts.Add("status");
            playlist.Status = new PlaylistStatus
            {
                PrivacyStatus = payload.PrivacyStatus,
            };
        }

        if (payload.Localizations is { Count: > 0 } localizations)
        {
            parts.Add("localizations");
            playlist.Localizations = localizations.ToDictionary(
                entry => entry.Language,
                entry => new PlaylistLocalization { Title = entry.Title, Description = entry.Description },
                StringComparer.Ordinal);
        }

        return (playlist, string.Join(',', parts));
    }

    internal static (PlaylistItem Item, string Part) BuildPlaylistItemInsertPayload(string playlistId, string videoId, int? zeroBasedPosition) =>
        (new PlaylistItem
        {
            Snippet = new PlaylistItemSnippet
            {
                PlaylistId = playlistId,
                Position = zeroBasedPosition,
                ResourceId = new ResourceId { Kind = "youtube#video", VideoId = videoId },
            },
        }, "snippet");

    internal static (PlaylistItem Item, string Part) BuildPlaylistItemUpdatePayload(
        string playlistItemId,
        string playlistId,
        string videoId,
        int zeroBasedPosition) =>
        (new PlaylistItem
        {
            Id = playlistItemId,
            Snippet = new PlaylistItemSnippet
            {
                PlaylistId = playlistId,
                Position = zeroBasedPosition,
                ResourceId = new ResourceId { Kind = "youtube#video", VideoId = videoId },
            },
        }, "snippet");

    private static PlaylistDetails MapPlaylistDetails(Playlist playlist, string fallbackPlaylistId)
    {
        var snippet = playlist.Snippet ?? new PlaylistSnippet();
        var status = playlist.Status ?? new PlaylistStatus();
        var localizations = new Dictionary<string, LocalizedMetadata>(StringComparer.Ordinal);
        if (playlist.Localizations is not null)
        {
            foreach (var (lang, entry) in playlist.Localizations)
            {
                if (string.IsNullOrWhiteSpace(lang) || entry is null)
                {
                    continue;
                }

                localizations[lang] = new LocalizedMetadata(
                    lang,
                    entry.Title ?? string.Empty,
                    MetadataValidator.NormalizeText(entry.Description ?? string.Empty));
            }
        }

        return new PlaylistDetails
        {
            PlaylistId = string.IsNullOrWhiteSpace(playlist.Id) ? fallbackPlaylistId : playlist.Id,
            ChannelId = string.IsNullOrWhiteSpace(snippet.ChannelId) ? null : snippet.ChannelId,
            ChannelTitle = string.IsNullOrWhiteSpace(snippet.ChannelTitle) ? null : snippet.ChannelTitle,
            Title = snippet.Title ?? string.Empty,
            Description = string.IsNullOrEmpty(snippet.Description) ? null : MetadataValidator.NormalizeText(snippet.Description),
            PrivacyStatus = string.IsNullOrWhiteSpace(status.PrivacyStatus) ? "private" : status.PrivacyStatus,
            DefaultLanguage = string.IsNullOrWhiteSpace(snippet.DefaultLanguage) ? null : snippet.DefaultLanguage,
            ItemCount = (int)Math.Clamp(playlist.ContentDetails?.ItemCount ?? 0L, 0L, int.MaxValue),
            PublishedAt = snippet.PublishedAtDateTimeOffset,
            Localizations = localizations,
        };
    }

    private static PlaylistItemDetails MapPlaylistItemDetails(PlaylistItem item, string fallbackPlaylistId)
    {
        var snippet = item.Snippet ?? new PlaylistItemSnippet();
        var videoId = snippet.ResourceId?.VideoId ?? item.ContentDetails?.VideoId ?? string.Empty;
        return new PlaylistItemDetails
        {
            ItemId = item.Id ?? string.Empty,
            PlaylistId = string.IsNullOrWhiteSpace(snippet.PlaylistId) ? fallbackPlaylistId : snippet.PlaylistId,
            VideoId = videoId,
            ZeroBasedPosition = (int)Math.Clamp(snippet.Position ?? 0L, 0L, int.MaxValue),
            Title = string.IsNullOrWhiteSpace(snippet.Title) ? null : snippet.Title,
            VideoOwnerChannelId = string.IsNullOrWhiteSpace(snippet.VideoOwnerChannelId) ? null : snippet.VideoOwnerChannelId,
            VideoOwnerChannelTitle = string.IsNullOrWhiteSpace(snippet.VideoOwnerChannelTitle) ? null : snippet.VideoOwnerChannelTitle,
            PrivacyStatus = string.IsNullOrWhiteSpace(item.Status?.PrivacyStatus) ? null : item.Status.PrivacyStatus,
            AddedAt = snippet.PublishedAtDateTimeOffset,
            VideoPublishedAt = item.ContentDetails?.VideoPublishedAtDateTimeOffset,
        };
    }

    internal static (Video Video, string Part) BuildUpdatePayload(VideoUpdatePayload payload)
    {
        var parts = new List<string>(3);
        var video = new Video { Id = payload.VideoId };

        if (payload.Snippet is { } snippet)
        {
            parts.Add("snippet");
            video.Snippet = new VideoSnippet
            {
                Title = snippet.Title,
                Description = snippet.Description ?? string.Empty,
                Tags = snippet.Tags.Count > 0 ? [.. snippet.Tags] : null,
                CategoryId = snippet.CategoryId,
                DefaultLanguage = snippet.DefaultLanguage,
                DefaultAudioLanguage = snippet.DefaultAudioLanguage,
            };
        }

        if (payload.Status is { } status)
        {
            parts.Add("status");
            video.Status = ToApiStatus(status);
        }

        if (payload.Localizations is { Count: > 0 } localizations)
        {
            parts.Add("localizations");
            video.Localizations = localizations.ToDictionary(
                entry => entry.Language,
                entry => new VideoLocalization { Title = entry.Title, Description = entry.Description },
                StringComparer.Ordinal);
        }

        if (parts.Count == 0)
        {
            throw new InvalidOperationException("At least one part must be included in a videos.update request.");
        }

        return (video, string.Join(',', parts));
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
            ("playlistForbidden", _) => " Check that the playlist belongs to the signed-in channel and your sign-in has permission to edit it.",
            ("playlistItemNotFound", _) => " Check the playlist item ID; it may have already been removed from the playlist.",
            ("playlistContainsMaximumNumberOfVideos", _) => " The playlist has reached YouTube's maximum number of videos (5,000).",
            ("manualSortRequired", _) => " Set the playlist's ordering to Manual in YouTube Studio before setting or changing video positions.",
            ("playlistItemsNotAccessible", "playlistItems.update" or "playlistItems.insert") =>
                " Check permissions, the target position, and that the playlist's ordering is set to Manual in YouTube Studio.",
            ("playlistOperationUnsupported", "playlists.update") =>
                " Only standard user playlists can be updated; system playlists (such as uploaded videos) can't be modified.",
            ("playlistOperationUnsupported", _) => " Items can't be removed from system playlists such as the channel's uploaded videos playlist.",
            ("captionExists", _) => " A caption track with this language and name already exists on the video.",
            (_, "captions.update") when status == 403 =>
                " Automatic (ASR) caption tracks can't be replaced, and you need permission to edit this video's captions.",
            ("UPDATE_TITLE_NOT_ALLOWED_DURING_TEST_AND_COMPARE", _) =>
                " YouTube blocks title changes while a Title Test & Compare experiment is active on this video. End the experiment in YouTube Studio first.",
            ("forbiddenPrivacySetting", _) =>
                " YouTube rejected the privacy setting for this video (for example, a forced-private or members-only video, or temporary channel restrictions).",
            ("forbiddenLicenseSetting", _) =>
                " YouTube doesn't allow changing the license setting for this video.",
            ("invalidPublishAt", _) => " The scheduled time must be in the future.",
            ("invalidDescription", _) => string.Create(CultureInfo.InvariantCulture,
                $" YouTube documents a limit of {MetadataLimits.DescriptionMaxCharacters:N0} characters, but its older API documentation said {MetadataLimits.DescriptionMaxUtf8Bytes:N0} bytes. " +
                $"If the description has many non-ASCII characters, shorten it to {MetadataLimits.DescriptionMaxUtf8Bytes:N0} bytes in UTF-8."),
            ("defaultLanguageNotSet" or "defaultLanguageNotSetError", _) =>
                " Set language (--language or \"language\" in JSON) when using localizations.",
            ("localizationValidationError", _) =>
                " Check each localization's language code, title, and description.",
            ("invalidVideoMetadata", _) =>
                " Check the language code and each localization's language code, title, and description.",
            ("videoNotFound", "videos.list" or "videos.update" or "captions.list") =>
                " Check the video ID and that the video belongs to the signed-in channel.",
            ("videoNotFound", "playlistItems.insert" or "playlistItems.update") =>
                " Check the video ID and that the video exists and is accessible.",
            ("videoNotFound", _) => " The video may have been deleted. Run the command again with --restart to upload it again.",
            _ => string.Empty,
        };

        var message = $"{operation} failed ({status}{(reason is null ? string.Empty : $" {reason}")}): {SecretRedactor.Redact(detail ?? api.Message)}{hint}";
        return new YouTubeApiException(message, reason, status, api);
    }
}
