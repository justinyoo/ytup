using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Requests;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Util.Store;
using YouTubeUpload.Core.Auth;
using YouTubeUpload.Core.Metadata;
using YouTubeUpload.Core.Profiles;

namespace YouTubeUpload.Tests;

public sealed class AuthTests : IDisposable
{
    private const string ClientSecret = "GOCSPX-super-secret-value";

    private readonly TestWorkspace workspace = new();

    public void Dispose() => workspace.Dispose();

    [Fact]
    public async Task StateReceiver_SendsAFreshRandomStateAndAcceptsAMatchingCallback()
    {
        var inner = new FakeCodeReceiver(request => new AuthorizationCodeResponseUrl { Code = "4/code", State = request.State });
        var receiver = new StateValidatingCodeReceiver(inner);

        var first = await receiver.ReceiveCodeAsync(new AuthorizationCodeRequestUrl(new Uri("https://accounts.google.com/o/oauth2/v2/auth")), CancellationToken.None);
        var firstState = inner.LastRequest!.State;
        await receiver.ReceiveCodeAsync(new AuthorizationCodeRequestUrl(new Uri("https://accounts.google.com/o/oauth2/v2/auth")), CancellationToken.None);

        Assert.Equal("4/code", first.Code);
        Assert.Equal(43, firstState.Length);
        Assert.NotEqual(firstState, inner.LastRequest.State);
    }

    [Theory]
    [InlineData("forged")]
    [InlineData(null)]
    public async Task StateReceiver_RejectsACallbackWithTheWrongOrMissingState(string? state)
    {
        var receiver = new StateValidatingCodeReceiver(new FakeCodeReceiver(_ => new AuthorizationCodeResponseUrl { Code = "4/code", State = state }));

        await Assert.ThrowsAsync<OAuthStateMismatchException>(() =>
            receiver.ReceiveCodeAsync(new AuthorizationCodeRequestUrl(new Uri("https://accounts.google.com/o/oauth2/v2/auth")), CancellationToken.None));
    }

    [Fact]
    public void StateReceiver_RefusesANonLoopbackIpRedirect()
    {
        var receiver = new StateValidatingCodeReceiver(new FakeCodeReceiver(_ => new AuthorizationCodeResponseUrl(), "http://localhost:8080/authorize/"));

        Assert.Throws<InvalidOperationException>(() => receiver.RedirectUri);
    }

    [Fact]
    public void LoopbackReceiver_RedirectsToTheLiteral127001()
    {
        var redirectUri = new LoopbackCodeReceiver(_ => { }).RedirectUri;

        Assert.Matches(@"^http://127\.0\.0\.1:\d+/authorize/$", redirectUri);
    }

