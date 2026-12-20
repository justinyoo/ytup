namespace YouTubeUpload.Core.Metadata;

public enum IssueSeverity
{
    Error,
    Warning,
}

/// <param name="Field">The metadata field, in JSON notation, for example <c>captions[0].file</c>.</param>
public sealed record ValidationIssue(IssueSeverity Severity, string Field, string Message)
{
    public static ValidationIssue Error(string field, string message) => new(IssueSeverity.Error, field, message);

    public static ValidationIssue Warning(string field, string message) => new(IssueSeverity.Warning, field, message);
}

/// <summary>A file that passed the input file guard, as it was when it was checked.</summary>
public sealed record InputFileSnapshot(string Path, string FinalPath, long Length, DateTime LastWriteTimeUtc)
{
    public string DisplayPath => Security.FileIdentity.ToDisplayPath(FinalPath);

    /// <summary>Changes when the file is replaced or edited.</summary>
    public string Fingerprint => $"{FinalPath}|{Length}|{LastWriteTimeUtc.Ticks}";
}

public sealed record LocalizedMetadata(string Language, string Title, string Description);

public sealed record CaptionTrack(string Language, string? Name, InputFileSnapshot File)
{
    /// <summary>YouTube allows one track per language and name.</summary>
    public string Key => $"{Language.ToLowerInvariant()}|{Name}";
}

/// <summary>Validated, fully resolved upload settings.</summary>
public sealed record UploadRequest
{
    public required InputFileSnapshot Video { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public IReadOnlyList<string> Tags { get; init; } = [];

    public string? CategoryId { get; init; }

    public string? Language { get; init; }

    public IReadOnlyList<LocalizedMetadata> Localizations { get; init; } = [];

    public InputFileSnapshot? Thumbnail { get; init; }

    public IReadOnlyList<CaptionTrack> Captions { get; init; } = [];

    public string? PlaylistId { get; init; }

    public bool? SelfDeclaredMadeForKids { get; init; }

    public bool? ContainsSyntheticMedia { get; init; }

    public bool? Embeddable { get; init; }

    public bool? PublicStatsViewable { get; init; }

    public VideoLicense? License { get; init; }

    /// <summary>The final privacy. Scheduled videos are <see cref="PrivacyStatus.Public"/> with <see cref="PublishAt"/> set.</summary>
    public PrivacyStatus Privacy { get; init; } = PrivacyStatus.Private;

    public DateTimeOffset? PublishAt { get; init; }

    public bool IsScheduled => PublishAt is not null;
}
