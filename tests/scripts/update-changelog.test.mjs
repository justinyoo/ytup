import assert from "node:assert/strict";
import { describe, it } from "node:test";
import {
  formatReleaseNoteBullet,
  parseGeneratedNotes,
  updateChangelogContent,
} from "../../.github/scripts/update-changelog.mjs";

const SAMPLE_CHANGELOG = `# Changelog

All notable changes to this project will be documented in this file.

## [Unreleased]

## [0.8.0] - 2026-12-21

### Added

- Build Astro Starlight documentation website ([#25](https://github.com/justinyoo/ytup/pull/25))

[Unreleased]: https://github.com/justinyoo/ytup/compare/v0.8.0...HEAD
[0.8.0]: https://github.com/justinyoo/ytup/compare/v0.7.0...v0.8.0
`;

describe("update-changelog", () => {
  it("formats GitHub PR bullets into Keep a Changelog links", () => {
    const formatted = formatReleaseNoteBullet(
      "* Add AGENTS.md and repo health files by @justinyoo in https://github.com/justinyoo/ytup/pull/30",
    );
    assert.equal(
      formatted,
      "- Add AGENTS.md and repo health files ([#30](https://github.com/justinyoo/ytup/pull/30))",
    );
  });

  it("maps .github/release.yml categories to Keep a Changelog sections and ignores New Contributors", () => {
    const generated = `<!-- Release notes generated using configuration in .github/release.yml at v0.9.0 -->

## What's Changed
### New Features
* Add batch upload mode by @justinyoo in https://github.com/justinyoo/ytup/pull/31
### Bug Fixes
* Fix playlist pagination bug by @justinyoo in https://github.com/justinyoo/ytup/pull/32
### Documentation
* Document playlist quotas by @justinyoo in https://github.com/justinyoo/ytup/pull/33
### Maintenance
* Add repository health files by @justinyoo in https://github.com/justinyoo/ytup/pull/30
### Dependencies
* Bump Spectre.Console by @dependabot[bot] in https://github.com/justinyoo/ytup/pull/34

## New Contributors
* @contributor made their first contribution in https://github.com/justinyoo/ytup/pull/31

**Full Changelog**: https://github.com/justinyoo/ytup/compare/v0.8.0...v0.9.0
`;

    const sections = parseGeneratedNotes(generated);
    assert.deepEqual(
      sections.map((s) => s.heading),
      ["Added", "Changed", "Fixed", "Documentation", "Dependencies"],
    );
    assert.equal(sections[0].items[0], "- Add batch upload mode ([#31](https://github.com/justinyoo/ytup/pull/31))");
    assert.equal(sections[1].items[0], "- Add repository health files ([#30](https://github.com/justinyoo/ytup/pull/30))");
  });

  it("inserts a new release under [Unreleased] and updates reference links", () => {
    const updated = updateChangelogContent(SAMPLE_CHANGELOG, {
      repo: "justinyoo/ytup",
      tag: "v0.9.0",
      prevTag: "v0.8.0",
      date: "2026-12-25",
      generatedNotes: `## What's Changed
### New Features
* Add batch upload mode by @justinyoo in https://github.com/justinyoo/ytup/pull/31
`,
    });

    assert.match(updated, /## \[Unreleased\]\n\n## \[0\.9\.0\] - 2026-12-25\n\n### Added\n\n- Add batch upload mode \(\[#31\]/);
    assert.match(updated, /\n\n## \[0\.8\.0\] - 2026-12-21/);
    assert.match(updated, /\[Unreleased\]: https:\/\/github\.com\/justinyoo\/ytup\/compare\/v0\.9\.0\.\.\.HEAD/);
    assert.match(updated, /\[0\.9\.0\]: https:\/\/github\.com\/justinyoo\/ytup\/compare\/v0\.8\.0\.\.\.v0\.9\.0/);
    assert.match(updated, /\[0\.8\.0\]: https:\/\/github\.com\/justinyoo\/ytup\/compare\/v0\.7\.0\.\.\.v0\.8\.0/);
  });

  it("replaces an existing version section idempotently without duplicating it", () => {
    const first = updateChangelogContent(SAMPLE_CHANGELOG, {
      repo: "justinyoo/ytup",
      tag: "v0.9.0",
      prevTag: "v0.8.0",
      date: "2026-12-25",
      generatedNotes: "## What's Changed\n### Bug Fixes\n* Fix bug A by @justinyoo in https://github.com/justinyoo/ytup/pull/31\n",
    });

    const second = updateChangelogContent(first, {
      repo: "justinyoo/ytup",
      tag: "v0.9.0",
      prevTag: "v0.8.0",
      date: "2026-12-25",
      generatedNotes: "## What's Changed\n### Bug Fixes\n* Fix bug A and B by @justinyoo in https://github.com/justinyoo/ytup/pull/31\n",
    });

    const occurrences = second.match(/## \[0\.9\.0\]/g) ?? [];
    assert.equal(occurrences.length, 1);
    assert.match(second, /Fix bug A and B \(\[#31\]\(https:\/\/github\.com\/justinyoo\/ytup\/pull\/31\)\)\n\n## \[0\.8\.0\] - 2026-12-21/);
  });

  it("keeps [Unreleased] pointing to the newest version when updating an older section", () => {
    const with090 = updateChangelogContent(SAMPLE_CHANGELOG, {
      repo: "justinyoo/ytup",
      tag: "v0.9.0",
      prevTag: "v0.8.0",
      date: "2026-12-25",
      generatedNotes: "## What's Changed\n### New Features\n* Add feature X by @justinyoo in https://github.com/justinyoo/ytup/pull/31\n",
    });

    const backfilled = updateChangelogContent(with090, {
      repo: "justinyoo/ytup",
      tag: "v0.8.0",
      prevTag: "v0.7.0",
      date: "2026-12-21",
      generatedNotes: "## What's Changed\n### New Features\n* Updated 0.8.0 note by @justinyoo in https://github.com/justinyoo/ytup/pull/25\n",
    });

    assert.match(backfilled, /\[Unreleased\]: https:\/\/github\.com\/justinyoo\/ytup\/compare\/v0\.9\.0\.\.\.HEAD/);
    assert.match(backfilled, /Updated 0\.8\.0 note/);
  });

  it("falls back to non-sync commit subjects when generated notes contain no PR bullets", () => {
    const updated = updateChangelogContent(SAMPLE_CHANGELOG, {
      repo: "justinyoo/ytup",
      tag: "v0.8.1",
      prevTag: "v0.8.0",
      date: "2026-12-22",
      generatedNotes: "",
      commits: [
        { sha: "1234567890abcdef", shortSha: "1234567", subject: "fix: handle empty caption track name" },
        { sha: "abcdef1234567890", shortSha: "abcdef1", subject: "chore: sync skill and plugin versions to 0.8.0" },
      ],
    });

    assert.match(updated, /## \[0\.8\.1\] - 2026-12-22\n\n### Changed\n\n- fix: handle empty caption track name/);
    assert.doesNotMatch(updated, /sync skill and plugin versions/);
  });
});
