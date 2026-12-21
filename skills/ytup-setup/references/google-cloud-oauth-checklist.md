# Google Cloud Desktop OAuth checklist and troubleshooting

## One-time Google Cloud setup

Guide the user through these steps in Google Cloud Console (no billing required):

1. Create or select a Google Cloud project at `https://console.cloud.google.com/`.
2. Enable **YouTube Data API v3** (`https://console.cloud.google.com/apis/library/youtube.googleapis.com`).
3. Open **Google Auth Platform** (`https://console.cloud.google.com/auth/overview`), select **Get started**, enter an app name (such as `ytup`) and support/contact email, choose **External** audience, agree to the policy, and create the app. No manual scope setup on **Data access** is needed.
4. On **Audience** (`https://console.cloud.google.com/auth/audience`), keep publishing status at **Testing** and add every Google account that owns a channel under **Test users** (skip extra entries for Brand Account channels owned by an already-listed Google account).
   - **7-day expiry trade-off**: External apps in **Testing** expire refresh tokens after 7 days (`invalid_grant`). Re-running `ytup auth login` refreshes the sign-in. Google Workspace users can choose **Internal** audience to avoid 7-day expiry.
5. On **Clients** (`https://console.cloud.google.com/auth/clients`), select **Create client** -> **Desktop app** (never **Web application**), create it, and immediately click **Download JSON**. Google displays the secret only once.
6. Preview and install the downloaded JSON with `ytup auth init <file> --no-input --dry-run --json`, then install after user confirmation (add `--keep` to keep the download, or `--profile <name>` for a per-profile OAuth client with its own daily quota).
7. Hand off browser sign-in to the user:
   - Default (full capabilities: upload, thumbnail, channel lookup, captions, playlists, publish/schedule, update): `ytup auth login` (or `--profile <name> --switch`).
   - Least-privilege private uploads and thumbnails only: `ytup auth login --upload-only`.

## Profile rules

- Profile names use case-insensitive, case-preserving kebab-case (`^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$`, up to 64 characters, leading digits allowed, OS reserved names rejected).
- Resolution precedence: `--profile <name>` > the `YTUP_PROFILE` environment variable > the active profile saved by `auth switch` or first `auth login`.
- `ytup defaults` stores per-profile upload defaults (`description`, `description-file`, `tags`, `category`, `language`, `playlist`, `privacy`, `made-for-kids`, `synthetic-media`, `embeddable`, `public-stats-viewable`, `license`). Defaults apply only to `ytup upload`, never to `ytup update`, and survive `auth logout`.

## Common troubleshooting

| Symptom | Cause | Fix |
| --- | --- | --- |
| Access blocked during sign-in | Account is not listed under **Test users** while app is in **Testing** | Add the Google account on the **Audience** page and run `ytup auth login` again. |
| `invalid_grant` or expired sign-in after 7 days | External OAuth app in **Testing** expires refresh tokens after 7 days | Have the user run `ytup auth login` (with `--profile <name>` if needed). |
| "Google hasn't verified this app" screen | Expected for a personal OAuth app in **Testing** | Tell the user to choose **Continue**. |
| Web application client rejected | Downloaded OAuth JSON is a Web client instead of Desktop app | Create a **Desktop app** client, download JSON, and run `ytup auth init <file>`. |
| Permission warning on macOS/Linux (`loosePermissions` non-empty) | Group or other users can read `client_secret.json` or `~/.ytup` | Preview with `ytup auth init --dry-run --json`, then run `ytup auth init` (or `chmod 600 <path>` for custom `--client-secret`). |
| Wrong profile used despite `auth switch` | `YTUP_PROFILE` is set in the shell | Check `envProfileOverride` in `auth status --json` / `auth list --json` and unset or update `YTUP_PROFILE`. |
| Installed client ignored | `YTUP_CLIENT_SECRET` is set in the shell | Check `clientSecret.source == "env"` and unset `YTUP_CLIENT_SECRET` if unintended. |
