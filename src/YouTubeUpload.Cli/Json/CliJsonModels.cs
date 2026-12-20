using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Update;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Cli.Json;

internal sealed record CliJsonIssue(string Severity, string Field, string Message);

internal sealed record CliJsonErrorResponse(
    string Command,
    bool Ok,
    int ExitCode,
    string Error,
    string? Hint = null,
    string? VideoId = null,
    string? Step = null,
    IReadOnlyList<CliJsonIssue>? Issues = null);

internal sealed record CliJsonIdentity(
    string? AccountEmail,
    string? ChannelId,
    string? ChannelTitle,
    string? ChannelHandle,
    string? ChannelDisplay);

internal sealed record CliJsonPermissionFix(string Path, string Before, string After);

internal sealed record CliJsonPermissionReport(
    IReadOnlyList<CliJsonPermissionFix> Fixed,
    IReadOnlyList<string> Warnings);

internal sealed record CliJsonLoosePermission(string Path, string Mode);

internal sealed record CliJsonClientSecretInfo(
    string Path,
    string Source,
    bool Found,
    string? ClientId,
    string? Problem,
    IReadOnlyList<CliJsonLoosePermission>? LoosePermissions = null);

internal sealed record CliJsonDefaultsValues(
    string? Description,
    string? DescriptionFile,
    IReadOnlyList<string>? Tags,
    string? Category,
    string? CategoryId,
    string? Language,
    string? Playlist,
    string? Privacy,
    bool? SelfDeclaredMadeForKids,
    bool? ContainsSyntheticMedia,
    bool? Embeddable,
    bool? PublicStatsViewable,
    string? License);

internal sealed record AuthStatusJsonResponse(
    string Command,
    bool Ok,
    string? Profile,
    string? ProfileSource,
    bool IsActive,
    CliJsonClientSecretInfo ClientSecret,
    string TokenDirectory,
    string TokenProtection,
    bool SignedIn,
    string? TokenProblem,
    CliJsonIdentity? Identity,
    IReadOnlyList<string> GrantedScopes,
    bool HasRefreshToken,
    DateTimeOffset? AccessTokenExpiresAt,
    IReadOnlyList<string> DefaultsConfiguredFields);

internal sealed record AuthListProfileJson(
    string Name,
    bool IsActive,
    bool SignedIn,
    string? TokenProblem,
    CliJsonIdentity? Identity,
    string ClientSecretSource,
    bool ClientSecretFound,
    IReadOnlyList<string> DefaultsConfiguredFields);

internal sealed record AuthListJsonResponse(
    string Command,
    bool Ok,
    string? ActiveProfile,
    string? EnvProfileOverride,
    IReadOnlyList<AuthListProfileJson> Profiles);

internal sealed record AuthInitJsonResponse(
    string Command,
    bool Ok,
    bool DryRun,
    string? Profile,
    string InstalledPath,
    string? SourcePath,
    string? ClientId,
    string Change,
    string? PreviousClientId,
    bool RequiresForce,
    bool SignInRemoved,
    IReadOnlyList<string> AffectedSignInProfiles,
    bool? KeptDownload,
    bool? DownloadDeleted,
    CliJsonPermissionReport Permissions,
    string? EnvClientSecretOverride,
    IReadOnlyList<string>? Warnings = null);

internal sealed record AuthLoginJsonResponse(
    string Command,
    bool Ok,
    string Profile,
    bool UsedBrowser,
    bool AlreadySignedIn,
    IReadOnlyList<string> GrantedScopes,
    CliJsonIdentity? Identity,
    bool IsActive,
    bool SwitchedActive,
    string? EnvProfileOverride,
    IReadOnlyList<string>? Warnings = null);

internal sealed record AuthSwitchJsonResponse(
    string Command,
    bool Ok,
    string Profile,
    bool SignedIn,
    CliJsonIdentity? Identity,
    string? EnvProfileOverride,
    IReadOnlyList<string>? Warnings = null);

internal sealed record AuthLogoutJsonResponse(
    string Command,
    bool Ok,
    bool DryRun,
    bool All,
    bool Revoke,
    IReadOnlyList<string> Profiles,
    int OrphanTokenCount,
    bool NothingToDo,
    IReadOnlyList<string>? Warnings = null);

