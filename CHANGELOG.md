# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

For full release notes, installation commands, build provenance attestations, and SHA-256 checksums, see [GitHub Releases](https://github.com/justinyoo/ytup/releases).

## [Unreleased]

## [0.9.0] - 2026-12-25

### Added

- Add GitHub badges, splash mobile menu, and Korean hero copy polish ([#32](https://github.com/justinyoo/ytup/pull/32))
- Add ytup playlist management commands and JSON schema ([#34](https://github.com/justinyoo/ytup/pull/34))

### Changed

- Add repository health files, AGENTS.md, changelog automation, and social preview asset ([#29](https://github.com/justinyoo/ytup/pull/29))
- chore(ci): add CodeQL code scanning workflow ([#31](https://github.com/justinyoo/ytup/pull/31))

### Dependencies

- fix(website): override css-what to ^8.1.0 to resolve Dependabot alerts ([#30](https://github.com/justinyoo/ytup/pull/30))

## [0.8.0] - 2026-12-21

### Added

- Build Astro Starlight documentation website with i18n groundwork ([#25](https://github.com/justinyoo/ytup/pull/25))
- Localize documentation across 5 locales with hash-based sync automation ([#26](https://github.com/justinyoo/ytup/pull/26))
- Add Privacy Notice, GA4/Clarity consent banner, and landing package badges ([#28](https://github.com/justinyoo/ytup/pull/28))

### Documentation

- Reorganize `docs/` into a Diátaxis structure and fix documentation drift ([#23](https://github.com/justinyoo/ytup/pull/23))

### Changed

- Upgrade `@microsoft/vally-cli` to `0.23.0` and remove deprecated eval scoring ([`b1781b6`](https://github.com/justinyoo/ytup/commit/b1781b68fd02862bbb0c44318f117a3954f1f381))
- Remove `.github/tools/vally` from Dependabot npm updates ([`0c9675b`](https://github.com/justinyoo/ytup/commit/0c9675b54da43e83916a25b513c64097e7ab793b))

## [0.7.0] - 2026-12-21

### Added

- Add AI agent skills, multi-agent plugins, `--json`, and scoped `--dry-run` ([#22](https://github.com/justinyoo/ytup/pull/22))
- Add structured GitHub Release notes generator and `.github/release.yml` categories ([`9a74cab`](https://github.com/justinyoo/ytup/commit/9a74cab45feae4c7d6a09f29d432ec39cbff8457))

### Changed

- Map `chore` label to Maintenance in `.github/release.yml` ([`48e70e9`](https://github.com/justinyoo/ytup/commit/48e70e931cabb1cc0a563df1c68206f133b245d7))
- Remove `#readme` fragment from npm package homepage URLs ([`428b24f`](https://github.com/justinyoo/ytup/commit/428b24f7780df27255b762e73fb74e8d74e8f081))

## [0.6.0] - 2026-12-20

### Added

- Support localized titles and descriptions on upload ([#16](https://github.com/justinyoo/ytup/pull/16))
- Add `ytup update` command to edit uploaded videos ([#18](https://github.com/justinyoo/ytup/pull/18))
- Publish `ytup` to npm (`@ytup/cli`) with per-platform native binaries ([#21](https://github.com/justinyoo/ytup/pull/21))

## [0.5.0] - 2026-12-19

### Added

- Support multiple accounts and channels with profiles ([#15](https://github.com/justinyoo/ytup/pull/15))

### Documentation

- Polish documentation clarity and align docs with multi-profile implementation ([`1e7db23`](https://github.com/justinyoo/ytup/commit/1e7db2395a33e2c2fd0a533b11025b1f51f3b81e))

## [0.4.1] - 2026-12-19

### Added

- Add RID-specific self-contained single-file tool packages and `PackageIcon` (initially tagged `v0.4.0`, [#14](https://github.com/justinyoo/ytup/pull/14))

### Fixed

- Allow skipping duplicate sub-packages on release publish retry ([`39704ae`](https://github.com/justinyoo/ytup/commit/39704ae5b0852818d485028aa5d8caf61beb3bf7))

## [0.3.0] - 2026-12-18

### Added

- Add `ytup`, a .NET 11 CLI that uploads and publishes YouTube videos ([#1](https://github.com/justinyoo/ytup/pull/1))
- Add `auth init`, generic samples with a test video, and task-ordered help ([#4](https://github.com/justinyoo/ytup/pull/4))
- Add NuGet release workflow with Trusted Publishing and MinVer versioning ([#13](https://github.com/justinyoo/ytup/pull/13))

### Documentation

- Slim `README.md` to a quickstart and move setup and usage guides to `docs/` ([#10](https://github.com/justinyoo/ytup/pull/10))

### Changed

- Limit Dependabot .NET SDK updates to major versions ([#12](https://github.com/justinyoo/ytup/pull/12))

### Dependencies

- Bump the `nuget` group with 4 updates ([#2](https://github.com/justinyoo/ytup/pull/2))
- Bump `dotnet-sdk` from `11.0.100` to `11.0.101` ([#11](https://github.com/justinyoo/ytup/pull/11))

[Unreleased]: https://github.com/justinyoo/ytup/compare/v0.9.0...HEAD
[0.9.0]: https://github.com/justinyoo/ytup/compare/v0.8.0...v0.9.0
[0.8.0]: https://github.com/justinyoo/ytup/compare/v0.7.0...v0.8.0
[0.7.0]: https://github.com/justinyoo/ytup/compare/v0.6.0...v0.7.0
[0.6.0]: https://github.com/justinyoo/ytup/compare/v0.5.0...v0.6.0
[0.5.0]: https://github.com/justinyoo/ytup/compare/v0.4.1...v0.5.0
[0.4.1]: https://github.com/justinyoo/ytup/compare/v0.3.0...v0.4.1
[0.3.0]: https://github.com/justinyoo/ytup/releases/tag/v0.3.0
