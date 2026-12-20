import { existsSync, readdirSync, readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { MAIN_PACKAGE_NAME, PLATFORMS, REPO_ROOT } from "./platforms.mjs";
import { compareSemverTriplet, readTgzEntries, runNpm } from "./tar-zip.mjs";

const MIN_NPM_VERSION = "11.5.1";
const NPM_REGISTRY = "https://registry.npmjs.org";

export function resolveDistTag(version) {
  const withoutBuild = version.split("+")[0];
  return withoutBuild.includes("-") ? "next" : "latest";
}

function parseArgs(argv) {
  const opts = {
    version: null,
    tarballDir: path.join(REPO_ROOT, "artifacts", "npm"),
    dryRun: false,
  };
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === "--version") opts.version = argv[++i];
    else if (arg === "--tarball-dir") opts.tarballDir = path.resolve(argv[++i]);
    else if (arg === "--dry-run") opts.dryRun = true;
    else throw new Error(`Unknown argument: ${arg}`);
  }
  if (!opts.version) {
    throw new Error("Missing required argument: --version <semver>");
  }
  return opts;
}

function assertNpmVersion() {
  const res = runNpm(["--version"]);
  if (res.status !== 0) {
    throw new Error(`Failed to detect npm version: ${res.stderr}`);
  }
  const npmVersion = res.stdout.trim();
  if (compareSemverTriplet(npmVersion, MIN_NPM_VERSION) < 0) {
    throw new Error(
      `npm CLI ${MIN_NPM_VERSION} or later is required for OIDC Trusted Publishing (found ${npmVersion}).`,
    );
  }
  console.log(`Using npm ${npmVersion}`);
}

function indexTarballs(tarballDir, expectedVersion) {
  if (!existsSync(tarballDir)) {
    throw new Error(`Tarball directory not found: ${tarballDir}`);
  }

  const byName = new Map();
  const files = readdirSync(tarballDir).filter((f) => f.endsWith(".tgz")).sort();

  for (const filename of files) {
    const fullPath = path.join(tarballDir, filename);
    const entries = readTgzEntries(readFileSync(fullPath));
    const pkgEntry = entries.find((e) => e.name === "package/package.json");
    if (!pkgEntry) {
      throw new Error(`Tarball '${filename}' is missing package/package.json.`);
    }
    const pkgJson = JSON.parse(pkgEntry.content.toString("utf8"));
    if (pkgJson.version !== expectedVersion) {
      throw new Error(
        `Tarball '${filename}' has version '${pkgJson.version}', expected '${expectedVersion}'.`,
      );
    }
    if (byName.has(pkgJson.name)) {
      throw new Error(`Duplicate tarball found for package '${pkgJson.name}'.`);
    }
    byName.set(pkgJson.name, fullPath);
  }

  const expectedNames = [...PLATFORMS.map((p) => p.pkgName), MAIN_PACKAGE_NAME];
  for (const name of expectedNames) {
    if (!byName.has(name)) {
      throw new Error(`Missing expected npm tarball for '${name}@${expectedVersion}' in '${tarballDir}'.`);
    }
  }

  if (byName.size !== expectedNames.length) {
    throw new Error(`Expected ${expectedNames.length} tarballs in '${tarballDir}', found ${byName.size}.`);
  }

  return byName;
}

function isVersionPublished(pkgName, version) {
  const res = runNpm(["view", `${pkgName}@${version}`, "version", "--json", "--registry", NPM_REGISTRY]);
  if (res.status !== 0 || !res.stdout.trim()) {
    return false;
  }
  try {
    const parsed = JSON.parse(res.stdout.trim());
    return parsed === version;
  } catch {
    return res.stdout.trim().replaceAll('"', "") === version;
  }
}

function publishTarball(pkgName, tgzPath, distTag, dryRun) {
  const args = ["publish", tgzPath, "--access", "public", "--tag", distTag, "--registry", NPM_REGISTRY];
  if (dryRun) {
    args.push("--dry-run");
  }
  console.log(`Publishing ${pkgName} (${path.basename(tgzPath)}) with dist-tag '${distTag}'${dryRun ? " [dry-run]" : ""}...`);
  const res = runNpm(args, { stdio: "inherit" });
  if (res.status !== 0) {
    throw new Error(`npm publish failed for '${pkgName}' with exit code ${res.status}.`);
  }
}

export function publishNpmPackages({ version, tarballDir, dryRun = false }) {
  assertNpmVersion();
  const distTag = resolveDistTag(version);
  const tarballs = indexTarballs(tarballDir, version);

  // Publish platform sub-packages first so the main package never points at missing optionalDependencies.
  // Skipping already-published sub-packages allows safe retry of a partially succeeded release job.
  for (const platform of PLATFORMS) {
    const tgzPath = tarballs.get(platform.pkgName);
    if (!dryRun && isVersionPublished(platform.pkgName, version)) {
      console.log(`Skipping already-published sub-package: ${platform.pkgName}@${version}`);
      continue;
    }
    publishTarball(platform.pkgName, tgzPath, distTag, dryRun);
  }

  // Publish the main package strictly so re-publishing an already-released version still fails loudly.
  publishTarball(MAIN_PACKAGE_NAME, tarballs.get(MAIN_PACKAGE_NAME), distTag, dryRun);
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const opts = parseArgs(process.argv.slice(2));
  publishNpmPackages(opts);
}