    [Fact]
    public void SignInFlow_UsesPkceConsentIncrementalScopesAndOnlyTheRequestedScope()
    {
        using var flow = GoogleAuthenticator.CreateFlow(
            new ClientSecrets { ClientId = "123-abc.apps.googleusercontent.com", ClientSecret = ClientSecret },
            new NullDataStore(),
            [YouTubeScopes.Upload],
            forSignIn: true);

        var request = flow.CreateAuthorizationCodeRequest("http://127.0.0.1:5000/authorize/", out var verifier);
        var query = HttpUtility.ParseQueryString(request.Build().Query);

        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.Equal(Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))), query["code_challenge"]);
        Assert.Equal(YouTubeScopes.Upload, query["scope"]);
        Assert.Equal("true", query["include_granted_scopes"]);
        Assert.Equal("consent", query["prompt"]);
        Assert.Equal("offline", query["access_type"]);
        Assert.Equal("http://127.0.0.1:5000/authorize/", query["redirect_uri"]);
        Assert.Null(query["client_secret"]);
    }

    [Fact]
    public void ClientSecrets_LoadsADesktopAppClient()
    {
        workspace.CreateClientSecret(ClientSecret);

        var secrets = ClientSecretsLoader.Load(workspace.ClientSecretPath);

        Assert.Equal("123-abc.apps.googleusercontent.com", secrets.ClientId);
        Assert.Equal(ClientSecret, secrets.ClientSecret);
    }

    [Fact]
    public void ClientSecrets_RejectsAWebApplicationClient()
    {
        var path = workspace.WriteText("client_secret.json", $$$"""{"web":{"client_id":"x","client_secret":"{{{ClientSecret}}}"}}""");

        var exception = Assert.Throws<ClientSecretsException>(() => ClientSecretsLoader.Load(path));

        Assert.Contains("Desktop app", exception.Message);
        Assert.DoesNotContain(ClientSecret, exception.Message);
    }

    [Fact]
    public void ClientSecrets_ParseErrorsNeverEchoTheContent()
    {
        var path = workspace.WriteText("client_secret.json", $$"""{"installed":{"client_secret": {{ClientSecret}} }""");

        var exception = Assert.Throws<ClientSecretsException>(() => ClientSecretsLoader.Load(path));

        Assert.DoesNotContain(ClientSecret, exception.Message);
        Assert.DoesNotContain("GOCSPX", exception.Message);
    }

    [Fact]
    public async Task Authorize_WithoutPromptsFailsWhenNotSignedIn()
    {
        workspace.CreateClientSecret();
        var authenticator = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath);

        var exception = await Assert.ThrowsAsync<AuthenticationRequiredException>(() =>
            authenticator.AuthorizeAsync([YouTubeScopes.Upload], interaction: null, forceSignIn: false, CancellationToken.None));

        Assert.Contains("auth login", exception.Message);
    }

    [Fact]
    public async Task Authorize_WithoutPromptsFailsWhenAScopeIsMissing()
    {
        workspace.CreateClientSecret();
        await StoreTokenAsync(YouTubeScopes.Upload);
        var authenticator = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath);

        var exception = await Assert.ThrowsAsync<AuthenticationRequiredException>(() =>
            authenticator.AuthorizeAsync([YouTubeScopes.Upload, YouTubeScopes.ForceSsl], interaction: null, forceSignIn: false, CancellationToken.None));

        Assert.Contains("youtube.force-ssl", exception.Message);
        Assert.Contains("auth login", exception.Message);
        Assert.DoesNotContain("--force-ssl", exception.Message);
    }

    [Fact]
    public async Task Authorize_ReusesAForceSslSignInForUploadOnlyRequirements()
    {
        workspace.CreateClientSecret();
        await StoreTokenAsync($"{YouTubeScopes.ForceSsl} {YouTubeScopes.OpenId} {YouTubeScopes.Email}");
        var authenticator = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath);

        var credential = await authenticator.AuthorizeAsync([YouTubeScopes.Upload], interaction: null, forceSignIn: false, CancellationToken.None);

        Assert.Equal("ya29.stored-access-token", credential.Token.AccessToken);
    }

    [Fact]
    public async Task Authorize_ReusesAStoredSignInThatHasTheScopes()
    {
        workspace.CreateClientSecret();
        await StoreTokenAsync($"{YouTubeScopes.Upload} {YouTubeScopes.ForceSsl}");
        var authenticator = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath);

        var credential = await authenticator.AuthorizeAsync([YouTubeScopes.ForceSsl], interaction: null, forceSignIn: false, CancellationToken.None);

        Assert.Equal("ya29.stored-access-token", credential.Token.AccessToken);
    }

    [Fact]
    public async Task Authorize_NeverRequestsBroadScopes()
    {
        workspace.CreateClientSecret();
        var authenticator = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            authenticator.AuthorizeAsync(["https://www.googleapis.com/auth/youtube"], interaction: null, forceSignIn: false, CancellationToken.None));
    }

    [Fact]
    public async Task Status_ReportsScopesWithoutContactingGoogle()
    {
        workspace.CreateClientSecret();
        await StoreTokenAsync(YouTubeScopes.Upload);

        var status = await new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath).GetStatusAsync();

        Assert.True(status.SignedIn);
        Assert.True(status.HasRefreshToken);
        Assert.Equal([YouTubeScopes.Upload], status.GrantedScopes);
        Assert.Equal("123-abc.apps.googleusercontent.com", status.ClientId);
    }

    [Fact]
    public async Task SignOut_WithoutRevocationDeletesTheLocalToken()
    {
        await StoreTokenAsync(YouTubeScopes.Upload);
        var authenticator = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath);

        var existed = await authenticator.SignOutAsync(revoke: false, _ => { }, CancellationToken.None);

        Assert.True(existed);
        Assert.False((await authenticator.GetStatusAsync()).SignedIn);
        Assert.Empty(Directory.GetFiles(workspace.Paths.TokensDirectory));
    }

    [Fact]
    public async Task SignOut_DeletesOnlyTheTargetProfileTokenAndClearsItsIdentityWhileKeepingDefaults()
    {
        await StoreTokenAsync(YouTubeScopes.Upload, "default");
        await StoreTokenAsync(YouTubeScopes.Upload, "work");
        var profileStore = new ProfileStore(workspace.Paths);
        profileStore.SetIdentity("default", new ProfileIdentity { AccountEmail = "personal@example.com", ChannelTitle = "Personal" });
        profileStore.SetIdentity("work", new ProfileIdentity { AccountEmail = "work@example.com", ChannelTitle = "Work Channel" });
        profileStore.SetDefaults("work", new ProfileUploadDefaults { Language = "ko", Privacy = PrivacyStatus.Unlisted });

        var workAuth = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath, "work");
        var defaultAuth = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath, "default");

        Assert.True(await workAuth.SignOutAsync(revoke: false, _ => { }, CancellationToken.None));

        Assert.False((await workAuth.GetStatusAsync()).SignedIn);
        Assert.Null(profileStore.LoadProfile("work")?.Identity);
        Assert.Equal("ko", profileStore.LoadProfile("work")?.Defaults?.Language);

        var defaultStatus = await defaultAuth.GetStatusAsync();
        Assert.True(defaultStatus.SignedIn);
        Assert.Equal("personal@example.com", defaultStatus.Identity?.AccountEmail);
    }

    [Fact]
    public async Task Authorize_WithoutPromptsIncludesProfileFlagForNonDefaultProfile()
    {
        workspace.CreateClientSecret();
        var authenticator = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath, "work");

        var exception = await Assert.ThrowsAsync<AuthenticationRequiredException>(() =>
            authenticator.AuthorizeAsync([YouTubeScopes.Upload], interaction: null, forceSignIn: false, CancellationToken.None));

        Assert.Contains("--profile work", exception.Message);
    }

    [Fact]
    public async Task Authorize_ReusesLegacyUploadOnlyTokenWhenOptionalIdentityScopesAreNotUpgraded()
    {
        workspace.CreateClientSecret();
        await StoreTokenAsync(YouTubeScopes.Upload, "default");
        var authenticator = new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath, "default");

        var credential = await authenticator.AuthorizeAsync(
            [YouTubeScopes.Upload],
            YouTubeScopes.Identity,
            upgradeOptionalScopes: false,
            interaction: null,
            forceSignIn: false,
            CancellationToken.None);

        Assert.Equal("ya29.stored-access-token", credential.Token.AccessToken);
    }

    [Fact]
    public void YouTubeScopes_NormalizesShortEmailScopeAndComputesShortNames()
    {
        var parsed = YouTubeScopes.Parse("https://www.googleapis.com/auth/youtube.upload openid email");

        Assert.Contains(YouTubeScopes.Upload, parsed);
        Assert.Contains(YouTubeScopes.OpenId, parsed);
        Assert.Contains(YouTubeScopes.Email, parsed);
        Assert.Equal("email", YouTubeScopes.ShortName(YouTubeScopes.Email));
        Assert.Equal("openid", YouTubeScopes.ShortName(YouTubeScopes.OpenId));
        Assert.Equal("youtube.readonly", YouTubeScopes.ShortName(YouTubeScopes.ReadOnly));
        Assert.False(YouTubeScopes.CanReadChannel(parsed));
        Assert.True(YouTubeScopes.CanReadChannel(YouTubeScopes.Parse(YouTubeScopes.ReadOnly)));
        Assert.True(YouTubeScopes.CanReadChannel(YouTubeScopes.Parse(YouTubeScopes.ForceSsl)));

        var forceSslOnly = YouTubeScopes.Parse(YouTubeScopes.ForceSsl);
        Assert.True(YouTubeScopes.Satisfies(forceSslOnly, YouTubeScopes.Upload));
        Assert.True(YouTubeScopes.Satisfies(forceSslOnly, YouTubeScopes.ReadOnly));
        Assert.True(YouTubeScopes.Satisfies(forceSslOnly, YouTubeScopes.ForceSsl));
        Assert.False(YouTubeScopes.Satisfies(parsed, YouTubeScopes.ForceSsl));
    }

    [Fact]
    public void IdTokenReader_ExtractsEmailAndIgnoresMalformedTokens()
    {
        var validJwt = CreateFakeIdToken("""{"sub":"123","email":"justin@example.com"}""");

        Assert.Equal("justin@example.com", IdTokenReader.TryGetEmail(validJwt));
        Assert.Null(IdTokenReader.TryGetEmail(CreateFakeIdToken("""{"sub":"123"}""")));
        Assert.Null(IdTokenReader.TryGetEmail("not-a-jwt"));
        Assert.Null(IdTokenReader.TryGetEmail("a.!!!.c"));
        Assert.Null(IdTokenReader.TryGetEmail(null));
    }

    [Fact]
    public async Task Status_ReadsEmailFromIdTokenWithoutCreatingProfileFile()
    {
        workspace.CreateClientSecret();
        await StoreTokenAsync($"{YouTubeScopes.Upload} {YouTubeScopes.OpenId} {YouTubeScopes.Email}", "default",
            CreateFakeIdToken("""{"email":"fallback@example.com"}"""));

        var status = await new GoogleAuthenticator(workspace.Paths, workspace.ClientSecretPath, "default").GetStatusAsync();

        Assert.Equal("fallback@example.com", status.Identity?.AccountEmail);
        Assert.False(File.Exists(workspace.Paths.ProfileMetadataPath("default")));
    }

    private static string CreateFakeIdToken(string payloadJson)
    {
        var header = Base64Url.EncodeToString(Encoding.UTF8.GetBytes("""{"alg":"RS256"}"""));
        var payload = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(payloadJson));
        return $"{header}.{payload}.signature";
    }

    private Task StoreTokenAsync(string scope, string profile = GoogleAuthenticator.UserId, string? idToken = null) =>
        new ProtectedTokenDataStore(workspace.Paths.TokensDirectory).StoreAsync(profile, new TokenResponse
        {
            AccessToken = "ya29.stored-access-token",
            RefreshToken = "1//stored-refresh-token",
            IdToken = idToken,
            Scope = scope,
            ExpiresInSeconds = 3600,
            IssuedUtc = DateTime.UtcNow,
        });

    private sealed class FakeCodeReceiver(Func<AuthorizationCodeRequestUrl, AuthorizationCodeResponseUrl> respond, string redirectUri = "http://127.0.0.1:5000/authorize/")
        : ICodeReceiver
    {
        public AuthorizationCodeRequestUrl? LastRequest { get; private set; }

        public string RedirectUri => redirectUri;

        public Task<AuthorizationCodeResponseUrl> ReceiveCodeAsync(AuthorizationCodeRequestUrl url, CancellationToken taskCancellationToken)
        {
            LastRequest = url;
            return Task.FromResult(respond(url));
        }
    }
}