internal sealed record AuthRemoveJsonResponse(
    string Command,
    bool Ok,
    bool DryRun,
    string Profile,
    bool Revoke,
    bool WasActive,
    string? NewActiveProfile,
    bool HasSignIn,
    bool HasDefaults,
    bool HasProfileClientSecret,
    int SavedProgressCount,
    bool RequiresForce,
    string? EnvProfileOverride,
    IReadOnlyList<string>? Warnings = null);

internal sealed record DefaultsShowJsonResponse(
    string Command,
    bool Ok,
    string? Profile,
    bool HasDefaults,
    IReadOnlyList<string> ConfiguredFields,
    CliJsonDefaultsValues? Defaults);

internal sealed record DefaultsSetJsonResponse(
    string Command,
    bool Ok,
    bool DryRun,
    string Profile,
    IReadOnlyList<string> ConfiguredFields,
    CliJsonDefaultsValues Defaults,
    IReadOnlyList<CliJsonIssue>? Issues = null);

internal sealed record DefaultsClearJsonResponse(
    string Command,
    bool Ok,
    bool DryRun,
    string? Profile,
    bool All,
    IReadOnlyList<string> ClearedFields,
    IReadOnlyList<string> RemainingFields,
    CliJsonDefaultsValues? Defaults,
    bool NothingToDo);

internal sealed record ValidateJsonResponse(
    string Command,
    bool Ok,
    string File,
    IReadOnlyList<CliJsonIssue> Issues);

internal sealed record UploadFileJson(string Path, long Bytes);

internal sealed record UploadCaptionJson(string Language, string? Name, string Path, long Bytes);

internal sealed record UploadLocalizationJson(string Language, string Title, int DescriptionCharacters, int DescriptionLines);

internal sealed record UploadMetadataSummaryJson(
    string Title,
    int DescriptionCharacters,
    int DescriptionLines,
    IReadOnlyList<string> Tags,
    int CombinedTagLength,
    int TagsMaxCombinedCharacters,
    string? CategoryId,
    string? Category,
    string? Language,
    IReadOnlyList<UploadLocalizationJson> Localizations,
    UploadFileJson? Thumbnail,
    IReadOnlyList<UploadCaptionJson> Captions,
    string? PlaylistId,
    string Privacy,
    DateTimeOffset? PublishAt,
    string Visibility,
    bool? SelfDeclaredMadeForKids,
    bool? ContainsSyntheticMedia,
    bool? Embeddable,
    bool? PublicStatsViewable,
    string? License);

internal sealed record UploadStepJson(
    string Kind,
    string Title,
    string ApiCalls,
    int QuotaUnits,
    string Scope,
    bool? Resumes = null);

internal sealed record UploadQuotaJson(
    int Units,
    int DailyLimit,
    int VideoInsertCalls,
    int VideoInsertDailyLimit);

internal sealed record UploadAuthJson(
    bool SignedIn,
    IReadOnlyList<string> RequiredScopes,
    IReadOnlyList<string> GrantedScopes,
    IReadOnlyList<string> MissingScopes);

internal sealed record UploadJsonResponse(
    string Command,
    bool Ok,
    bool DryRun,
    string Profile,
    CliJsonIdentity? Identity,
    bool AlreadyUploaded,
    bool Restart,
    bool Resuming,
    string? VideoId,
    string? WatchUrl,
    string? StudioUrl,
    string Privacy,
    DateTimeOffset? PublishAt,
    string Visibility,
    string? ChannelId = null,
    string? ChannelTitle = null,
    UploadFileJson? Video = null,
    UploadMetadataSummaryJson? Metadata = null,
    IReadOnlyList<UploadStepJson>? Steps = null,
    UploadQuotaJson? Quota = null,
    UploadAuthJson? Authorization = null,
    IReadOnlyList<string>? ChangedFieldsSinceUpload = null,
    string? SuggestedUpdateCommand = null,
    IReadOnlyList<CliJsonIssue>? Issues = null,
    IReadOnlyList<string>? Warnings = null);

internal sealed record UpdateChangeJson(string Field, string Current, string New);

internal sealed record UpdateReadCallJson(string ApiCall, int QuotaUnits, string Scope);

internal sealed record UpdateStepJson(
    string Kind,
    string Title,
    string ApiCalls,
    int QuotaUnits,
    string Scope,
    string? PlaylistId = null,
    string? CaptionLanguage = null);

