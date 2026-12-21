# Quickstart

Preview an upload plan locally without signing in, connect your own Google OAuth client, and upload or edit your first YouTube video from the terminal.

## 1. Install `ytup` (or run without installing)

Choose either npm (Node.js 22+, no .NET runtime required) or the .NET global tool (.NET 10 SDK+):

<!-- tabs:install -->
<!-- tab:npm -->
```bash
npm install --global @ytup/cli
```
<!-- tab:.NET -->
```bash
dotnet tool install --global ytup
```
<!-- /tabs -->

To try `ytup` without installing it globally, replace `ytup` in the commands below with `npx -y @ytup/cli` or `dnx ytup --`. See [Installation](installation.md) for platform details and building from source.

## 2. Preview an upload without signing in

Validate a metadata file and inspect the upload plan, required permissions, and quota estimate without creating a Google Cloud project or writing anything to `~/.ytup`.

From a local clone of the repository:

```bash
ytup upload --meta samples/video.json --dry-run
```

Or with your own video file:

```bash
ytup upload \
  --video my-video.mp4 \
  --title "My video" \
  --dry-run
```

`upload --dry-run` validates everything locally, prints the planned steps, exits with code `0`, and never touches YouTube or `~/.ytup`.

## 3. Set up Google Cloud OAuth once

Create a **Desktop app** OAuth client in your Google Cloud project and download its JSON file by following [Google Cloud setup](google-cloud-setup.md), then install it and sign in:

```bash
ytup auth init
ytup auth login
ytup auth status
```

`ytup auth init` finds the newest `client_secret_*.json` in your Downloads folder, installs it to `~/.ytup/client_secret.json` with owner-only permissions, and deletes the download. `ytup auth login` opens your browser, prompts for a profile name (default: `default`), and signs in.

## 4. Upload your first video

Run `ytup upload` with just a video file and answer the interactive prompts:

```bash
ytup upload --video my-video.mp4
```

`ytup` validates your inputs, shows a summary with the target profile, account, channel, steps, and quota, and asks for confirmation. It uploads the video as **private**, attaches the thumbnail, captions, and playlist, and only then sets the final visibility or schedule. If any step fails, the video stays private and re-running the same command resumes where it stopped.

> **Note:** Running the repository sample (`samples/video.json`) against an unverified YouTube channel stops at the custom thumbnail step (custom thumbnails require a [verified channel](https://www.youtube.com/verify)) and leaves the video private.

To drive uploads from a schema-validated JSON file instead of prompts:

```bash
ytup schema --output ytup.schema.json
ytup validate video.json
ytup upload --video my-video.mp4 --meta video.json --dry-run
ytup upload --video my-video.mp4 --meta video.json
```

## 5. Preview an edit to an uploaded video

Once a video is uploaded, preview metadata, localization, thumbnail, caption, playlist, or visibility edits before applying them:

```bash
ytup update \
  --video-id https://youtu.be/<video-id> \
  --title "Updated title" \
  --dry-run
```

Unlike `upload --dry-run`, `update --dry-run` signs in with read permission (`youtube.readonly`) to fetch the video's current values from YouTube and print a before/after diff.

## Next steps

- Follow [Uploading videos](../guides/uploading.md) and [Updating uploaded videos](../guides/updating.md) for full workflows.
- Configure multiple channels and reusable settings in [Profiles and upload defaults](../guides/profiles-and-defaults.md).
- Automate uploads in scripts or CI with [Scripts and automation](../guides/automation.md), or connect coding agents via [Using with AI agents](../guides/ai-agent-skills.md).
