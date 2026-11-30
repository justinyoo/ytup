using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Requests;
using Google.Apis.Auth.OAuth2.Responses;

namespace YouTubeUpload.Core.Auth;

public sealed class OAuthStateMismatchException()
    : Exception("The sign-in response didn't carry the expected state value, so it was rejected. Try signing in again.");

/// <summary>
/// Google.Apis.Auth's installed-app flow neither sets nor checks the OAuth <c>state</c> parameter. This receiver adds a 256-bit
/// random state to the authorization request and rejects a callback whose state doesn't match. It also insists on the literal
/// loopback address 127.0.0.1 for the redirect.
/// </summary>
internal sealed class StateValidatingCodeReceiver(ICodeReceiver inner) : ICodeReceiver
{
    public const string LoopbackPrefix = "http://127.0.0.1:";

    public string RedirectUri
    {
        get
        {
            var redirectUri = inner.RedirectUri;
            if (!redirectUri.StartsWith(LoopbackPrefix, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The OAuth redirect must use the loopback address 127.0.0.1.");
            }

            return redirectUri;
        }
    }

    public async Task<AuthorizationCodeResponseUrl> ReceiveCodeAsync(AuthorizationCodeRequestUrl url, CancellationToken taskCancellationToken)
    {
        var state = CreateState();
        url.State = state;

        var response = await inner.ReceiveCodeAsync(url, taskCancellationToken).ConfigureAwait(false);
        if (!StatesMatch(state, response.State))
        {
            throw new OAuthStateMismatchException();
        }

        return response;
    }

    internal static string CreateState() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    internal static bool StatesMatch(string expected, string? actual) =>
        actual is not null
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(actual));
}

/// <summary>
/// The library's loopback receiver, forced to <c>http://127.0.0.1:&lt;port&gt;/authorize/</c>. It also hands the authorization URL
/// to the caller, so the user can open it manually when no browser starts.
/// </summary>
internal sealed class LoopbackCodeReceiver(Action<string> onAuthorizationUrl)
    : LocalServerCodeReceiver(ClosePageHtml, CallbackUriChooserStrategy.ForceLoopbackIp)
{
    private const string ClosePageHtml =
        """
        <!DOCTYPE html>
        <html lang="en">
          <head><meta charset="utf-8"><title>Signed in</title></head>
          <body style="font-family: sans-serif">
            <p>Sign-in finished. You can close this tab and return to the terminal.</p>
          </body>
        </html>
        """;

    protected override bool OpenBrowser(string url)
    {
        onAuthorizationUrl(url);
        try
        {
            base.OpenBrowser(url);
        }
        catch (Exception)
        {
            // The URL has been shown, so the user can still open it manually.
        }

        return true;
    }
}