internal sealed record UpdateQuotaJson(
    int ReadUnits,
    int WriteUnits,
    int TotalUnits,
    int DailyLimit);

internal sealed record UpdateAuthJson(
    bool SignedIn,
    IReadOnlyList<string> WriteRequiredScopes,
    IReadOnlyList<string> GrantedScopes,
    IReadOnlyList<string> MissingScopes);

internal sealed record UpdateJsonResponse(
    string Command,
    bool Ok,
    bool DryRun,
    string Profile,
    CliJsonIdentity? Identity,
    string VideoId,
    string WatchUrl,
    string StudioUrl,
    string? VideoTitle,
    string? VideoChannel,
    bool ChannelMismatch,
    bool IsNoOp,
    int? AppliedStepCount = null,
    IReadOnlyList<UpdateChangeJson>? Changes = null,
    IReadOnlyList<string>? Notes = null,
    IReadOnlyList<UpdateReadCallJson>? ReadCalls = null,
    IReadOnlyList<UpdateStepJson>? Steps = null,
    UpdateQuotaJson? Quota = null,
    UpdateAuthJson? Authorization = null,
    IReadOnlyList<CliJsonIssue>? Issues = null,
    IReadOnlyList<string>? Warnings = null);

internal static class CliJsonMapper
{
    public const int DailyQuotaUnits = 10_000;
    public const int DailyVideoInsertLimit = 100;

    public static IReadOnlyList<CliJsonIssue> ToIssues(IReadOnlyList<ValidationIssue> issues) =>
        [.. issues
            .OrderBy(issue => issue.Severity)
            .Select(issue => new CliJsonIssue(
                issue.Severity == IssueSeverity.Error ? "error" : "warning",
                issue.Field,
                SecretRedactor.Redact(issue.Message)))];

    public static CliJsonIdentity? ToIdentity(ProfileIdentity? identity)
    {
        if (identity is not { HasAny: true })
        {
            return null;
        }

        return new CliJsonIdentity(
            identity.AccountEmail,
            identity.ChannelId,
            identity.ChannelTitle,
            identity.ChannelHandle,
            identity.FormatChannel());
    }

    public static CliJsonPermissionReport ToPermissionReport(PermissionReport report) => new(
        [.. report.Fixed.Select(fix => new CliJsonPermissionFix(
            fix.Path,
            PrivateFile.FormatMode(fix.Before),
            PrivateFile.FormatMode(fix.After)))],
        [.. report.Warnings.Select(SecretRedactor.Redact)]);

