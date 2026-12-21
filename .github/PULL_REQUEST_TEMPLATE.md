## Description

<!-- Describe your changes and the motivation behind them -->

## Related Issue(s)

<!-- Example: Closes #123 or Relates to #123 -->

## Type of Change

<!-- Remember to apply the matching GitHub PR label (`enhancement`, `bug`, `documentation`, `chore`, `dependencies`, or `ignore-for-release`) so `.github/release.yml` categorizes release notes accurately. -->

- [ ] Bug fix (`bug`)
- [ ] New feature (`enhancement`)
- [ ] Breaking change (fix or feature that changes existing CLI, schema, or storage behavior)
- [ ] Documentation update (`documentation`)
- [ ] Maintenance, tooling, or CI (`chore`)

## Verification

<!-- List the commands you ran locally (for example `dotnet test`, `node --test "npm/tests/*.test.mjs"`, `node --test "tests/skills/*.test.mjs"`, `npm --prefix website run verify`) -->

- [ ] Automated tests pass for all touched areas
- [ ] Code follows `.editorconfig` and repository conventions
- [ ] If `VideoMetadata` changed, regenerated `schemas/ytup.schema.json`
- [ ] If NuGet package versions changed, ran `dotnet restore --force-evaluate` and committed updated `packages.lock.json` files
- [ ] Updated relevant documentation in `docs/` (and `CONTRIBUTING.md` / `AGENTS.md` if workflow rules changed)
- [ ] Applied appropriate PR label(s) for release-note categorization
