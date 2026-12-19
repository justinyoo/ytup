using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Util.Store;
using YouTubeUpload.Core.Profiles;
using YouTubeUpload.Core.Security;

namespace YouTubeUpload.Core.Auth;

/// <summary>Thrown when a browser sign-in is needed but prompts are disabled.</summary>
public sealed class AuthenticationRequiredException(string message) : Exception(message);

public sealed class AuthenticationFailedException(string message, Exception? innerException = null) : Exception(message, innerException);

public sealed record AuthStatus(
    string Profile,
    string ClientSecretPath,
    bool ClientSecretFound,
    string? ClientId,
    string? ClientSecretProblem,
    string TokenDirectory,
    bool SignedIn,
    IReadOnlySet<string> GrantedScopes,
    bool HasRefreshToken,
    DateTimeOffset? AccessTokenExpiresAt,
    string? TokenProblem,
    ProfileIdentity? Identity = null);

/// <summary>What the user is about to grant in the browser.</summary>
/// <param name="NewScopes">Scopes not granted before; non-empty when an existing sign-in is being extended.</param>
public sealed record LoginNotice(IReadOnlyList<string> RequestedScopes, IReadOnlyList<string> NewScopes, bool ExtendsExistingSignIn);

/// <summary>How to run an interactive browser sign-in.</summary>
public sealed record LoginInteraction(TimeSpan Timeout, Action<LoginNotice> BeforeBrowser, Action<string> ShowAuthorizationUrl)
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);
}

/// <summary>
/// Google OAuth for the installed app: PKCE, a 127.0.0.1 loopback redirect with a checked <c>state</c>, a bounded wait,
/// least-privilege scopes with visible incremental escalation, and tokens kept in <see cref="ProtectedTokenDataStore"/>
/// keyed by profile name.
/// </summary>
public sealed class GoogleAuthenticator(AppPaths paths, string clientSecretPath, string profile = ProfileName.Default)
{
    public const string UserId = ProfileName.Default;

    private readonly ProfileStore profiles = new(paths);

    /// <summary>The profile display name (case-preserved).</summary>
    public string Profile { get; } = ProfileName.Validate(profile);

    /// <summary>The canonical lowercase storage key for tokens and directories.</summary>
    public string ProfileKey { get; } = ProfileName.Normalize(profile);

    public string ClientSecretPath { get; } = clientSecretPath;

    private ProtectedTokenDataStore Store { get; } = new(paths.TokensDirectory);

    private ProfileStore Profiles => profiles;

    private string ProfileFlagHint => ProfileKey == ProfileName.Default ? string.Empty : $" --profile {Profile}";

    /// <summary>Reads the local sign-in state without contacting Google.</summary>
    public async Task<AuthStatus> GetStatusAsync()
    {
        string? clientId = null;
        string? clientProblem = null;
        var clientFound = File.Exists(ClientSecretPath);
        if (clientFound)
        {
            try
            {
                clientId = ClientSecretsLoader.Load(ClientSecretPath).ClientId;
            }
            catch (ClientSecretsException ex)
            {
                clientProblem = ex.Message;
            }
        }

        TokenResponse? token = null;
        string? tokenProblem = null;
        try
        {
            token = await Store.GetAsync<TokenResponse>(ProfileKey).ConfigureAwait(false);
        }
        catch (CredentialStoreException ex)
        {
            tokenProblem = ex.Message;
        }

        DateTimeOffset? expiresAt = token?.ExpiresInSeconds is { } seconds
            ? new DateTimeOffset(DateTime.SpecifyKind(token.IssuedUtc, DateTimeKind.Utc)).AddSeconds(seconds)
            : null;

        ProfileIdentity? identity = null;
        if (token is not null)
        {
            try
            {
                identity = Profiles.LoadProfile(ProfileKey)?.Identity;
            }
            catch (ProfileException)
            {
                // Keep status resilient if profile.json can't be read; callers reading profile details surface it.
            }

            if (string.IsNullOrWhiteSpace(identity?.AccountEmail)
                && IdTokenReader.TryGetEmail(token.IdToken) is { } idTokenEmail)
            {
                identity = (identity ?? new ProfileIdentity()) with { AccountEmail = idTokenEmail };
            }
        }

        return new AuthStatus(
            Profile,
            ClientSecretPath,
            clientFound,
            clientId,
            clientProblem,
            Store.Directory,
            token is not null,
            YouTubeScopes.Parse(token?.Scope),
            token?.RefreshToken is not null,
            expiresAt,
            tokenProblem,
            identity is { HasAny: true } ? identity : null);
    }

    /// <summary>
    /// Returns a credential that has every scope in <paramref name="requiredScopes"/>. When the stored sign-in is missing, expired, or
    /// lacks a scope, signs in through the browser if <paramref name="interaction"/> is given, and otherwise throws
    /// <see cref="AuthenticationRequiredException"/>.
    /// </summary>
    public Task<UserCredential> AuthorizeAsync(
        IReadOnlyCollection<string> requiredScopes,
        LoginInteraction? interaction,
        bool forceSignIn,
        CancellationToken cancellationToken) =>
        AuthorizeAsync(requiredScopes, optionalSignInScopes: null, upgradeOptionalScopes: false, interaction, forceSignIn, cancellationToken);