    public static IReadOnlyList<string> FormatScopes(IEnumerable<string> scopes) =>
        [.. scopes.Select(YouTubeScopes.ShortName).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    public static string FormatProfileSource(ProfileSource source) => source switch
    {
        ProfileSource.Option => "option",
        ProfileSource.EnvironmentVariable => "env",
        ProfileSource.ActiveConfig => "active",
        _ => "default",
    };

    public static string FormatClientSecretSource(ClientSecretSourceKind source) => source switch
    {
        ClientSecretSourceKind.ExplicitOption => "option",
        ClientSecretSourceKind.EnvironmentVariable => "env",
        ClientSecretSourceKind.ProfileInstalled => "profile",
        _ => "shared",
    };

    public static string FormatClientSecretsChange(ClientSecretsChange change) => change switch
    {
        ClientSecretsChange.Installed => "installed",
        ClientSecretsChange.Unchanged => "unchanged",
        ClientSecretsChange.Updated => "updated",
        _ => "replaced",
    };

    public static CliJsonDefaultsValues? ToDefaults(ProfileUploadDefaults? defaults)
    {
        if (defaults is not { HasAny: true })
        {
            return null;
        }

        string? categoryId = null;
        string? categoryLabel = defaults.Category;
        if (defaults.Category is not null && VideoCategories.TryResolve(defaults.Category, out var resolvedId))
        {
            categoryId = resolvedId;
            categoryLabel = VideoCategories.Describe(resolvedId!);
        }

        return new CliJsonDefaultsValues(
            defaults.Description,
            defaults.DescriptionFile,
            defaults.Tags,
            categoryLabel,
            categoryId,
            defaults.Language,
            defaults.Playlist,
            defaults.Privacy?.ToApiValue(),
            defaults.SelfDeclaredMadeForKids,
            defaults.ContainsSyntheticMedia,
            defaults.Embeddable,
            defaults.PublicStatsViewable,
            defaults.License?.ToApiValue());
    }

    public static UploadMetadataSummaryJson ToUploadMetadata(UploadRequest request)
    {
        var descriptionChars = request.Description is null ? 0 : request.Description.EnumerateRunes().Count();
        var descriptionLines = request.Description is null ? 0 : request.Description.Split('\n').Length;

        return new UploadMetadataSummaryJson(
            request.Title,
            descriptionChars,
            descriptionLines,
            request.Tags,
            MetadataValidator.CombinedTagLength(request.Tags),
            MetadataLimits.TagsMaxCombinedCharacters,
            request.CategoryId,
            request.CategoryId is null ? null : VideoCategories.Describe(request.CategoryId),
            request.Language,
            [.. request.Localizations.Select(item => new UploadLocalizationJson(
                item.Language,
                item.Title,
                item.Description.EnumerateRunes().Count(),
                item.Description.Split('\n').Length))],
            request.Thumbnail is null ? null : new UploadFileJson(request.Thumbnail.DisplayPath, request.Thumbnail.Length),
            [.. request.Captions.Select(caption => new UploadCaptionJson(
                caption.Language,
                caption.Name,
                caption.File.DisplayPath,
                caption.File.Length))],
            request.PlaylistId,
            request.Privacy.ToApiValue(),
            request.PublishAt,
            UploadPlanner.DescribeVisibility(request.Privacy, request.PublishAt, asAction: false),
            request.SelfDeclaredMadeForKids,
            request.ContainsSyntheticMedia,
            request.Embeddable,
            request.PublicStatsViewable,
            request.License?.ToApiValue());
    }

    public static IReadOnlyList<UploadStepJson> ToUploadSteps(IReadOnlyList<UploadStep> steps) =>
        [.. steps.Select(step => new UploadStepJson(
            step.Kind switch
            {
                UploadStepKind.Upload => "upload",
                UploadStepKind.Thumbnail => "thumbnail",
                UploadStepKind.Caption => "caption",
                UploadStepKind.Playlist => "playlist",
                UploadStepKind.Publish => "publish",
                _ => step.Kind.ToString().ToLowerInvariant(),
            },
            step.Title,
            step.ApiCalls,
            step.QuotaUnits,
            YouTubeScopes.ShortName(step.Scope),
            step.Kind == UploadStepKind.Upload ? step.Resumes : null))];

    public static UploadAuthJson ToUploadAuth(UploadPlan plan, AuthStatus? auth)
    {
        var signedIn = auth is { SignedIn: true };
        var granted = signedIn ? auth!.GrantedScopes : new HashSet<string>(StringComparer.Ordinal);
        var missing = plan.RequiredScopes.Where(scope => !signedIn || !YouTubeScopes.Satisfies(granted, scope));
        return new UploadAuthJson(signedIn, FormatScopes(plan.RequiredScopes), FormatScopes(granted), FormatScopes(missing));
    }

    public static IReadOnlyList<UpdateStepJson> ToUpdateSteps(IReadOnlyList<UpdateStep> steps) =>
        [.. steps.Select(step => new UpdateStepJson(
            step.Kind switch
            {
                UpdateStepKind.VideoMetadata => "videoMetadata",
                UpdateStepKind.Thumbnail => "thumbnail",
                UpdateStepKind.CaptionInsert => "captionInsert",
                UpdateStepKind.CaptionUpdate => "captionUpdate",
                UpdateStepKind.PlaylistInsert => "playlistInsert",
                UpdateStepKind.PlaylistDelete => "playlistDelete",
                _ => step.Kind.ToString(),
            },
            step.Title,
            step.ApiCalls,
            step.QuotaUnits,
            YouTubeScopes.ShortName(step.Scope),
            step.PlaylistId,
            step.Caption?.Language))];

    public static UpdateAuthJson ToUpdateAuth(UpdatePlan plan, AuthStatus? auth)
    {
        var signedIn = auth is { SignedIn: true };
        var granted = signedIn ? auth!.GrantedScopes : new HashSet<string>(StringComparer.Ordinal);
        var missing = plan.WriteRequiredScopes.Where(scope => !signedIn || !YouTubeScopes.Satisfies(granted, scope));
        return new UpdateAuthJson(signedIn, FormatScopes(plan.WriteRequiredScopes), FormatScopes(granted), FormatScopes(missing));
    }
}
