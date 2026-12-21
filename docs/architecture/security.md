# Security design

Security architecture of `ytup`, covering OAuth PKCE and `state` verification, least-privilege scopes, protected token and state storage, secret redaction, and `InputFileGuard`.

This design specifically addresses security issues identified in reviews of comparable YouTube upload CLIs such as `porjo/youtubeuploader` and `eat-pray-ai/yutu`.

## OAuth

- **PKCE and offline refresh**: uses `Google.Apis.Auth` `PkceGoogleAuthorizationCodeFlow` with PKCE (`S256`), `access_type=offline`, `prompt=consent` (so a refresh token is reliably issued), and `include_granted_scopes=true` for incremental authorization.
- **Loopback-only redirect**: binds the literal redirect URI `http://127.0.0.1:<port>/authorize/` (`LocalServerCodeReceiver` with `CallbackUriChooserStrategy.ForceLoopbackIp`). Verified on Windows that `HttpListener` (`http.sys`) listens on `127.0.0.1` only and refuses LAN connections; on macOS and Linux the managed listener binds the literal loopback address.
- **Explicit `state` verification**: `Google.Apis.Auth`'s installed-app flow does not set or verify `state`. `ytup` wraps the code receiver, generates a 256-bit cryptographically random `state` via `RandomNumberGenerator`, and rejects callbacks whose `state` does not match using constant-time comparison.
- **Bounded wait and cancellation**: browser login waits 5 minutes by default (`--timeout` accepts 10 to 3,600 seconds) and honors Ctrl+C cancellation.
- **Desktop app client enforcement**: requires a Google **Desktop app** OAuth client JSON and rejects **Web application** client files.
- **Manual browser fallback**: prints the authorization URL (which contains no secret) so you can open it manually when automatic browser launch is unavailable.

## Least privilege

- **Default sign-in (`ytup auth login`)**: requests `https://www.googleapis.com/auth/youtube.force-ssl` plus OIDC account identity scopes (`openid` and `https://www.googleapis.com/auth/userinfo.email`). That single YouTube scope covers uploading, editing with `ytup update`, setting thumbnails, reading channel identity (`channels.list`, 1 unit), managing captions and playlists, and publishing or scheduling—avoiding a redundant `youtube.readonly` checkbox. Account email is parsed locally from `id_token` with no extra network call.
- **Opt-in narrow scope (`ytup auth login --upload-only`)**: requests `https://www.googleapis.com/auth/youtube.upload` plus read-only account and channel identification (`https://www.googleapis.com/auth/youtube.readonly`, `openid`, `email`), sufficient for private uploads, custom thumbnails, and `update --dry-run` (without caption inspection).
- **Per-step scope tracking**: `upload` and `update` track exact per-step scopes (`youtube.readonly` for reads, `youtube.upload` for `videos.insert` and `thumbnails.set`, `youtube.force-ssl` for `videos.update`, captions, and playlists) and treat `youtube.force-ssl` as satisfying both `youtube.upload` and `youtube.readonly`. Narrow `--upload-only` and legacy `youtube.upload` tokens continue working for private uploads and escalate incrementally only when a step requires broader permissions.
- **Broad scopes never requested**: `ytup` never requests `youtube` or `youtubepartner`.
- **Consent checkbox verification**: because Google's consent screen lets users uncheck individual scopes, `ytup` verifies granted scopes after login and fails clearly if a required scope is missing (optional identity scopes degrade gracefully with a warning).
- **Non-interactive safety**: in `--no-input` mode (or without a TTY), `ytup` never opens a browser and fails with exit code `3`.

## Token and state storage

