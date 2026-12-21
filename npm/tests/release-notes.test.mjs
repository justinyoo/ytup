import assert from "node:assert/strict";
import test from "node:test";
import { compareSemver, renderReleaseNotes, selectPreviousReleaseTag } from "../../.github/scripts/release-notes.mjs";

test("selectPreviousReleaseTag ignores drafts, skipped orphan tags, and prereleases for stable releases", () => {
  const releases = [
    { tag_name: "v0.3.0", draft: false, prerelease: false },
    { tag_name: "v0.4.1", draft: false, prerelease: false },
    { tag_name: "v0.5.0-rc.1", draft: false, prerelease: true },
    { tag_name: "v0.5.0", draft: false, prerelease: false },
    { tag_name: "v0.6.0-rc.1", draft: false, prerelease: true },
    { tag_name: "v0.6.0", draft: true, prerelease: false },
  ];

  assert.equal(selectPreviousReleaseTag(releases, "v0.3.0"), null);
  assert.equal(selectPreviousReleaseTag(releases, "v0.4.1"), "v0.3.0");
  assert.equal(selectPreviousReleaseTag(releases, "v0.5.0"), "v0.4.1");
  assert.equal(selectPreviousReleaseTag(releases, "v0.6.0"), "v0.5.0");
  assert.equal(selectPreviousReleaseTag(releases, "v0.6.0-rc.2"), "v0.6.0-rc.1");
});

test("compareSemver orders stable and prerelease versions accurately", () => {
  assert.ok(compareSemver("v0.5.0", "v0.6.0") < 0);
  assert.ok(compareSemver("v0.6.0-rc.1", "v0.6.0") < 0);
  assert.ok(compareSemver("v0.6.0-rc.2", "v0.6.0-rc.10") < 0);
  assert.equal(compareSemver("v0.6.0", "0.6.0"), 0);
});

test("renderReleaseNotes includes Install (npm + NuGet), What's Changed, Commits, and Verification", () => {
  const body = renderReleaseNotes({
    repo: "justinyoo/ytup",
    tag: "v0.6.0",
    prevTag: "v0.5.0",
    includeNpm: true,
    generatedNotes: "## What's Changed\n### New Features\n* Feature A (#21)\n\n**Full Changelog**: https://github.com/justinyoo/ytup/compare/v0.5.0...v0.6.0",
    commits: [
      { sha: "18e63a7000000000000000000000000000000000", shortSha: "18e63a7", subject: "Publish ytup to npm (#21)" },
    ],
    checksums: [{ name: "ytup.0.6.0.nupkg", sha256: "abc123" }],
  });

  assert.match(body, /## Install/);
  assert.match(body, /- \*\*npm \(Node\.js 22\+\)\*\*:/);
  assert.doesNotMatch(body, /no \.NET required/i);
  assert.match(body, /https:\/\/www\.npmjs\.com\/package\/@ytup\/cli\/v\/0\.6\.0/);
  assert.match(body, /https:\/\/www\.nuget\.org\/packages\/ytup\/0\.6\.0/);
  assert.match(body, /npm install --global @ytup\/cli@0\.6\.0/);
  assert.match(body, /dotnet tool install --global ytup --version 0\.6\.0/);
  assert.match(body, /## What's Changed/);
  assert.match(body, /<summary>1 commit since v0\.5\.0<\/summary>/);
  assert.match(body, /\[`18e63a7`\]\(https:\/\/github\.com\/justinyoo\/ytup\/commit\/18e63a7/);
  assert.match(body, /gh attestation verify ytup\.0\.6\.0\.nupkg --repo justinyoo\/ytup/);
  assert.match(body, /npm audit signatures/);
  assert.match(body, /<summary>SHA-256 checksums \(1 file\)<\/summary>/);
  assert.match(body, /abc123  ytup\.0\.6\.0\.nupkg/);
});

test("renderReleaseNotes omits npm section when includeNpm is false and handles initial release", () => {
  const body = renderReleaseNotes({
    repo: "justinyoo/ytup",
    tag: "v0.3.0",
    prevTag: null,
    includeNpm: false,
    generatedNotes: "## What's Changed\n* Initial (#1)",
    commits: [
      { sha: "a1de8a4000000000000000000000000000000000", shortSha: "a1de8a4", subject: "Initial release" },
      { sha: "9705137000000000000000000000000000000000", shortSha: "9705137", subject: "Initial commit" },
    ],
    checksums: [],
  });

  assert.doesNotMatch(body, /npmjs\.com/);
  assert.doesNotMatch(body, /npm audit signatures/);
  assert.match(body, /<summary>2 commits in v0\.3\.0<\/summary>/);
  assert.doesNotMatch(body, /SHA-256 checksums/);
});
