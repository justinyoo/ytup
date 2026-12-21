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

- Pass `--json` on `auth`, `defaults`, `validate`, `upload`, and `update` commands.
- With `--json`, standard output emits a single UTF-8 JSON object (`command`, `ok`, optional `dryRun`, and typed payload or `error`/`exitCode`/`hint`/`issues`).
- Pair `--json` with `--no-input` on commands that accept `--no-input` (such as `upload`) so prompts never block an agent shell.

## Exit codes

| Exit code | Meaning | Agent action |
| --- | --- | --- |
| `0` | Success (including `--dry-run`, already uploaded, or no-op) | Proceed or report result. |
| `1` | Upload, update, or API failure, or declined confirmation | Inspect `error`, `hint`, `step`, and `videoId` in JSON output. |
| `2` | Invalid metadata or options, missing required value, or missing `--yes`/`--force` | Fix `issues[]` and re-validate. |
| `3` | Authentication required or failed | Hand off `ytup auth login` to the user. |
| `130` | Cancelled with Ctrl+C | Report cancellation. |

## Security invariants

- Never read, open, search, print, or edit files inside `~/.ytup`, `%USERPROFILE%/.ytup`, or `YTUP_HOME`.
- Never read or echo `client_secret*.json` or OAuth token files.
