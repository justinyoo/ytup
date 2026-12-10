using System.Text;
using Google.Apis.Auth.OAuth2.Responses;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Security;
using YouTubeUpload.Core.Upload;

namespace YouTubeUpload.Tests;

public sealed class StorageTests : IDisposable
{
    private const string AccessToken = "ya29.a0AfB_test-access-token";
    private const string RefreshToken = "1//0gtest-refresh-token-value";

    private readonly TestWorkspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Fact]
    public async Task TokenStore_RoundTripsTokensInsideTheAppFolderOnly()
    {
        var store = new ProtectedTokenDataStore(workspace.Paths.TokensDirectory);

        await store.StoreAsync("default", new TokenResponse { AccessToken = AccessToken, RefreshToken = RefreshToken, Scope = YouTubeScopes.Upload });
        var loaded = await store.GetAsync<TokenResponse>("default");

        Assert.Equal(RefreshToken, loaded.RefreshToken);
        Assert.Equal(YouTubeScopes.Upload, loaded.Scope);
        var file = Assert.Single(Directory.GetFiles(workspace.Root, "*", SearchOption.AllDirectories));
        Assert.StartsWith(workspace.Paths.TokensDirectory, file, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TokenStore_ProtectsTheFile()
    {
        var store = new ProtectedTokenDataStore(workspace.Paths.TokensDirectory);
        await store.StoreAsync("default", new TokenResponse { AccessToken = AccessToken, RefreshToken = RefreshToken });
        var file = store.PathFor<TokenResponse>("default");

        if (OperatingSystem.IsWindows())
        {
            var raw = Encoding.UTF8.GetString(File.ReadAllBytes(file));
            Assert.DoesNotContain(RefreshToken, raw);
            Assert.DoesNotContain("refresh_token", raw);
        }
        else
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(workspace.Paths.TokensDirectory));
        }
    }

    [Fact]
    public async Task TokenStore_ReportsUnreadableContentWithoutEchoingIt()
    {
        var store = new ProtectedTokenDataStore(workspace.Paths.TokensDirectory);
        var file = store.PathFor<TokenResponse>("default");
        ProtectedFile.Write(file, Encoding.UTF8.GetBytes($$"""{"refresh_token": {{RefreshToken}} not json"""), "oauth-token");

        var exception = await Assert.ThrowsAsync<CredentialStoreException>(() => store.GetAsync<TokenResponse>("default"));

        Assert.DoesNotContain(RefreshToken, exception.Message);
        Assert.DoesNotContain("1//", exception.Message);
    }

    [Fact]
    public async Task TokenStore_ReportsTamperedEncryptedContent()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "DPAPI is used only on Windows.");
        var store = new ProtectedTokenDataStore(workspace.Paths.TokensDirectory);
        var file = store.PathFor<TokenResponse>("default");
        Directory.CreateDirectory(workspace.Paths.TokensDirectory);
        await File.WriteAllTextAsync(file, $$"""{"refresh_token":"{{RefreshToken}}"}""", TestContext.Current.CancellationToken);

        var exception = await Assert.ThrowsAsync<CredentialStoreException>(() => store.GetAsync<TokenResponse>("default"));

        Assert.DoesNotContain(RefreshToken, exception.Message);
    }

    [Fact]
    public void StateStore_RoundTripsStateAndProtectsTheSessionUri()
    {
        var store = new ProtectedUploadStateStore(workspace.Paths);
        var video = workspace.Guard.Inspect(workspace.CreateVideo(), InputFileKind.Video);
        var key = UploadState.KeyFor(video);
        var state = new UploadState
        {
            VideoPath = video.DisplayPath,
            VideoFingerprint = video.Fingerprint,
            UploadSessionUri = "https://www.googleapis.com/upload/youtube/v3/videos?uploadType=resumable&upload_id=SESSION-CAPABILITY",
            Captions = ["ko|"],
            AppliedPrivacy = PrivacyStatus.Private,
        };

        store.Save(key, state);
        var loaded = store.Load(key)!;

        Assert.Equal(state.UploadSessionUri, loaded.UploadSessionUri);
        Assert.Equal(["ko|"], loaded.Captions);
        Assert.StartsWith(workspace.Paths.StateDirectory, store.Describe(key), StringComparison.Ordinal);
        if (OperatingSystem.IsWindows())
        {
            Assert.DoesNotContain("SESSION-CAPABILITY", Encoding.UTF8.GetString(File.ReadAllBytes(store.Describe(key))));
        }

        store.Delete(key);
        Assert.Null(store.Load(key));
    }

    [Fact]
    public void StateKey_ChangesWithTheVideoSizeOrLastWriteTime()
    {
        var snapshot = new InputFileSnapshot("a.mp4", @"\\?\C:\videos\a.mp4", 100, new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc));

        var key = UploadState.KeyFor(snapshot);

        Assert.Matches("^[0-9a-f]{64}$", key);
        Assert.NotEqual(key, UploadState.KeyFor(snapshot with { Length = 101 }));
        Assert.NotEqual(key, UploadState.KeyFor(snapshot with { LastWriteTimeUtc = snapshot.LastWriteTimeUtc.AddSeconds(1) }));
        Assert.NotEqual(key, UploadState.KeyFor(snapshot with { FinalPath = @"\\?\C:\videos\b.mp4" }));
    }

    [Fact]
    public void AppPaths_DefaultToDotYtupInTheHomeDirectoryOnEveryPlatform()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var paths = AppPaths.FromEnvironment(name => name == "XDG_CONFIG_HOME" ? workspace.PathOf("xdg") : null);

        Assert.Equal(Path.Combine(home, ".ytup"), paths.Root);
        Assert.Equal(Path.Combine(home, ".ytup", "client_secret.json"), paths.DefaultClientSecretPath);
    }

    [Fact]
    public void AppPaths_HonorAbsoluteOverridesOnly()
    {
        var home = workspace.PathOf("custom-home");

        var paths = AppPaths.FromEnvironment(name => name == Core.AppInfo.HomeEnvironmentVariable ? home : null);

        Assert.Equal(home, paths.Root);
        Assert.Throws<InvalidOperationException>(() => AppPaths.FromEnvironment(name => name == Core.AppInfo.HomeEnvironmentVariable ? "relative" : null));
    }

    [Fact]
    public void AppPaths_ResolveTheClientSecretFromOptionThenEnvironmentThenAppFolder()
    {
        var fromEnvironment = workspace.PathOf("env-secret.json");
        string? GetVariable(string name) => name == Core.AppInfo.ClientSecretEnvironmentVariable ? fromEnvironment : null;

        Assert.Equal(workspace.PathOf("option.json"), workspace.Paths.ResolveClientSecretPath(workspace.PathOf("option.json"), GetVariable));
        Assert.Equal(fromEnvironment, workspace.Paths.ResolveClientSecretPath(null, GetVariable));
        Assert.Equal(workspace.Paths.DefaultClientSecretPath, workspace.Paths.ResolveClientSecretPath(null, _ => null));
        Assert.Equal(Path.Combine(workspace.Paths.Root, "client_secret.json"), workspace.Paths.DefaultClientSecretPath);
    }
}
