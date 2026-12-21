# Profiles and upload defaults

Manage multiple Google accounts and YouTube channels (including Brand Account channels) with named profiles, and store reusable channel-level upload defaults per profile.

## Profiles and multiple accounts

A **profile** is a named sign-in representing one Google account and one YouTube channel. An existing single-account sign-in is automatically detected as the `default` profile without migration.

### Naming rules

Profile names use **kebab-case** with **case-insensitive matching** and **case-preserving display**:

- Allowed characters: ASCII letters (`a`–`z`, `A`–`Z`), digits (`0`–`9`), and single hyphens (`-`), up to 64 characters.
- Leading digits are allowed (for example `2nd-channel`, `work`, `matdaAIga`, `team-2026`).
- Matching ignores case (`--profile matdaaiga` finds `matdaAIga`), while the original casing you entered is preserved on display (`default` is always lowercase).
- `default` is simply the suggested name for the first profile (and auto-detected for pre-profile sign-ins); it can be removed just like any other profile.
- Leading or trailing hyphens (`-work`, `work-`), consecutive hyphens (`work--2`), spaces, path separators, names longer than 64 characters, and reserved OS device names (`con`, `nul`, `com1`, etc.) are rejected.

### Choosing and switching profiles

Profile resolution follows this precedence order:

1. `--profile <name>` on the command line
2. `YTUP_PROFILE` environment variable
3. Active profile saved by `ytup auth switch --profile <name>` (set automatically on your first `ytup auth login`, or `default` when a legacy sign-in exists)

Interactive `ytup auth login` behavior:

- **First sign-in (no profiles yet)**: prompts for a profile name (default: `default`) and makes it active.
- **Active profile expired or signed out**: signs the active profile back in directly.
- **Active profile already signed in** (without `--profile` or `--force`): offers to cancel, add a new profile (suggesting `default`, `default-1`, …), or re-sign in. With `--profile`, asks `[y/N] (N)` before re-signing in.
- **Signing into a non-active profile**: pass `--switch` to activate it immediately; otherwise, an interactive terminal asks `Switch active profile to '<name>'? [y/N] (N)`.

Sign in, switch, and inspect profiles:

```bash
# First sign-in: asks for a profile name (default: 'default')
# and makes it active
ytup auth login

# Sign in a second account or Brand Account channel
# (add --switch to activate immediately)
ytup auth login --profile work --switch

# Switch the active profile later (must already exist)
ytup auth switch --profile work

# Inspect all profiles, the active profile, or one profile
ytup auth list
ytup auth status
ytup auth status --profile work
```

Run a one-off upload or update to another profile without switching:

```bash
ytup upload \
  --profile work \
  --video demo.mp4 \
  --title "Work demo"
```

Sign out or permanently remove a profile:

```bash
# Sign out one profile or all signed-in profiles
# (keeps upload defaults and OAuth client files)
ytup auth logout --profile work
ytup auth logout --all

# Permanently remove a profile (token, defaults, saved progress,
# and any per-profile OAuth client)
ytup auth remove --profile work
```

Upload progress is isolated per profile, so you can upload the same video file to multiple channels without the second channel reporting "Nothing to do". To give one profile its own Google Cloud project and quota, see [Optional per-profile OAuth client](../getting-started/google-cloud-setup.md#optional-per-profile-oauth-client).

## Profile upload defaults

Each profile can store reusable channel-level defaults so switching profiles automatically carries over your channel's standard settings.

Configure defaults for the `work` profile:

```bash
ytup defaults set --profile work \
  --category "Science & Technology" \
  --language ko \
  --tags dotnet ai \
  --playlist "PL..." \
  --privacy unlisted \
  --made-for-kids false \
  --description-file ./channel-footer.md
```

Preview, inspect, or clear defaults:

```bash
# Preview changes before saving
ytup defaults set --profile work --privacy public --dry-run

# View defaults for the active or named profile
# ('show' is optional)
ytup defaults
ytup defaults show --profile work

# Clear individual fields or every default
ytup defaults clear --profile work --description --tags
ytup defaults clear --profile work --all
```

### Supported default fields

`--description` (`-d`), `--description-file` (stored as an absolute path), `--tags`, `--category`, `--language`, `--playlist`, `--privacy` (`private`, `unlisted`, `public`), `--made-for-kids`, `--synthetic-media`, `--embeddable`, `--public-stats-viewable`, and `--license`.

Per-video fields (`--video`, `--title`, `--localized-title`, `--localized-description`, `--localized-description-file`, `--thumbnail`, `--caption`, `--publish-at`) are intentionally excluded.

### How defaults behave

- `defaults set` merges incrementally with existing defaults and validates every field before saving. Setting `--description` replaces any saved `--description-file`, and vice versa.
- During `ytup upload`, CLI options, `--meta` JSON values, and interactive prompts override profile defaults field by field (including `description` and `tags`). See [Value merge precedence](../reference/metadata-schema.md#value-merge-precedence).
- In interactive guided mode (`ytup upload`):
  - Declining the description editor keeps the default description; opening the editor pre-fills it with the default description or description file as an editable template.
  - Leaving tags empty keeps the default tags.
  - The default privacy appears first in the visibility picker.
- Profile upload defaults apply **only to `ytup upload`**—never to `ytup update`.
- Defaults are preserved by `ytup auth logout` and `ytup auth logout --all`, and removed only by `ytup defaults clear` or `ytup auth remove`.
