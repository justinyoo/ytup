# youtube-upload-net

Upload and publish YouTube videos from the terminal: interactive prompts, CLI options, or JSON metadata (.NET 11). The command is `ytup`.

- **Interactive**: run `ytup upload` and answer the prompts. The description opens in your editor.
- **Options**: pass the title, tags, thumbnail, captions, playlist, and privacy or schedule on the command line.
- **JSON metadata**: keep the metadata in a JSON file with schema-backed completion and validation in VS Code.

Every upload is validated against YouTube's limits first, uploaded as **private**, then gets its thumbnail, captions, and playlist, and only then becomes public or unlisted (or is scheduled). If anything fails, the video stays private and running the same command again resumes where it stopped, including an interrupted upload.

See [docs/design.md](docs/design.md) for the full design.

## Requirements

- The [.NET 11 SDK](https://dotnet.microsoft.com/download) to build, or the .NET 11 runtime to run (newer runtimes also work).
- A Google account with a YouTube channel, and a Google Cloud project you control (see [Google Cloud setup](#google-cloud-setup)).

## Install

The tool isn't published to nuget.org. Build the package and install it from the local folder. The package is `youtube-upload-net`, and the command it installs is `ytup`:

```bash
dotnet pack src/YouTubeUpload.Cli -c Release
dotnet tool install --global youtube-upload-net --source ./artifacts/packages
ytup --help
```

Use `--source`, not `--add-source`: it replaces every package source with your local build, so the tool can't come from nuget.org, where the `youtube-upload-net` ID isn't reserved.

To update, run `dotnet tool update --global youtube-upload-net --source ./artifacts/packages` after packing a new version. To remove it, run `dotnet tool uninstall --global youtube-upload-net`.

You can also skip installing. From the repository root, run `dotnet run --project src/YouTubeUpload.Cli -- <command>` (for example `-- auth status`), or run the built executable at `src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup` (`ytup.exe` on Windows) after `dotnet build`. Every way of running it shares the same app folder (`~/.ytup`), so you stay signed in.

## Google Cloud setup

You need your own OAuth client. It takes a few minutes, once.

1. In the [Google Cloud console](https://console.cloud.google.com/), create a project (or pick one).
2. Go to **APIs & Services** > **Library**, search for **YouTube Data API v3**, and select **Enable**.
3. Go to **Google Auth Platform** (the OAuth consent screen) and configure it:
   - **Audience**: choose **External** and keep the publishing status at **Testing**.
   - **Test users**: add the Google account that owns your channel. Only test users can sign in while the app is in Testing.

   > [!NOTE]
   > While the consent screen is in **Testing**, Google expires refresh tokens after **7 days**. When that happens, the tool tells you to run `ytup auth login` again.
4. Go to **Clients** (**Credentials** in older consoles), select **Create client**, choose **Desktop app** as the application type, and create it. Download the JSON file.
5. Save the file as `client_secret.json` in the app folder, `.ytup` in your home directory. It's the same on every platform: `$HOME/.ytup` on macOS and Linux, and `%USERPROFILE%\.ytup` (`$HOME\.ytup` in PowerShell) on Windows.

   ```powershell
   # Windows (PowerShell)
   New-Item -ItemType Directory -Force "$HOME\.ytup" | Out-Null
   Move-Item "$HOME\Downloads\client_secret_*.json" "$HOME\.ytup\client_secret.json"
   ```

   ```bash
   # macOS and Linux
   mkdir -p -m 700 ~/.ytup
   mv ~/Downloads/client_secret_*.json ~/.ytup/client_secret.json
   ```

   You can keep it elsewhere and pass `--client-secret <path>` or set `YOUTUBE_UPLOAD_NET_CLIENT_SECRET`. To move the whole app folder, set `YOUTUBE_UPLOAD_NET_HOME` to an absolute path.
6. Sign in:

   ```bash
   ytup auth login
   ```

   Your browser opens Google's sign-in. By default the tool asks only for **youtube.upload** (upload videos and set thumbnails). Captions, playlists, and publishing or scheduling need **youtube.force-ssl**; the tool asks for it the first time an upload needs it, or you can grant it now with `auth login --force-ssl`.

Check the result with `ytup auth status`.

## Usage

### Interactive

```bash
ytup upload
```

With no metadata at all, the tool asks for the video file, title, description (in `$VISUAL`, `$EDITOR`, or Notepad), tags, thumbnail, captions, and privacy or schedule. It then shows a summary of every value and step and asks for confirmation. If your editor returns right away (for example VS Code without `--wait`, or Notepad opening the file as a tab in an existing window), the tool waits until you press Enter.

### Options

```bash
ytup upload keynote.mp4 \
  --title ".NET Conf 2026 Seoul 키노트" \
  --description-file description.md \
  --tags dotnet,ai \
  --thumbnail thumb.png \
  --caption ko=ko.srt --caption en=en.vtt \
  --playlist "https://www.youtube.com/playlist?list=PL..." \
  --made-for-kids false \
  --publish-at 2026-12-01T09:00:00+09:00
```

When you pass metadata, the tool prompts only for required values that are still missing (the video file and title). Run `ytup upload --help` for every option.

### JSON metadata

```json
{
  "$schema": "./youtube-upload-net.schema.json",
  "title": ".NET Conf 2026 Seoul 키노트",
  "descriptionFile": "description.md",
  "tags": ["dotnet", "ai"],
  "category": "Science & Technology",
  "language": "ko",
  "thumbnail": "thumb.png",
  "captions": [{ "lang": "ko", "file": "ko.srt" }],
  "playlist": "PL...",
  "selfDeclaredMadeForKids": false,
  "containsSyntheticMedia": false,
  "publish": { "privacy": "public", "at": "2026-12-01T09:00:00+09:00" }
}
```

```bash
ytup schema --output youtube-upload-net.schema.json   # once, next to your metadata files
ytup validate video.json                              # optional: check without uploading
ytup upload keynote.mp4 --meta video.json
```

- Relative paths in the JSON file resolve against the JSON file's folder. The video can also go in the file as `"video"`.
- Unknown properties are errors, so typos don't go unnoticed. Comments and trailing commas are allowed.
- `publish.privacy` is `private` (the default: the video stays private), `unlisted`, or `public`. `publish.at` schedules a public release; YouTube only schedules public releases.
- Options override the file field by field. `--caption` replaces the file's track for the same language, and `--privacy` or `--publish-at` replaces the whole `publish` setting.

A complete example is in [samples/video.json](samples/video.json): `ytup upload <your-video> --meta samples/video.json --dry-run`.

### Scripts and automation

```bash
ytup upload keynote.mp4 --meta video.json --no-input --yes
```

`--no-input` never prompts and never opens a browser: missing values and a missing sign-in are errors. Without a terminal, the tool also refuses to upload unless you pass `--yes`. Use `--dry-run` to see the summary without signing in or uploading.

| Exit code | Meaning |
|---|---|
| 0 | Success, including `--dry-run` and "already uploaded" |
| 1 | The upload or an API call failed, or you declined the confirmation |
| 2 | Invalid metadata or options, a missing required value, or a missing `--yes` without prompts |
| 3 | Sign-in is required or failed |
| 130 | Cancelled with Ctrl+C |

### Resuming

Progress is saved after every step. If a run fails or you press Ctrl+C, fix the problem and run the same command again: finished steps are skipped and an interrupted upload continues from where it stopped. If everything is already done, the tool says so instead of uploading a duplicate. `--restart` uploads the file as a new video (the earlier one stays on YouTube); the saved progress is discarded only when the new upload starts, so `--restart --dry-run` is safe to try.

The title, description, and tags are set by the upload step. Changing them after the video exists has no effect yet (there is no `update` command in this version).

## Security

- **OAuth**: Desktop app client, PKCE (S256), redirect to `http://127.0.0.1:<random port>/authorize/` only, a random `state` that is checked on the callback, and a 5-minute sign-in timeout (`auth login --timeout`).
- **Least privilege**: only `youtube.upload` by default; `youtube.force-ssl` only when a run needs captions, a playlist, or publishing, and the tool tells you before the browser opens. It never asks for the broader `youtube` or `youtubepartner` scopes.
- **Token storage**: tokens and upload progress live in the app folder (`~/.ytup`), encrypted with DPAPI for your Windows user, or readable only by you (`0600`) elsewhere. Nothing is written to the current directory.
- **No secrets in output**: tokens, authorization codes, and client secrets are never printed, even with `--verbose`.
- **Input files**: each input type has an extension allowlist, and the tool refuses its own client secret, token, and state files no matter how the path is spelled (trailing dots or spaces, 8.3 short names, symbolic links, junctions, or hard links on Windows).

### Revoking access

- `ytup auth logout` revokes the grant at Google and deletes the local token (`--no-revoke` only deletes the local token).
- You can also remove the app at [myaccount.google.com/connections](https://myaccount.google.com/connections).
- To remove everything, delete the app folder, `~/.ytup`.

## Limits worth knowing

- Custom thumbnails need a [verified channel](https://www.youtube.com/verify).
- `videos.insert` has its own quota of 100 calls a day by default. Other calls share 10,000 units a day; the summary shows the estimate (captions cost 400 units each).
- End screens and cards can't be set through the API.

## Development

```bash
dotnet build
dotnet test
dotnet pack src/YouTubeUpload.Cli -c Release
```

- Packages are managed centrally in `Directory.Packages.props` with lock files. After changing a package version, run `dotnet restore` and commit the updated `packages.lock.json` files.
- The JSON Schema is generated from the C# model. After changing the model, regenerate the committed file:

  ```bash
  dotnet run --project src/YouTubeUpload.Cli -- schema --output schemas/youtube-upload-net.schema.json
  ```

- Two names are defined once, in `Directory.Build.props`:
  - `AppName` (`youtube-upload-net`): the package ID, the `YOUTUBE_UPLOAD_NET_*` environment variables, the schema file name, and the entropy that encrypts tokens. Changing it makes existing sign-ins and saved progress unreadable.
  - `CommandName` (`ytup`): the command, the executable's name, the command shown in help and error hints, and the app folder `~/.ytup`. Changing it moves the app folder.

## License

[MIT](LICENSE)
