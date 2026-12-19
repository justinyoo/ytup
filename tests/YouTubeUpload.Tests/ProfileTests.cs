using System.Runtime.Versioning;
using YouTubeUpload.Core;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

public sealed class ProfileTests : IDisposable
{
    private readonly TestWorkspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Theory]
    [InlineData("default", "default")]
    [InlineData("DEFAULT", "default")]
    [InlineData("work", "work")]
    [InlineData("Work-KR", "work-kr")]
    [InlineData("2nd-channel", "2nd-channel")]
    [InlineData("123", "123")]
    [InlineData("a", "a")]
    [InlineData("team-2026-main", "team-2026-main")]
    public void ProfileName_AcceptsCaseInsensitiveKebabCaseIncludingLeadingDigits(string input, string expected)
    {
        Assert.True(ProfileName.TryNormalize(input, out var normalized, out var error));
        Assert.Equal(expected, normalized);
        Assert.Equal(string.Empty, error);
        Assert.Equal(expected, ProfileName.Normalize(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-work")]
    [InlineData("work-")]
    [InlineData("work--channel")]
    [InlineData("work_channel")]
    [InlineData("work.channel")]
    [InlineData("work/channel")]
    [InlineData("work\\channel")]
    [InlineData("../evil")]
    [InlineData("work channel")]
    [InlineData("채널")]
    [InlineData("con")]
    [InlineData("NUL")]
    [InlineData("com1")]
    [InlineData("LPT9")]
    public void ProfileName_RejectsInvalidAndReservedNames(string input)
    {
        Assert.False(ProfileName.TryNormalize(input, out _, out var error));
        Assert.NotEmpty(error);
        Assert.Throws<ProfileException>(() => ProfileName.Normalize(input));
    }

    [Fact]
    public void ProfileName_RejectsNamesLongerThanMaxLength()
    {
        var tooLong = new string('a', ProfileName.MaxLength + 1);
        Assert.False(ProfileName.IsValid(tooLong));
        Assert.True(ProfileName.IsValid(new string('a', ProfileName.MaxLength)));
    }

    [Fact]
    public void ProfileStore_ResolvesPrecedenceOptionThenEnvThenConfigThenDefault()
    {
        var store = new ProfileStore(workspace.Paths);

        Assert.Equal(new ResolvedProfile("default", ProfileSource.Default), store.ResolveProfile(null, _ => null));

        store.SetActiveProfile("Work-Main");
        Assert.Equal(new ResolvedProfile("work-main", ProfileSource.ActiveConfig), store.ResolveProfile(null, _ => null));

        Assert.Equal(
            new ResolvedProfile("env-chan", ProfileSource.EnvironmentVariable),
            store.ResolveProfile(null, name => name == AppInfo.ProfileEnvironmentVariable ? "Env-Chan" : null));

        Assert.Equal(
            new ResolvedProfile("cli-chan", ProfileSource.Option),
            store.ResolveProfile("CLI-Chan", name => name == AppInfo.ProfileEnvironmentVariable ? "Env-Chan" : null));
    }

    [Fact]
    public void ProfileStore_InvalidYtupProfileThrowsNamingTheEnvironmentVariable()
    {
        var store = new ProfileStore(workspace.Paths);

        var exception = Assert.Throws<ProfileException>(() =>
            store.ResolveProfile(null, name => name == AppInfo.ProfileEnvironmentVariable ? "bad_name" : null));

        Assert.Contains(AppInfo.ProfileEnvironmentVariable, exception.Message);
    }

    [Fact]
    public void ProfileStore_ReadsWithoutCreatingAppFolderOrFiles()
    {
        var store = new ProfileStore(workspace.Paths);

        Assert.Null(store.LoadConfig());
        Assert.Equal("default", store.GetActiveProfile());
        Assert.Null(store.LoadProfile("default"));
        Assert.Null(store.LoadProfile("work"));
        Assert.Equal(["default"], store.ListProfiles());
        Assert.True(store.Exists("default"));
        Assert.False(store.Exists("work"));
        Assert.False(Directory.Exists(workspace.Paths.Root));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void ProfileStore_WritesConfigAndProfileOwnerOnlyOnUnix()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Unix file modes apply only on macOS and Linux.");
        var store = new ProfileStore(workspace.Paths);

        store.SetActiveProfile("work");
        store.SetIdentity("work", new ProfileIdentity { AccountEmail = "work@example.com", ChannelTitle = "Work" });

        const UnixFileMode ownerFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        const UnixFileMode ownerDir = ownerFile | UnixFileMode.UserExecute;
        Assert.Equal(ownerFile, File.GetUnixFileMode(workspace.Paths.ConfigPath));
        Assert.Equal(ownerFile, File.GetUnixFileMode(workspace.Paths.ProfileMetadataPath("work")));
        Assert.Equal(ownerDir, File.GetUnixFileMode(workspace.Paths.ProfilesDirectory));
        Assert.Equal(ownerDir, File.GetUnixFileMode(workspace.Paths.ProfileDirectory("work")));
    }

    [Fact]
    public void AppPaths_ResolvesClientSecretOptionThenEnvThenPerProfileThenShared()
    {
        var paths = workspace.Paths;
        var shared = workspace.CreateClientSecret();
        var perProfile = workspace.WriteClientSecret(
            Path.GetRelativePath(workspace.Root, paths.ProfileClientSecretPath("work")),
            "456-work.apps.googleusercontent.com",
            "GOCSPX-work");
        var fromEnv = workspace.PathOf("env-client.json");
        var fromOption = workspace.PathOf("opt-client.json");

        Assert.Equal(new ResolvedClientSecret(shared, ClientSecretSourceKind.SharedInstalled), paths.ResolveClientSecret(null, "default", _ => null));
        Assert.Equal(new ResolvedClientSecret(perProfile, ClientSecretSourceKind.ProfileInstalled), paths.ResolveClientSecret(null, "work", _ => null));
        Assert.Equal(
            new ResolvedClientSecret(fromEnv, ClientSecretSourceKind.EnvironmentVariable),
            paths.ResolveClientSecret(null, "work", name => name == AppInfo.ClientSecretEnvironmentVariable ? fromEnv : null));
        Assert.Equal(
            new ResolvedClientSecret(fromOption, ClientSecretSourceKind.ExplicitOption),
            paths.ResolveClientSecret(fromOption, "work", name => name == AppInfo.ClientSecretEnvironmentVariable ? fromEnv : null));
    }

    [Fact]
    public void UploadState_IsolatesNonDefaultProfilesWhileKeepingDefaultKeyAndDirectoryCompatible()
    {
        var video = workspace.Guard.Inspect(workspace.CreateVideo(), InputFileKind.Video);
        var defaultKey = UploadState.KeyFor(video);
        var defaultKeyExplicit = UploadState.KeyFor(video, "default");
        var workKey = UploadState.KeyFor(video, "work");

        Assert.Equal(defaultKey, defaultKeyExplicit);
        Assert.NotEqual(defaultKey, workKey);

        var defaultStore = new ProtectedUploadStateStore(workspace.Paths, "default");
        var workStore = new ProtectedUploadStateStore(workspace.Paths, "work");
        Assert.Equal(workspace.Paths.StateDirectory, defaultStore.Directory);
        Assert.Equal(Path.Combine(workspace.Paths.ProfileDirectory("work"), "state"), workStore.Directory);

        defaultStore.Save(defaultKey, new UploadState { VideoPath = video.DisplayPath, VideoFingerprint = video.Fingerprint, VideoId = "vid-default" });
        workStore.Save(workKey, new UploadState { VideoPath = video.DisplayPath, VideoFingerprint = video.Fingerprint, VideoId = "vid-work" });

        Assert.Equal("vid-default", defaultStore.Load(defaultKey)!.VideoId);
        Assert.Equal("vid-work", workStore.Load(workKey)!.VideoId);

        workStore.Delete(workKey);
        Assert.Null(workStore.Load(workKey));
        Assert.Equal("vid-default", defaultStore.Load(defaultKey)!.VideoId);
    }

    [Fact]
    public void InputFileGuard_RefusesProfileConfigMetadataClientSecretAndStateFiles()
    {
        var store = new ProfileStore(workspace.Paths);
        store.SetActiveProfile("work");
        store.SetDefaults("work", new ProfileUploadDefaults { Language = "ko" });
        var perProfileClient = workspace.WriteClientSecret(
            Path.GetRelativePath(workspace.Root, workspace.Paths.ProfileClientSecretPath("work")),
            "456-work.apps.googleusercontent.com",
            "GOCSPX-work");

        var guard = new InputFileGuard(workspace.Paths, perProfileClient);

        foreach (var protectedFile in new[]
        {
            workspace.Paths.ConfigPath,
            workspace.Paths.ProfileMetadataPath("work"),
            perProfileClient,
        })
        {
            var ex = Assert.Throws<InputFileRejectedException>(() => guard.Open(protectedFile, InputFileKind.Metadata));
            Assert.Equal(InputFileProblem.ProtectedFile, ex.Problem);
        }
    }

    [Fact]
    public void ProfileUploadDefaults_MergesIncrementallyAndReplacesDescriptionPairTogether()
    {
        var initial = new ProfileUploadDefaults
        {
            DescriptionFile = "/tmp/footer.md",
            Language = "ko",
            Privacy = PrivacyStatus.Unlisted,
        };

        var updated = initial.Merge(new ProfileUploadDefaults
        {
            Description = "Inline footer",
            Category = "28",
        });

        Assert.Equal("Inline footer", updated.Description);
        Assert.Null(updated.DescriptionFile);
        Assert.Equal("ko", updated.Language);
        Assert.Equal("28", updated.Category);
        Assert.Equal(PrivacyStatus.Unlisted, updated.Privacy);

        var asMeta = updated.ToVideoMetadata();
        Assert.Equal("Inline footer", asMeta.Description);
        Assert.Equal(PrivacyStatus.Unlisted, asMeta.Publish?.Privacy);
    }
}
