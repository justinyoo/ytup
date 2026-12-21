# ytup CLI conventions (runner, `--json`, `--dry-run`, exit codes, security)

## Runner resolution

Detect and reuse the first available command in this exact order:

1. Installed global CLI:
   ```sh
   ytup --version
   ```
2. Node.js 22+ zero-install (scoped package `@ytup/cli`, never unscoped `ytup`):
   ```sh
   npx -y @ytup/cli --version
   ```
3. .NET 10 SDK+ zero-install (put `--` before `ytup` commands and flags so `dnx` does not intercept options such as `--help`, `--version`, or `-v`):
   ```sh
   dnx ytup -- --version
   ```
4. Local repository clone fallback:
   ```sh
   dotnet run --project src/YouTubeUpload.Cli -- --version
   ```

All installation methods share the same `~/.ytup` (`%USERPROFILE%/.ytup` on Windows) settings folder, or `YTUP_HOME` when set to an absolute path.

## Machine-readable output (`--json`) and scoped `--dry-run`

- Pass `--json` on `auth` (`init`, `login`, `switch`, `list`, `status`, `logout`, `remove`), `defaults` (`show`, `set`, `clear`), `validate`, `upload`, and `update`.
- With `--json`, standard output contains a single UTF-8 JSON object (`command`, `ok`, optional `dryRun`, and typed result or `error`/`exitCode`/`hint`/`issues` fields). Never parse Spectre tables when `--json` is available.
- Pair `--json` with `--no-input` on commands that accept `--no-input` (`auth init`, `auth remove`, `upload`, and `update`) so prompts never block an agent shell.
- Scoped `--dry-run` is available on mutating commands only: `auth init`, `auth logout`, `auth remove`, `defaults set`, `defaults clear`, `upload`, and `update`. Read-only commands (`auth status`, `auth list`, `defaults show`, `validate`, `schema`) reject `--dry-run`.

## Exit codes

| Exit code | Meaning | Agent action |
| --- | --- | --- |
| `0` | Success (including `--dry-run`, already uploaded, or no-op) | Proceed or report result. |
| `1` | Upload, update, or API failure, or declined confirmation | Inspect `error`, `hint`, `step`, and `videoId` in JSON output; guide recovery or resume. |
| `2` | Invalid input, validation error, missing required option, or missing `--yes`/`--force` | Fix `issues[]` or obtain user confirmation before passing `--yes`/`--force`. |
| `3` | Authentication required or failed (including 7-day Testing refresh token expiry) | Hand off `ytup auth login` to the user in their browser. |
| `130` | Cancelled with Ctrl+C | Report cancellation; saved upload progress can be resumed. |

## Security invariants

- **Never inspect `~/.ytup` or `YTUP_HOME`**: do not read, list, grep, print, or edit `client_secret.json`, `tokens/`, `state/`, `config.json`, or `profiles/*/profile.json` directly. Always use `ytup auth` and `ytup defaults` commands with `--json`.
- **Never read or echo secrets**: never print contents of downloaded `client_secret_*.json` files or OAuth tokens.
- **Browser sign-in belongs to the user**: never try to automate Google OAuth screens; instruct the user to run `ytup auth login` (or start it only when the user explicitly asks to open the browser).
- **Explicit approval before mutating writes**: always run `--dry-run --json` first (adding `--no-input` on commands that accept it), present the planned changes, quota, and impact to the user, and execute live writes only after explicit confirmation.