    /// <summary>
    /// Returns a credential with all <paramref name="requiredScopes"/>. When opening the browser, also requests
    /// <paramref name="optionalSignInScopes"/> (best-effort; sign-in still succeeds if an optional scope isn't granted).
    /// When <paramref name="upgradeOptionalScopes"/> is true and <paramref name="interaction"/> is provided, an existing token
    /// lacking optional scopes triggers an incremental browser sign-in.
    /// </summary>
    public async Task<UserCredential> AuthorizeAsync(
        IReadOnlyCollection<string> requiredScopes,
        IReadOnlyCollection<string>? optionalSignInScopes,
        bool upgradeOptionalScopes,
        LoginInteraction? interaction,
        bool forceSignIn,
        CancellationToken cancellationToken)
    {
        var normalizedRequired = requiredScopes.Select(YouTubeScopes.Normalize).ToList();
        var normalizedOptional = optionalSignInScopes?.Select(YouTubeScopes.Normalize).ToList() ?? [];
        EnsureKnownScopes(normalizedRequired);
        EnsureKnownScopes(normalizedOptional);

        var secrets = ClientSecretsLoader.Load(ClientSecretPath);

        TokenResponse? token = null;
        if (!forceSignIn)
        {
            try
            {
                token = await Store.GetAsync<TokenResponse>(ProfileKey).ConfigureAwait(false);
            }
            catch (CredentialStoreException) when (interaction is not null)
            {
                // An unreadable sign-in is replaced by a new one.
            }
        }

        var granted = YouTubeScopes.Parse(token?.Scope);
        var hasRequired = normalizedRequired.All(scope => YouTubeScopes.Satisfies(granted, scope));
        var needsOptionalUpgrade = upgradeOptionalScopes && interaction is not null && normalizedOptional.Any(scope => !YouTubeScopes.Satisfies(granted, scope));

        if (token is not null && hasRequired && !needsOptionalUpgrade)
        {
            var credential = new UserCredential(CreateFlow(secrets, Store, granted, forSignIn: false), ProfileKey, token);
            try
            {
                // Refreshes the access token now if it's stale, so an expired or revoked grant is detected before any work starts.
                await credential.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
                return credential;
            }
            catch (TokenResponseException ex) when (ex.Error?.Error == "invalid_grant")
            {
                await Store.DeleteAsync<TokenResponse>(ProfileKey).ConfigureAwait(false);
                Profiles.ClearIdentity(ProfileKey);
                if (interaction is null)
                {
                    throw new AuthenticationRequiredException(
                        $"Your sign-in for profile '{Profile}' has expired or was revoked. Run '{AppInfo.Name} auth login{ProfileFlagHint}'. " +
                        "(While the OAuth consent screen is in Testing status, Google expires refresh tokens after 7 days.)");
                }

                token = null;
                granted = new HashSet<string>(StringComparer.Ordinal);
            }
            catch (TokenResponseException ex)
            {
                throw new AuthenticationFailedException(Describe(ex.Error));
            }
        }

        if (interaction is null)
        {
            var missing = normalizedRequired.Where(scope => !YouTubeScopes.Satisfies(granted, scope)).Select(YouTubeScopes.ShortName).ToList();
            throw new AuthenticationRequiredException(token is null
                ? $"Not signed in for profile '{Profile}'. Run '{AppInfo.Name} auth login{ProfileFlagHint}' first."
                : $"This run needs the {string.Join(", ", missing)} permission for profile '{Profile}'. Run '{AppInfo.Name} auth login{ProfileFlagHint}' first.");
        }

        var desired = normalizedRequired.Union(normalizedOptional, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if (desired.Contains(YouTubeScopes.ForceSsl))
        {
            desired.Remove(YouTubeScopes.Upload);
            desired.Remove(YouTubeScopes.ReadOnly);
        }

        var requested = granted.Union(desired, StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var newScopes = desired.Where(scope => !YouTubeScopes.Satisfies(granted, scope)).Order(StringComparer.Ordinal).ToList();
        return await SignInAsync(secrets, requested, newScopes, extends: token is not null, normalizedRequired, interaction, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Revokes this profile's grant at Google (unless <paramref name="revoke"/> is false) and deletes only its local token.</summary>
    /// <returns>Whether a stored sign-in existed for this profile.</returns>
    public async Task<bool> SignOutAsync(bool revoke, Action<string> warn, CancellationToken cancellationToken)
    {
        var hadTokenFile = Store.HasKey<TokenResponse>(ProfileKey);
        TokenResponse? token = null;
        try
        {
            token = await Store.GetAsync<TokenResponse>(ProfileKey).ConfigureAwait(false);
        }
        catch (CredentialStoreException)
        {
            warn($"The stored sign-in for profile '{Profile}' couldn't be read, so it can't be revoked. It will be deleted; remove the app's access at https://myaccount.google.com/connections if needed.");
        }

        if (token is not null && revoke)
        {
            try
            {
                var secrets = ClientSecretsLoader.Load(ClientSecretPath);
                using var flow = CreateFlow(secrets, Store, YouTubeScopes.All, forSignIn: false);
                await flow.RevokeTokenAsync(ProfileKey, token.RefreshToken ?? token.AccessToken, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                warn($"Couldn't revoke access at Google for profile '{Profile}' ({SecretRedactor.Redact(ex.Message)}). The local token is deleted anyway; " +
                     "remove the app's access at https://myaccount.google.com/connections.");
            }
        }

        await Store.DeleteAsync<TokenResponse>(ProfileKey).ConfigureAwait(false);
        Profiles.ClearIdentity(ProfileKey);
        return token is not null || hadTokenFile;
    }

    private async Task<UserCredential> SignInAsync(
        ClientSecrets secrets,
        IReadOnlyList<string> requestedScopes,
        IReadOnlyList<string> newScopes,
        bool extends,
        IReadOnlyCollection<string> requiredScopes,
        LoginInteraction interaction,
        CancellationToken cancellationToken)
    {
        interaction.BeforeBrowser(new LoginNotice(requestedScopes, newScopes, extends));

        // The sign-in flow writes to a throwaway store so that a cancelled or failed sign-in leaves the existing token untouched.
        using var signInFlow = CreateFlow(secrets, new NullDataStore(), requestedScopes, forSignIn: true);
        var receiver = new StateValidatingCodeReceiver(new LoopbackCodeReceiver(interaction.ShowAuthorizationUrl));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(interaction.Timeout);

        TokenResponse token;
        try
        {
            var signedIn = await new AuthorizationCodeInstalledApp(signInFlow, receiver).AuthorizeAsync(ProfileKey, timeout.Token).ConfigureAwait(false);
            token = signedIn.Token;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AuthenticationFailedException($"Timed out after {interaction.Timeout.TotalMinutes:0.#} minutes waiting for the browser sign-in.");
        }
        catch (TokenResponseException ex)
        {
            throw new AuthenticationFailedException(Describe(ex.Error));
        }

        await Store.StoreAsync(ProfileKey, token).ConfigureAwait(false);
        Profiles.EnsureRegistered(Profile);
        if (!extends)
        {
            Profiles.SetDisplayName(Profile);
        }

        var email = IdTokenReader.TryGetEmail(token.IdToken);
        if (!extends)
        {
            Profiles.SetIdentity(Profile, email is null ? null : new ProfileIdentity { AccountEmail = email });
        }
        else if (email is not null)
        {
            Profiles.MergeIdentity(Profile, new ProfileIdentity { AccountEmail = email });
        }

        // Google's consent screen lets people untick individual scopes.
        var granted = YouTubeScopes.Parse(token.Scope);
        var missing = requiredScopes.Where(scope => !YouTubeScopes.Satisfies(granted, scope)).Select(YouTubeScopes.ShortName).ToList();
        if (missing.Count > 0)
        {
            throw new AuthenticationFailedException(
                $"Google didn't grant the {string.Join(", ", missing)} permission. Sign in again and leave it checked on the consent screen.");
        }

        return new UserCredential(CreateFlow(secrets, Store, granted, forSignIn: false), ProfileKey, token);
    }

    /// <summary>Creates the PKCE flow. Sign-in flows ask for consent (so a refresh token is issued) and include granted scopes.</summary>
    internal static PkceGoogleAuthorizationCodeFlow CreateFlow(ClientSecrets secrets, IDataStore dataStore, IEnumerable<string> scopes, bool forSignIn) =>
        new(new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = secrets,
            Scopes = scopes.ToArray(),
            DataStore = dataStore,
            IncludeGrantedScopes = forSignIn ? true : null,
            Prompt = forSignIn ? "consent" : null,
        });

    private static void EnsureKnownScopes(IEnumerable<string> scopes)
    {
        var unknown = scopes.Where(scope => !YouTubeScopes.All.Contains(scope)).ToList();
        if (unknown.Count > 0)
        {
            throw new ArgumentException($"Unsupported scope: {string.Join(", ", unknown)}.", nameof(scopes));
        }
    }

    private static string Describe(TokenErrorResponse? error) => error?.Error switch
    {
        "access_denied" => "Sign-in was cancelled or access was denied in the browser.",
        "invalid_client" or "unauthorized_client" =>
            "Google rejected the OAuth client. Check that client_secret.json belongs to a Desktop app client in a project with the YouTube Data API v3 enabled.",
        "invalid_grant" => "Google rejected the sign-in. Try again.",
        null => "Sign-in failed.",
        var code => $"Sign-in failed: {code}{(string.IsNullOrWhiteSpace(error.ErrorDescription) ? string.Empty : $" ({error.ErrorDescription})")}.",
    };
}
