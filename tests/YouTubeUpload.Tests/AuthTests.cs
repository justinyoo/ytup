using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Requests;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Util.Store;
using YouTubeUpload.Core.Auth;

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
        Assert.Contains("--force-ssl", exception.Message);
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

    private Task StoreTokenAsync(string scope) =>
        new ProtectedTokenDataStore(workspace.Paths.TokensDirectory).StoreAsync(GoogleAuthenticator.UserId, new TokenResponse
        {
            AccessToken = "ya29.stored-access-token",
            RefreshToken = "1//stored-refresh-token",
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
