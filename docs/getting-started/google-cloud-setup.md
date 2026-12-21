# Google Cloud setup

`ytup` uploads and updates videos on your YouTube channel through your own Google OAuth client. It takes a few minutes, once.

*Google Cloud console steps last checked: December 14, 2026.*

## Create and install an OAuth client

1. In the [Google Cloud console](https://console.cloud.google.com/), create a project or pick one. You don't need billing.
2. Open the [YouTube Data API v3](https://console.cloud.google.com/apis/library/youtube.googleapis.com) page, check that your project is selected at the top, and select **Enable**.
3. Open [Google Auth Platform](https://console.cloud.google.com/auth/overview), the OAuth consent screen, select **Get started**, and create the app:
   - **App information**: an app name such as `ytup`, and your email as the user support email.
   - **Audience**: **External**.
   - **Contact information**: your email.
   - Agree to the Google API Services User Data Policy, then select **Create**.

   You don't need to add scopes on the **Data access** page. `ytup` requests only what it needs when you sign in.
4. On the [Audience](https://console.cloud.google.com/auth/audience) page, keep the publishing status at **Testing**, and don't select **Publish app**. Under **Test users**, select **Add users** and add the Google account that owns your channel (and any other Google accounts you want to use as profiles).

   - **Why stay in Testing**: Only listed test users can sign in, and you avoid Google's OAuth app verification process for sensitive YouTube scopes (`youtube.upload`, `youtube.readonly`, `youtube.force-ssl`).
   - **Trade-off**: While an External app is in Testing, Google expires refresh tokens after **7 days**, and `ytup` tells you to run `ytup auth login` again. To avoid 7-day expiry, use an **Internal** audience (Google Workspace accounts only), or select **Publish app** without verification (under 100 users)—refresh tokens then stop expiring every 7 days, but any Google account with your client file can attempt sign-in and the unverified-app warning still appears.
5. On the [Clients](https://console.cloud.google.com/auth/clients) page, select **Create client**, choose **Desktop app** as the application type, enter a name, and select **Create**.

   **Select Download JSON in the dialog that opens.** Google shows a client secret only when it's created, so you can't download the file later. If you close the dialog first, delete the client and create a new one.
6. Install the file:

   ```bash
   ytup auth init
   ```

   `ytup` finds the newest `client_secret_*.json` in your Downloads folder and asks you to confirm. It checks that the file belongs to a Desktop app client, saves it as `client_secret.json` in `.ytup` in your home directory, and deletes the download. The path is `~/.ytup/client_secret.json` on every platform (`%USERPROFILE%/.ytup/client_secret.json` on Windows). On macOS and Linux, only you can read the file and folder (`0600` and `0700`).

   - To install a specific file, pass it: `ytup auth init path/to/client_secret.json`. Add `--keep` to keep the download, or `--dry-run` to preview what would change.
   - If you saved the file yourself, run `ytup auth init` without a file to make it readable only by you. `ytup auth status` warns when other users can read it.
   - To keep the file somewhere else, pass `--client-secret <path>` or set `YTUP_CLIENT_SECRET`. To move the whole settings folder, set `YTUP_HOME` to an absolute path.
   - Replacing an installed client with a different client ID asks for confirmation (or pass `--force`) and deletes affected local sign-ins, which the new client can't refresh. Updating the secret for the same client ID keeps existing sign-ins.
7. Sign in:

   ```bash
   ytup auth login
   ```

   - On your first sign-in without `--profile`, `ytup` prompts for a profile name (default: `default`) and makes it your active profile.
   - Your browser opens Google's sign-in (if no browser opens, `ytup` prints the URL so you can open it yourself). Google warns that it hasn't verified the app. That's expected for your own app in Testing, so select **Continue**.
   - If your Google account manages multiple channels (such as a Brand Account), Google asks which channel to authorize; pick the channel for this profile.
   - By default, `ytup` requests **See, edit, and permanently delete your YouTube videos, ratings, comments and captions** (`youtube.force-ssl`) together with Google account identification (`openid`, `email`). That covers uploading videos, editing uploaded videos with `ytup update`, setting thumbnails, reading your channel name and handle, adding or replacing captions, managing playlists, and publishing or scheduling. To limit permissions to private uploads and thumbnails (plus read-only `update --dry-run` without captions), run `ytup auth login --upload-only`, which requests `youtube.upload` plus read-only account and channel identification (`youtube.readonly`, `openid`, `email`). If the consent screen shows checkboxes, leave them selected.
   - Check the result with `ytup auth status`: **OAuth client** shows `Desktop app client`, **Signed in** shows `yes`, and **Account** and **Channel** show the signed-in Google account and YouTube channel.

## Multiple accounts and channels

A single Google Cloud project and the shared `~/.ytup/client_secret.json` work for all of your profiles by default:

1. On the [Audience](https://console.cloud.google.com/auth/audience) page, add each additional Google account under **Test users** (skip this if the extra channel is a Brand Account under a Google account you already added).
2. Sign in with a profile name (kebab-case) and pick that profile's channel on Google's consent screen:

   ```bash
   ytup auth login --profile work --switch
   ytup auth list
   ```

See [Profiles and upload defaults](../guides/profiles-and-defaults.md) for naming rules, switching profiles, and per-profile upload defaults.

### Optional per-profile OAuth client

YouTube Data API quota is per Google Cloud project (by default 10,000 units a day plus 100 `videos.insert` calls a day). If a profile needs its own Google Cloud project or quota, download its Desktop app OAuth JSON and install it for that profile only:

```bash
ytup auth init path/to/work_client_secret.json --profile work
ytup auth login --profile work
```

`ytup` stores it at `~/.ytup/profiles/work/client_secret.json` (`0600` on macOS and Linux) and uses it only for `work`; other profiles keep using the shared `~/.ytup/client_secret.json`. Replacing the shared client deletes local sign-ins only for profiles that use the shared client, and replacing a profile's own client deletes only that profile's local sign-in.

## Using ytup on another computer

Copy only `client_secret.json` (and any per-profile `profiles/<name>/client_secret.json` files) to the other computer, install them with `ytup auth init <file>` (or `--profile <name>`), and run `ytup auth login`. Don't copy the `tokens` folder: each computer should have its own sign-in, and on Windows the tokens can only be decrypted by your account on the computer that created them.

## Troubleshooting

- **Access blocked during sign-in (account isn't a test user)**: While the OAuth app is in **Testing**, only listed test users can sign in. Open the [Audience](https://console.cloud.google.com/auth/audience) page, add the Google account that owns your channel under **Test users**, and run `ytup auth login` again.
- **Sign-in expired after 7 days (`invalid_grant`)**: While the app is in **Testing**, Google expires refresh tokens after 7 days. Run `ytup auth login` (with `--profile <name>` or `--upload-only` if needed) to sign in again.
- **"Google hasn't verified this app" warning**: Expected for your own app in **Testing**. Select **Continue** to proceed with sign-in.
- **Missing permission after sign-in**: Google's consent screen lets you untick individual permissions. If `ytup` reports that a permission wasn't granted, sign in again (`ytup auth login`) and leave the requested checkboxes selected.
- **Web application client rejected**: `ytup` requires a **Desktop app** client and rejects **Web application** files. On the [Clients](https://console.cloud.google.com/auth/clients) page, create a **Desktop app** client and install its JSON with `ytup auth init <file>`.
- **Closed the client dialog before clicking Download JSON**: Google shows a client secret only once. Delete the client on the [Clients](https://console.cloud.google.com/auth/clients) page, create a new **Desktop app** client, and select **Download JSON** in the dialog that opens.
- **Warning that other users can read `client_secret.json` (macOS and Linux)**: Run `ytup auth init` (or `ytup auth init --profile <name>` for a per-profile client) without a file argument to fix the permissions on the installed file and folders, or run `chmod 600 <path>` if you keep the file elsewhere via `--client-secret` or `YTUP_CLIENT_SECRET`.
- **Wrong profile used despite `ytup auth switch`**: `YTUP_PROFILE` in your shell overrides the active profile saved in `config.json`. Run `ytup auth list` or `ytup auth status` to check for an active environment override, then unset or update `YTUP_PROFILE`.
- **Installed `client_secret.json` ignored**: `YTUP_CLIENT_SECRET` in your shell overrides both per-profile and shared installed client files. Run `ytup auth status` to verify the resolved source, and unset `YTUP_CLIENT_SECRET` if you want to use the installed file.

## Revoking access

- `ytup auth logout` revokes the grant at Google and deletes the local token for the active profile (`--profile <name>` targets one profile; `--no-revoke` only deletes the local token; `--dry-run` previews without changing anything).
- `ytup auth logout --all` revokes and deletes the local tokens for every signed-in profile at once (can be combined with `--no-revoke` or `--dry-run`; keeps upload defaults and OAuth client files).
- `ytup auth remove --profile <name>` revokes and deletes a profile's token together with its local folder (upload defaults, saved progress, and any per-profile OAuth client).
- You can also remove the app at [myaccount.google.com/connections](https://myaccount.google.com/connections).
- To remove everything, delete the settings folder, `~/.ytup` (`%USERPROFILE%/.ytup` on Windows).
