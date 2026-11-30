namespace YouTubeUpload.Core.Metadata;

/// <summary>YouTube limits enforced before anything is uploaded.</summary>
public static class MetadataLimits
{
    public const int TitleMaxCharacters = 100;
    public const int DescriptionMaxBytes = 5000;
    public const int TagsMaxCombinedCharacters = 500;
    public const int CaptionNameMaxCharacters = 150;

    public const long ThumbnailMaxBytes = 2L * 1024 * 1024;
    public const long CaptionMaxBytes = 100L * 1024 * 1024;
    public const long VideoMaxBytes = 256L * 1024 * 1024 * 1024;
    public const long DescriptionFileMaxBytes = 64L * 1024;
    public const long MetadataFileMaxBytes = 1024L * 1024;

    public const string NoAngleBracketsPattern = "^[^<>]*$";
    public const string TagPattern = "^[^<>,]+$";
    public const string LanguagePattern = "^[A-Za-z]{2,3}(-[A-Za-z0-9]{1,8})*$";
}
