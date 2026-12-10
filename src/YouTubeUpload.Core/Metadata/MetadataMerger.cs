namespace YouTubeUpload.Core.Metadata;

/// <summary>
/// Merges metadata sources field by field. Precedence: CLI options, then JSON metadata, then prompts, then defaults.
/// </summary>
public static class MetadataMerger
{
    /// <summary>Returns <paramref name="higher"/> with its unset fields taken from <paramref name="lower"/>.</summary>
    public static VideoMetadata Merge(VideoMetadata higher, VideoMetadata lower)
    {
        // description and descriptionFile are one logical field: whichever source sets either one wins.
        var higherSetsDescription = higher.Description is not null || higher.DescriptionFile is not null;

        return new VideoMetadata
        {
            Schema = higher.Schema ?? lower.Schema,
            Video = higher.Video ?? lower.Video,
            Title = higher.Title ?? lower.Title,
            Description = higherSetsDescription ? higher.Description : lower.Description,
            DescriptionFile = higherSetsDescription ? higher.DescriptionFile : lower.DescriptionFile,
            Tags = higher.Tags ?? lower.Tags,
            Category = higher.Category ?? lower.Category,
            Language = higher.Language ?? lower.Language,
            Thumbnail = higher.Thumbnail ?? lower.Thumbnail,
            Captions = MergeCaptions(higher.Captions, lower.Captions),
            Playlist = higher.Playlist ?? lower.Playlist,
            SelfDeclaredMadeForKids = higher.SelfDeclaredMadeForKids ?? lower.SelfDeclaredMadeForKids,
            ContainsSyntheticMedia = higher.ContainsSyntheticMedia ?? lower.ContainsSyntheticMedia,
            Embeddable = higher.Embeddable ?? lower.Embeddable,
            PublicStatsViewable = higher.PublicStatsViewable ?? lower.PublicStatsViewable,
            License = higher.License ?? lower.License,

            // The publish decision (privacy and schedule) is taken as a whole from one source.
            Publish = HasValue(higher.Publish) ? higher.Publish : lower.Publish,
        };
    }

    /// <summary>Whether any metadata field (not counting <c>$schema</c>) is set.</summary>
    public static bool HasAnyValue(VideoMetadata metadata) =>
        metadata.Video is not null
        || metadata.Title is not null
        || metadata.Description is not null
        || metadata.DescriptionFile is not null
        || metadata.Tags is not null
        || metadata.Category is not null
        || metadata.Language is not null
        || metadata.Thumbnail is not null
        || metadata.Captions is not null
        || metadata.Playlist is not null
        || metadata.SelfDeclaredMadeForKids is not null
        || metadata.ContainsSyntheticMedia is not null
        || metadata.Embeddable is not null
        || metadata.PublicStatsViewable is not null
        || metadata.License is not null
        || HasValue(metadata.Publish);

    private static bool HasValue(PublishMetadata? publish) => publish is { Privacy: not null } or { At: not null };

    /// <summary>Tracks from <paramref name="higher"/> replace tracks in <paramref name="lower"/> with the same language.</summary>
    private static IReadOnlyList<CaptionMetadata>? MergeCaptions(IReadOnlyList<CaptionMetadata>? higher, IReadOnlyList<CaptionMetadata>? lower)
    {
        if (higher is null || lower is null)
        {
            return higher ?? lower;
        }

        var overridden = higher.Select(caption => caption.Lang).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. lower.Where(caption => !overridden.Contains(caption.Lang)), .. higher];
    }
}
