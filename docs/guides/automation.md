# Scripts and automation

Drive `ytup` reliably from shell scripts, CI pipelines, and coding agents using `--no-input`, `--yes`, scoped `--dry-run`, machine-readable `--json`, and predictable exit codes.

## Non-interactive execution

Machine-readable inspection and dry-run previews:

```bash
ytup auth status --json
ytup validate video.json --json
```

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --dry-run --no-input --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --dry-run --no-input --json
```

Non-interactive live execution:

```bash
ytup upload \
  --video demo.mp4 \
  --meta video.json \
  --no-input --yes --json

ytup update \
  --video-id dQw4w9WgXcQ \
  --title "Fixed title" \
  --no-input --yes --json
```

- `--no-input` disables all prompts and never opens a browser: missing required values or a missing sign-in exit with code `2` or `3`.
- Without an interactive terminal—or whenever `--json` is passed—`ytup` refuses to execute destructive or live YouTube writes unless you explicitly pass `--yes` (`upload`, `update`, `playlist create`/`update`/`add`/`remove`/`move`) or `--force` (`auth init` when replacing a different client ID, `auth remove`).
- **Commands accepting `--no-input`**: `auth init`, `auth remove`, `upload`, `update`, and all `playlist` subcommands (`list`, `show`, `create`, `update`, `add`, `remove`, `move`). All other commands are non-interactive when `--json` is passed or when run without a TTY (note that `auth login` still opens the browser for user OAuth consent when sign-in is required).

## Scoped `--dry-run`

`--dry-run` is supported on mutating commands that preview file, state, or YouTube changes:

- **Supported**: `upload`, `update`, `playlist create`, `playlist update`, `playlist add`, `playlist remove`, `playlist move`, `auth init`, `auth logout`, `auth remove`, `defaults set`, and `defaults clear`.
- **Not supported**: read-only commands (`auth status`, `auth list`, `defaults show`, `playlist list`, `playlist show`, `validate`, `schema`), plus `auth login` (interactive OAuth flow) and `auth switch` (single active-profile pointer switch).

Dry-run network and write guarantees:

- `upload --dry-run`, `playlist create --dry-run`, and local `auth`/`defaults --dry-run` commands need **no sign-in**, contact no external service, and write nothing to `~/.ytup`.
- `update --dry-run` and `playlist update`/`add`/`remove`/`move --dry-run` sign in with read permission (`youtube.readonly`, plus `youtube.force-ssl` if video captions are inspected) to fetch current YouTube values and compute the before/after diff without writing anything.

## Machine-readable `--json`

Every command except `schema` (which already outputs raw JSON Schema) supports `--json`.

- Writes a single indented UTF-8 JSON object to **standard output**, keeping Spectre tables, ANSI markup, prompts, and progress bars off stdout.
- Every response includes `command` (for example `"upload"`, `"update"`, `"auth status"`) and `ok` (`true` or `false`), plus `dryRun` on commands that support `--dry-run`.
- Null optional properties are omitted. Token values, refresh tokens, and client secrets are never serialized.
- Parse errors, validation errors, and runtime failures emit a redacted structured error envelope while preserving the exact process exit code.

### Example: `ytup validate --json`

```json
{
  "command": "validate",
  "ok": true,
  "file": "/path/to/video.json",
  "issues": []
}
```

### Example: `ytup upload --dry-run --no-input --json`

```json
{
  "command": "upload",
  "ok": true,
  "dryRun": true,
  "profile": "default",
  "alreadyUploaded": false,
  "restart": false,
  "resuming": false,
  "privacy": "unlisted",
  "visibility": "Unlisted",
  "video": {
    "path": "/path/to/demo.mp4",
    "bytes": 10485760
  },
  "metadata": {
    "title": "Building AI apps with .NET",
    "descriptionCharacters": 240,
    "descriptionLines": 8,
    "tags": ["dotnet", "ai"],
    "combinedTagLength": 9,
    "tagsMaxCombinedCharacters": 500,
    "categoryId": "28",
    "category": "28 (Science & Technology)",
    "language": "en",
    "localizations": [],
    "captions": [],
    "privacy": "unlisted",
    "visibility": "Unlisted"
  },
  "steps": [
    {
      "kind": "upload",
      "title": "Upload the video as private",
      "apiCalls": "videos.insert",
      "quotaUnits": 0,
      "scope": "youtube.upload",
      "resumes": false
    },
    {
      "kind": "publish",
      "title": "Publish as unlisted",
      "apiCalls": "videos.list, videos.update",
      "quotaUnits": 51,
      "scope": "youtube.force-ssl"
    }
  ],
  "quota": {
    "units": 51,
    "dailyLimit": 10000,
    "videoInsertCalls": 1,
    "videoInsertDailyLimit": 100
  },
  "authorization": {
    "signedIn": true,
    "requiredScopes": ["youtube.force-ssl", "youtube.upload"],
    "grantedScopes": ["email", "openid", "youtube.force-ssl"],
    "missingScopes": []
  }
}
```

### Example: structured error response

When a command fails with `--json`, stdout contains a redacted error envelope (`ok: false`) and the process exits with the matching [exit code](../reference/commands.md#exit-codes):

```json
{
  "command": "upload",
  "ok": false,
  "exitCode": 2,
  "error": "Title must be at most 100 characters.",
  "hint": "Run 'ytup --help' for usage.",
  "issues": [
    {
      "severity": "error",
      "field": "title",
      "message": "Title must be at most 100 characters."
    }
  ]
}
```

Runtime upload or update failures can also populate `videoId` and `step` so scripts can log the partially uploaded private video and schedule a resume.

## Exit codes

| Exit code | Meaning | Typical script action |
| --- | --- | --- |
| `0` | Success, including `--dry-run`, "already uploaded", and "nothing to change". | Proceed. |
| `1` | Upload, update, or API failure, or declined confirmation. | Inspect `error`/`step`/`videoId`; fix and re-run to resume. |
| `2` | Invalid metadata or options, missing required value, or missing `--yes`/`--force`. | Fix `issues` or add an explicit confirmation flag. |
| `3` | Sign-in is required or failed (including 7-day Testing token expiry). | Re-authenticate with `ytup auth login`. |
| `130` | Canceled with Ctrl+C / SIGTERM. | Safe to re-run later to resume. |

## Environment variables

- `YTUP_HOME`: absolute path overriding `~/.ytup` (useful for isolated CI workspaces or tests).
- `YTUP_PROFILE`: overrides the active profile for the current shell.
- `YTUP_CLIENT_SECRET`: overrides the OAuth `client_secret.json` path.

For AI coding agent integration, see [Using with AI agents](ai-agent-skills.md).
