import { copyFileSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import {
  ALL_PACKAGE_NAMES,
  BUGS_URL,
  HOMEPAGE_URL,
  MAIN_PACKAGE_NAME,
  PLATFORMS,
  REPO_ROOT,
  REPOSITORY_URL,
} from "./platforms.mjs";
import { compareSemverTriplet, runNpm } from "./tar-zip.mjs";

const MIN_TRUST_NPM_VERSION = "11.15.0";
const GITHUB_REPO = "justinyoo/ytup";
const WORKFLOW_FILE = "release.yml";
const GITHUB_ENVIRONMENT = "release";
const BOOTSTRAP_VERSION = "0.0.0-bootstrap";
const NPM_REGISTRY = "https://registry.npmjs.org";

function parseArgs(argv) {
  const opts = {
    execute: false,
    skipPublish: false,
    skipTrust: false,
  };
  for (const arg of argv) {
    if (arg === "--execute") opts.execute = true;
    else if (arg === "--dry-run") opts.execute = false;
    else if (arg === "--skip-publish") opts.skipPublish = true;
    else if (arg === "--skip-trust") opts.skipTrust = true;
    else throw new Error(`Unknown argument: ${arg}`);
  }
  return opts;
}

function packageExists(pkgName) {
  const res = runNpm(["view", pkgName, "name", "--registry", NPM_REGISTRY]);
  return res.status === 0 && res.stdout.trim().length > 0;
}

function createPlaceholderDir(tempRoot, pkgName) {
  const dir = path.join(tempRoot, pkgName.replace(/^@/, "").replaceAll("/", "-"));
  const platform = PLATFORMS.find((p) => p.pkgName === pkgName);

  const pkgJson = {
    name: pkgName,
    version: BOOTSTRAP_VERSION,
    description: platform
      ? `Native ${platform.label} binary for ${MAIN_PACKAGE_NAME}.`
      : "Upload, update, and publish YouTube videos from the terminal.",
    license: "MIT",
    author: "Justin Yoo",
    homepage: HOMEPAGE_URL,
    repository: {
      type: "git",
      url: REPOSITORY_URL,
    },
    bugs: {
      url: BUGS_URL,
    },
    ...(platform ? { os: [platform.os], cpu: [platform.cpu], ...(platform.libc ? { libc: [platform.libc] } : {}) } : {}),
    publishConfig: {
      access: "public",
    },
  };

  return { dir, pkgJson };
}

async function runBootstrap({ execute, skipPublish, skipTrust }) {
  const versionRes = runNpm(["--version"]);
  if (versionRes.status !== 0) {
    throw new Error(`Failed to detect npm version: ${versionRes.stderr}`);
  }
  const npmVersion = versionRes.stdout.trim();
  if (!skipTrust && compareSemverTriplet(npmVersion, MIN_TRUST_NPM_VERSION) < 0) {
    throw new Error(
      `npm CLI ${MIN_TRUST_NPM_VERSION} or later is required for 'npm trust github' (found ${npmVersion}).`,
    );
  }

  console.log(`npm CLI: ${npmVersion}`);
  console.log(`Mode: ${execute ? "EXECUTE (will modify npmjs.com)" : "DRY-RUN (pass --execute to apply)"}`);
  console.log(`Target packages (${ALL_PACKAGE_NAMES.length}): ${ALL_PACKAGE_NAMES.join(", ")}`);
  console.log("");

  if (execute) {
    const whoami = runNpm(["whoami", "--registry", NPM_REGISTRY]);
    if (whoami.status !== 0) {
      throw new Error("You are not logged in to npm. Run 'npm login' first.");
    }
    console.log(`Logged in to npm as: ${whoami.stdout.trim()}\n`);
  }

  const tempRoot = mkdtempSync(path.join(os.tmpdir(), "ytup-npm-bootstrap-"));

  try {
    if (!skipPublish) {
      console.log("=== Step 1: Initial placeholder package creation ===");
      for (const pkgName of ALL_PACKAGE_NAMES) {
        const exists = packageExists(pkgName);
        if (exists) {
          console.log(`  [skip] ${pkgName} already exists on npmjs.com`);
          continue;
        }

        if (!execute) {
          console.log(`  [plan] publish placeholder ${pkgName}@${BOOTSTRAP_VERSION} (--access public --tag bootstrap)`);
          continue;
        }

        const { dir, pkgJson } = createPlaceholderDir(tempRoot, pkgName);
        mkdirSync(dir, { recursive: true });
        writeFileSync(path.join(dir, "package.json"), `${JSON.stringify(pkgJson, null, 2)}\n`, "utf8");
        copyFileSync(path.join(REPO_ROOT, "LICENSE"), path.join(dir, "LICENSE"));
        writeFileSync(
          path.join(dir, "README.md"),
          `# ${pkgName}\n\nInitial placeholder for OIDC Trusted Publishing setup. The first real release will follow shortly.\n`,
          "utf8",
        );

        console.log(`  [publish] ${pkgName}@${BOOTSTRAP_VERSION}`);
        const pub = runNpm(["publish", "--access", "public", "--tag", "bootstrap", "--registry", NPM_REGISTRY], {
          cwd: dir,
          stdio: "inherit",
        });
        if (pub.status !== 0) {
          throw new Error(`Initial placeholder publish failed for '${pkgName}'.`);
        }
      }
      console.log("");
    }

    if (!skipTrust) {
      console.log("=== Step 2: Configure GitHub Actions Trusted Publishing ===");
      for (const pkgName of ALL_PACKAGE_NAMES) {
        const trustArgs = [
          "trust",
          "github",
          pkgName,
          "--repo",
          GITHUB_REPO,
          "--file",
          WORKFLOW_FILE,
          "--env",
          GITHUB_ENVIRONMENT,
          "--allow-publish",
          "--yes",
          "--registry",
          NPM_REGISTRY,
        ];

        if (!execute) {
          console.log(`  [plan] npm ${trustArgs.join(" ")}`);
          continue;
        }

        console.log(`  [trust] ${pkgName}`);
        const trust = runNpm(trustArgs, { stdio: "inherit" });
        if (trust.status !== 0) {
          throw new Error(`'npm trust github' failed for '${pkgName}'.`);
        }
      }
      console.log("");
    }

    console.log("Next steps:");
    console.log("  1. Push a release tag (e.g. 'git tag v0.6.0 && git push origin v0.6.0') within 48 hours so Trusted Publisher registrations do not expire.");
    console.log("  2. Approve the 'release' environment in GitHub Actions.");
    console.log("  3. After the first CI publish succeeds, set Publishing access to 'Require two-factor authentication and disallow tokens' on all 7 packages on npmjs.com.");
  } finally {
    rmSync(tempRoot, { recursive: true, force: true });
  }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const opts = parseArgs(process.argv.slice(2));
  await runBootstrap(opts);
}
