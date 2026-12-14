# ytup

`ytup` is a .NET 11 command-line tool that uploads and publishes YouTube videos from the terminal, without clicking through YouTube Studio. You can drive it three ways:

- **Interactive**: run `ytup upload` and answer the prompts. The description opens in your editor.
- **Options**: pass the title, tags, thumbnail, captions, playlist, and privacy or schedule on the command line.
- **JSON metadata**: keep the metadata in a JSON file with schema-backed completion and validation in VS Code.

Every upload is validated against YouTube's limits first, uploaded as **private**, then gets its thumbnail, captions, and playlist, and only then becomes public or unlisted (or is scheduled). If anything fails, the video stays private, and running the same command again resumes where it stopped, including an interrupted upload.

See [docs/design.md](docs/design.md) for the full design.

## Requirements

- The [.NET 11 SDK](https://dotnet.microsoft.com/download) to build, or the .NET 11 runtime to run (newer runtimes also work).
- A Google account with a YouTube channel, and a Google Cloud project you control (see [Google Cloud setup](#google-cloud-setup)).

## Install

`ytup` isn't published to nuget.org. Build it from this repository, then either install it as a .NET tool or run it without installing.

### Install as a .NET tool

```bash
dotnet pack src/YouTubeUpload.Cli -c Release
dotnet tool install --global ytup --source ./artifacts/packages
ytup --help
```

- Use `--source`, not `--add-source`. It replaces every package source with your local build, so the tool can't come from nuget.org, where the `ytup` ID isn't reserved.
- If your shell can't find `ytup`, open a new terminal and check that `~/.dotnet/tools` is on your `PATH`.
- To update, pack a new version and run `dotnet tool update --global ytup --source ./artifacts/packages`. To remove the tool, run `dotnet tool uninstall --global ytup`.

### Run without installing

From the repository root, run it through the SDK. Everything after `--` goes to `ytup`:

```bash
dotnet run --project src/YouTubeUpload.Cli -- auth status
```

Or build once and run the executable:

```bash
# macOS and Linux
dotnet build
./src/YouTubeUpload.Cli/bin/Debug/net11.0/ytup auth status
```

```powershell
# Windows (PowerShell)
dotnet build
.\src\YouTubeUpload.Cli\bin\Debug\net11.0\ytup.exe auth status
```

Where this README shows `ytup`, use the form you chose. All of them share the settings folder `~/.ytup`, so you stay signed in.

## Commands

| Command | What it does |
|---|---|
| `ytup auth init [file]` | Installs the OAuth client file you downloaded as `~/.ytup/client_secret.json`, readable only by you, and deletes the download (`--keep` keeps it). Without a file, it offers the newest `client_secret*.json` in your Downloads folder, or fixes the permissions of an installed client. |
| `ytup auth login` | Signs in with Google in your browser. Asks only for `youtube.upload` unless you add `--force-ssl`. `--force` signs in again, and `--timeout <seconds>` changes the 5-minute wait. |
| `ytup auth status` | Shows the client secret file (with a warning if other users can read it), whether you're signed in, and the granted permissions. Token values are never shown. |
| `ytup auth logout` | Revokes access at Google and deletes the local token. `--no-revoke` only deletes the local token. |
| `ytup upload [--video <file>] [options]` | Validates, shows a summary, uploads as private, adds the thumbnail, captions, and playlist, then publishes or schedules. See [Usage](#usage). |
| `ytup validate <meta.json>` | Checks a metadata file against the schema and YouTube's limits without uploading. |
| `ytup schema [--output <file>]` | Prints the JSON Schema for metadata files, or writes it to a file. |

Every command takes `--help` and `--verbose`, and `ytup --version` prints the version. `auth login`, `auth status`, `auth logout`, `upload`, and `validate` also take `--client-secret <path>`. Help lists each command's options in task order rather than alphabetically: the main options first, then details and run controls such as `--no-input`, and `--client-secret` last.

## Google Cloud setup

You need your own OAuth client. It takes a few minutes, once.

1. In the [Google Cloud console](https://console.cloud.google.com/), create a project or pick one. You don't need billing.
2. Open the [YouTube Data API v3](https://console.cloud.google.com/apis/library/youtube.googleapis.com) page, check that your project is selected at the top, and select **Enable**.
3. Open [Google Auth Platform](https://console.cloud.google.com/auth/overview), the OAuth consent screen, select **Get started**, and create the app:
   - **App information**: an app name such as `ytup`, and your email as the user support email.
   - **Audience**: **External**.
   - **Contact information**: your email.
   - Agree to the Google API Services User Data Policy, then select **Create**.

   You don't need to add scopes on the **Data access** page. `ytup` requests only what it needs when you sign in.
4. On the [Audience](https://console.cloud.google.com/auth/audience) page, keep the publishing status at **Testing**, and don't select **Publish app**. Under **Test users**, select **Add users** and add the Google account that owns your channel. Only test users can sign in while the app is in Testing.

   While the app is in Testing, Google expires refresh tokens after **7 days**. When that happens, `ytup` tells you to run `ytup auth login` again.
5. On the [Clients](https://console.cloud.google.com/auth/clients) page, select **Create client**, choose **Desktop app** as the application type, enter a name, and select **Create**.

   **Select Download JSON in the dialog that opens.** Google shows a client secret only when it's created, so you can't download the file later. If you close the dialog first, delete the client and create a new one.
6. Install the file:

   ```bash
   ytup auth init
   ```

   `ytup` finds the newest `client_secret_*.json` in your Downloads folder and asks you to confirm. It checks that the file belongs to a Desktop app client, saves it as `client_secret.json` in `.ytup` in your home directory, and deletes the download. The path is `~/.ytup/client_secret.json` on every platform, which is `%USERPROFILE%\.ytup\client_secret.json` on Windows. On macOS and Linux, only you can read the file and the folder (`0600` and `0700`).

   - To install a specific file, pass it: `ytup auth init path/to/client_secret.json`. Add `--keep` to keep the download.
   - If you saved the file yourself, run `ytup auth init` without a file to make it readable only by you. `ytup auth status` warns when other users can read it.
   - To keep the file somewhere else, pass `--client-secret <path>` or set `YTUP_CLIENT_SECRET`. To move the whole settings folder, set `YTUP_HOME` to an absolute path.
7. Sign in:

   ```bash
   ytup auth login
   ```

   - Your browser opens Google's sign-in. Google warns that it hasn't verified the app. That's expected for your own app in Testing, so select **Continue**.
   - By default, `ytup` asks for one permission, **Manage your YouTube videos** (`youtube.upload`), which covers uploading videos and setting thumbnails. Captions, playlists, and publishing or scheduling also need **See, edit, and permanently delete your YouTube videos, ratings, comments and captions** (`youtube.force-ssl`). `ytup` asks for it the first time an upload needs it, or you can grant it now with `ytup auth login --force-ssl`. If the consent screen shows checkboxes, leave them selected.
   - Check the result with `ytup auth status`: **OAuth client** shows `Desktop app client`, and **Signed in** shows `yes`.

To use `ytup` on another computer, copy only `client_secret.json` there, install it with `ytup auth init <file>`, and run `ytup auth login`. Don't copy the `tokens` folder: each computer should have its own sign-in, and on Windows the tokens can only be decrypted by your account on the computer that created them.

## Usage

### Interactive

```bash
ytup upload
```

With no metadata, `ytup` asks for the video file, title, description, tags, thumbnail, captions, and privacy or schedule. If you give only the video (`ytup upload --video demo.mp4`), it skips the file question and asks for the rest. The description opens in `$VISUAL` or `$EDITOR`, or else in Notepad on Windows and in `nano` or `vi` elsewhere. `ytup` then shows a summary of every value and step and asks for confirmation. If your editor returns right away (for example VS Code without `--wait`, or Notepad opening the file as a tab in an existing window), `ytup` waits until you press Enter.

### Options

```bash
ytup upload --video demo.mp4 \
  --title ".NET으로 AI 앱 만들기" \
  --description-file description.md \
  --tags dotnet ai \
  --thumbnail thumb.png \
  --caption ko=ko.srt en=en.vtt \
  --playlist "https://www.youtube.com/playlist?list=PL..." \
  --made-for-kids false \
  --publish-at 2027-01-15T09:00:00+09:00
```

- In PowerShell, end each line with a backtick (`` ` ``) instead of `\`, or put the command on one line.
- `-v` is short for `--video`.
- `--tags` and `--caption` take several values separated by spaces, or you can repeat them. Tags can also be separated by commas; quote a tag that contains a space.
- Replace `PL...` with your playlist's ID or URL.
- `--publish-at` must be in the future. Without an offset, it's your local time.
- When you pass any metadata besides the video, `ytup` prompts only for required values that are still missing: the video file and the title.
- Run `ytup upload --help` for every option.

### JSON metadata

```json
{
  "$schema": "./ytup.schema.json",
  "title": ".NET으로 AI 앱 만들기",
  "descriptionFile": "description.md",
  "tags": ["dotnet", "ai"],
  "category": "Science & Technology",
  "language": "ko",
  "thumbnail": "thumb.png",
  "captions": [{ "lang": "ko", "file": "ko.srt" }],
  "playlist": "PL...",
  "selfDeclaredMadeForKids": false,
  "containsSyntheticMedia": false,
  "publish": { "privacy": "public", "at": "2027-01-15T09:00:00+09:00" }
}
```

```bash
ytup schema --output ytup.schema.json   # once, next to your metadata files
ytup validate video.json                # optional: check without uploading
ytup upload --video demo.mp4 --meta video.json
```

- Replace placeholders such as `PL...` with your own values.
- Relative paths in the JSON file resolve against the JSON file's folder. The video can also go in the file as `"video"`.
- Unknown properties are errors, so typos don't go unnoticed. Comments and trailing commas are allowed.
- `publish.privacy` is `private` (the default: the video stays private), `unlisted`, or `public`. `publish.at` schedules a public release; YouTube only schedules public releases.
- Options override the file field by field. `--caption` replaces the file's track for the same language, and `--privacy` or `--publish-at` replaces the whole `publish` setting.

A complete example, including a 10-second test video, is in [samples/](samples/): `ytup upload --meta samples/video.json --dry-run`. Add `--video <your-video>` to try the same metadata with your own video.

### Scripts and automation

```bash
ytup upload --video demo.mp4 --meta video.json --no-input --yes
```

`--no-input` never prompts and never opens a browser: missing values and a missing sign-in are errors. Without a terminal, `ytup` also refuses to upload unless you pass `--yes`. Use `--dry-run` to see the summary without signing in or uploading.

| Exit code | Meaning |
|---|---|
| 0 | Success, including `--dry-run` and "already uploaded" |
| 1 | The upload or an API call failed, or you declined the confirmation |
| 2 | Invalid metadata or options, a missing required value, or a missing `--yes` without prompts |
| 3 | Sign-in is required or failed |
| 130 | Cancelled with Ctrl+C |

### Resuming

Ctrl+C stops `ytup` at any prompt or step without an error message. If it doesn't stop, press Ctrl+C again to end it at once.

Progress is saved after every step. If a run fails or you press Ctrl+C, fix the problem and run the same command again: finished steps are skipped and an interrupted upload continues from where it stopped. If everything is already done, `ytup` says so instead of uploading a duplicate. `--restart` uploads the file as a new video (the earlier one stays on YouTube); the saved progress is discarded only when the new upload starts, so `--restart --dry-run` is safe to try.

The title, description, and tags are set by the upload step. Changing them after the video exists has no effect yet (there is no `update` command in this version).

## Security

- **OAuth**: Desktop app client, PKCE (S256), redirect to `http://127.0.0.1:<random port>/authorize/` only, a random `state` that is checked on the callback, and a 5-minute sign-in timeout (`ytup auth login --timeout`).
- **Least privilege**: only `youtube.upload` by default; `youtube.force-ssl` only when a run needs captions, a playlist, or publishing, and `ytup` tells you before the browser opens. It never asks for the broader `youtube` or `youtubepartner` scopes.
- **Token storage**: tokens and upload progress live in the settings folder (`~/.ytup`), encrypted with DPAPI for your Windows user, or readable only by you (`0600`) elsewhere. Nothing is written to the current directory.
- **Client secret file**: on macOS and Linux, `ytup auth init` saves `client_secret.json` readable only by you (`0600` in a `0700` folder), and `ytup auth status` warns when other users can read it. On Windows, the settings folder inherits your user profile's permissions.
- **No secrets in output**: tokens, authorization codes, and client secrets are never printed, even with `--verbose`.
- **Input files**: each input type has an extension allowlist, and `ytup` refuses its own client secret, token, and state files no matter how the path is spelled (trailing dots or spaces, 8.3 short names, symbolic links, junctions, or hard links on Windows).

### Revoking access

- `ytup auth logout` revokes the grant at Google and deletes the local token (`--no-revoke` only deletes the local token).
- You can also remove the app at [myaccount.google.com/connections](https://myaccount.google.com/connections).
- To remove everything, delete the settings folder, `~/.ytup`.

## Limits worth knowing

- Custom thumbnails need a [verified channel](https://www.youtube.com/verify) and can be up to 50 MB (2 MB for videos in the Movies category).
- Descriptions can be up to 5,000 characters. YouTube's older API documentation said 5,000 bytes, so `ytup` warns when a description is over 5,000 bytes in UTF-8 (about 1,666 Korean characters). If YouTube rejects it, shorten it.
- YouTube silently drops tags longer than 100 characters, single-character ASCII or Latin-1 tags (such as `a`), and duplicates; `ytup` warns about them before the upload.
- `videos.insert` has its own quota of 100 calls a day by default. Other calls share 10,000 units a day; the summary shows the estimate (captions cost 400 units each).
- End screens and cards can't be set through the API.

## Development

```bash
dotnet build
dotnet test
dotnet pack src/YouTubeUpload.Cli -c Release
```

- Packages are managed centrally in `Directory.Packages.props` with lock files. After changing a package version, run `dotnet restore --force-evaluate` and commit the updated `packages.lock.json` files. Dependabot's weekly NuGet pull request needs the same step before CI passes.
- The JSON Schema is generated from the C# model. After changing the model, regenerate the committed file:

  ```bash
  dotnet run --project src/YouTubeUpload.Cli -- schema --output schemas/ytup.schema.json
  ```

- The tool's name is defined once, as `AppName` (`ytup`) in `Directory.Build.props`. It sets the package ID, the command and the executable's name, the settings folder `~/.ytup`, the `YTUP_*` environment variables, the schema file name, and the entropy that encrypts tokens. Changing it moves the settings folder and makes existing sign-ins and saved progress unreadable.

## License

[MIT](LICENSE)
