using YouTubeUpload.Core.Metadata;

namespace YouTubeUpload.Core.Profiles;

public enum ProfileSource
{
    Option,
    EnvironmentVariable,
    ActiveConfig,
    Default,
}

public sealed record ResolvedProfile(string Name, ProfileSource Source)
{
    public string Key => ProfileName.Normalize(Name);
}

public sealed record AppConfig
{
    public int Version { get; init; } = 1;

    public string? ActiveProfile { get; init; }
}

/// <summary>Locally cached Google account and YouTube channel identity for a signed-in profile.</summary>
public sealed record ProfileIdentity
{
    public string? AccountEmail { get; init; }

    public string? ChannelId { get; init; }

    public string? ChannelTitle { get; init; }

    public string? ChannelHandle { get; init; }

    public bool HasAny =>
        !string.IsNullOrWhiteSpace(AccountEmail)
        || !string.IsNullOrWhiteSpace(ChannelId)
        || !string.IsNullOrWhiteSpace(ChannelTitle)
        || !string.IsNullOrWhiteSpace(ChannelHandle);

    public string? FormatChannel()
    {
        var title = string.IsNullOrWhiteSpace(ChannelTitle) ? null : ChannelTitle.Trim();
        var handle = string.IsNullOrWhiteSpace(ChannelHandle) ? null : ChannelHandle.Trim();
        if (title is not null && handle is not null && !string.Equals(title, handle, StringComparison.OrdinalIgnoreCase))
        {
            return $"{title} ({handle})";
        }

        return title ?? handle ?? (string.IsNullOrWhiteSpace(ChannelId) ? null : ChannelId.Trim());
    }
}

/// <summary>Per-profile upload defaults applied below CLI options, JSON metadata, and interactive prompts.</summary>
public sealed record ProfileUploadDefaults
{
    public string? Description { get; init; }

    public string? DescriptionFile { get; init; }

    public IReadOnlyList<string>? Tags { get; init; }

    public string? Category { get; init; }

    public string? Language { get; init; }

    public string? Playlist { get; init; }

    public bool? SelfDeclaredMadeForKids { get; init; }

    public bool? ContainsSyntheticMedia { get; init; }

    public bool? Embeddable { get; init; }

    public bool? PublicStatsViewable { get; init; }

    public VideoLicense? License { get; init; }

    public PrivacyStatus? Privacy { get; init; }

    public bool HasAny =>
        Description is not null
        || DescriptionFile is not null
        || Tags is { Count: > 0 }
        || Category is not null
        || Language is not null
        || Playlist is not null
        || SelfDeclaredMadeForKids is not null
        || ContainsSyntheticMedia is not null
        || Embeddable is not null
        || PublicStatsViewable is not null
        || License is not null
        || Privacy is not null;

    public VideoMetadata ToVideoMetadata() => new()
    {
        Description = Description,
        DescriptionFile = DescriptionFile,
        Tags = Tags is { Count: > 0 } ? Tags : null,
        Category = Category,
        Language = Language,
        Playlist = Playlist,
        SelfDeclaredMadeForKids = SelfDeclaredMadeForKids,
        ContainsSyntheticMedia = ContainsSyntheticMedia,
        Embeddable = Embeddable,
        PublicStatsViewable = PublicStatsViewable,
        License = License,
        Publish = Privacy is { } privacy ? new PublishMetadata { Privacy = privacy } : null,
    };

    /// <summary>Returns this defaults record with non-null fields from <paramref name="updates"/> applied.</summary>
    public ProfileUploadDefaults Merge(ProfileUploadDefaults updates)
    {
        var updatesDescription = updates.Description is not null || updates.DescriptionFile is not null;
        return new ProfileUploadDefaults
        {
            Description = updatesDescription ? updates.Description : Description,
            DescriptionFile = updatesDescription ? updates.DescriptionFile : DescriptionFile,
            Tags = updates.Tags ?? Tags,
            Category = updates.Category ?? Category,
            Language = updates.Language ?? Language,
            Playlist = updates.Playlist ?? Playlist,
            SelfDeclaredMadeForKids = updates.SelfDeclaredMadeForKids ?? SelfDeclaredMadeForKids,
            ContainsSyntheticMedia = updates.ContainsSyntheticMedia ?? ContainsSyntheticMedia,
            Embeddable = updates.Embeddable ?? Embeddable,
            PublicStatsViewable = updates.PublicStatsViewable ?? PublicStatsViewable,
            License = updates.License ?? License,
            Privacy = updates.Privacy ?? Privacy,
        };
    }

    public IReadOnlyList<string> ConfiguredFields()
    {
        var fields = new List<string>();
        if (Description is not null)
        {
            fields.Add("description");
        }
        else if (DescriptionFile is not null)
        {
            fields.Add("description-file");
        }

        if (Tags is { Count: > 0 })
        {
            fields.Add("tags");
        }

        if (Category is not null)
        {
            fields.Add("category");
        }

        if (Language is not null)
        {
            fields.Add("language");
        }

        if (Playlist is not null)
        {
            fields.Add("playlist");
        }

        if (Privacy is not null)
        {
            fields.Add("privacy");
        }

        if (SelfDeclaredMadeForKids is not null)
        {
            fields.Add("made-for-kids");
        }

        if (ContainsSyntheticMedia is not null)
        {
            fields.Add("synthetic-media");
        }

        if (Embeddable is not null)
        {
            fields.Add("embeddable");
        }

        if (PublicStatsViewable is not null)
        {
            fields.Add("public-stats-viewable");
        }

        if (License is not null)
        {
            fields.Add("license");
        }

        return fields;
    }
}

public sealed record ProfileRecord
{
    public int Version { get; init; } = 1;

    /// <summary>The profile name as originally entered by the user (case-preserved).</summary>
    public string? Name { get; init; }

    public ProfileIdentity? Identity { get; init; }

    public ProfileUploadDefaults? Defaults { get; init; }
}