- **Single cross-platform settings folder**: everything lives under `~/.ytup` (`%USERPROFILE%/.ytup` on Windows, `$HOME/.ytup` on macOS and Linux) rather than OS-divergent `%APPDATA%`/`XDG_CONFIG_HOME` paths, keeping documentation and scripts uniform. Override with an absolute `YTUP_HOME` path.
- **Protected tokens**: stored via a custom `IDataStore` under `tokens/`, keyed by normalized profile name (`default` for pre-profile sign-ins without migration). Encrypted with Windows DPAPI (`CurrentUser`, with `AppName`-derived entropy) on Windows, and written atomically (temp file + rename) with mode `0600` in a `0700` directory on macOS and Linux. Nothing is written to the current working directory, and Google's default `FileDataStore` is never used.
- **Profile config and defaults**: `~/.ytup/config.json` (active profile) and `~/.ytup/profiles/<name>/profile.json` (cached identity and upload defaults) are written atomically with `0600` in `0700` directories on Unix. Read operations never create files or directories.
- **OAuth client files (`client_secret.json`)**:
  - Shared default: `~/.ytup/client_secret.json`; optional per-profile override: `~/.ytup/profiles/<name>/client_secret.json`.
  - Resolution precedence: `--client-secret` > `YTUP_CLIENT_SECRET` > per-profile file > shared file.
  - `ytup auth init` reads the downloaded JSON once (capped at 64 KB), validates it as a Desktop app client, writes the bytes atomically (`0600` temp file + rename), and deletes the download unless `--keep` is set. Without a file argument, it offers the newest `client_secret*.json` in Downloads (Windows Downloads known folder, `XDG_DOWNLOAD_DIR`, or `~/Downloads`).
  - The client file remains plain JSON (required by Google's library; a Desktop app client secret is not confidential). On Windows it relies on the user profile ACL; on macOS and Linux `auth init` strips group/other permissions from the file, profile directories, and `~/.ytup`. For a custom `YTUP_HOME`, `auth init` tightens the directory permissions only if it contains exclusively `ytup`'s own entries (`client_secret.json`, `config.json`, `profiles`, `tokens`, `state`, `.DS_Store`), warning otherwise so shared directories are never unexpectedly chmodded.
  - Replacing an installed client with a different client ID requires confirmation or `--force` and deletes only the local sign-ins tied to that client (keeping tokens for profiles with independent per-profile clients). Updating the secret for the same client ID preserves existing sign-ins.
  - `ytup auth status` warns when group or other users can read the resolved client secret file or its installed directories.
- **Relocatable folder**: DPAPI entropy derives from `AppName` and filenames do not embed the folder path, so moving `~/.ytup` via `YTUP_HOME` keeps sign-ins and saved progress readable on the same machine and user account.

## No secrets in output

- Tokens, authorization codes, and client secrets are never printed, logged, or serialized into `--json` output, even with `--verbose`.
- Google's client library logger remains at its default `NullLogger` (avoiding debug-level auth-code logging and error-level resumable upload session URI dumps). HTTP request/response bodies are never dumped.
- Parse errors on `client_secret.json` or the token store return generic messages without echoing parser details that might contain secret values.
- All error output—both terminal text and `--json` error envelopes—passes through `SecretRedactor`, which masks values shaped like access tokens, refresh tokens, authorization codes, or client secrets as defense in depth.

## Input files

Every user-supplied file input (video, thumbnail, caption, description file, metadata JSON) is opened through `InputFileGuard`:

- **Extension allowlist**: checked against per-type allowlists on both the user-supplied path and the resolved final path (never a denylist).
- **Opened-handle identity verification**: after opening the file, `InputFileGuard` identifies the **actually opened file**—on Windows via `GetFinalPathNameByHandleW` plus volume serial number and 128-bit file ID (`GetFileInformationByHandleEx` with `FileIdInfo`, supporting ReFS and Dev Drive); on Linux via `/proc/self/fd`; on macOS and other Unix systems by resolving symbolic links.
- **Settings-folder exclusion**: refuses any file that resolves to the active `client_secret.json` or any file inside `~/.ytup` (`config.json`, `profiles/`, `tokens/`, `state/`). Checking the opened handle defeats trailing dots/spaces, Windows 8.3 short names (`YOUTUB~1.JSO`), symbolic links, directory junctions, and (on Windows) hard links.
- **TOCTOU mitigation and magic-byte checks**: uploads read from the same opened handle (read sharing only), thumbnails must carry a valid JPEG or PNG signature, and the upload step aborts if the video's size or last-write time changed after validation.
