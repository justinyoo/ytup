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

## Machine-readable output (`--json`)

- Always run `ytup upload` with `--no-input --json` (and run `ytup auth status` with `--json`).
- Standard output contains one valid JSON object (`command`, `ok`, `dryRun`, typed fields or `error`/`exitCode`/`hint`/`videoId`/`step`/`issues`).

## Exit codes

| Exit code | Meaning | Agent action |
| --- | --- | --- |
| `0` | Success (including `--dry-run` or "already uploaded") | Report `videoId`, `watchUrl`, `studioUrl`, and `visibility`. |
| `1` | Upload or API step failed | Progress is saved; video remains private unless publish ran. Report `step`, `videoId`, `error`, and `hint`, then offer to resume. |
| `2` | Invalid input, missing required field, or missing `--yes` | Fix `issues[]` or obtain user confirmation before running with `--yes`. |
| `3` | Sign-in required, expired (7-day Testing token), or missing scope | Hand off `ytup auth login` to the user. |
| `130` | Cancelled with Ctrl+C | Progress is saved; re-running the same command resumes. |

## Security invariants

- Never read, list, grep, print, or edit files inside `~/.ytup`, `%USERPROFILE%/.ytup`, or `YTUP_HOME`.
- Never execute `ytup upload --no-input --yes` without first running `--dry-run --no-input --json`, presenting the summary to the user, and obtaining explicit approval.
