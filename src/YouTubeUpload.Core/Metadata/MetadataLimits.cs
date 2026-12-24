namespace YouTubeUpload.Core.Metadata;

/// <summary>YouTube limits enforced before anything is uploaded.</summary>
public static class MetadataLimits
{
    public const int TitleMaxCharacters = 100;

    /// <summary>The title limit YouTube enforces for playlists, in characters (Unicode code points).</summary>
    public const int PlaylistTitleMaxCharacters = 150;

    /// <summary>The description limit YouTube documents, in characters (Unicode code points).</summary>
    public const int DescriptionMaxCharacters = 5000;

    /// <summary>
    /// The description limit older YouTube API documentation gave, in UTF-8 bytes. Going over it is only a warning, because the
    /// current documentation counts characters and it's unconfirmed which unit YouTube enforces.
    /// </summary>
    public const int DescriptionMaxUtf8Bytes = 5000;

    public const int TagsMaxCombinedCharacters = 500;

    /// <summary>YouTube silently drops longer tags.</summary>
    public const int TagMaxCharacters = 100;

    public const int CaptionNameMaxCharacters = 150;

    public const long ThumbnailMaxBytes = 50L * 1024 * 1024;

    /// <summary>The thumbnail limit for videos in the Movies category.</summary>
    public const long MoviesThumbnailMaxBytes = 2L * 1024 * 1024;
    public const long CaptionMaxBytes = 100L * 1024 * 1024;

    /// <summary>YouTube's documented media limit for <c>captions.update</c>; larger files up to 100 MiB fail with 503.</summary>
    public const long CaptionUpdateMaxBytes = 20L * 1024 * 1024;
    public const long VideoMaxBytes = 256L * 1024 * 1024 * 1024;
    public const long DescriptionFileMaxBytes = 64L * 1024;
    public const long MetadataFileMaxBytes = 1024L * 1024;

    public const string NoAngleBracketsPattern = "^[^<>]*$";
    public const string PlaylistTitlePattern = "^[^<>\\u2028]*$";
    public const string TagPattern = "^[^<>,]+$";
    public const string LanguagePattern = "^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$";
}
