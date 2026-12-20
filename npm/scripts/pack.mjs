import { chmodSync, copyFileSync, cpSync, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import {
  BUGS_URL,
  HOMEPAGE_URL,
  MAIN_PACKAGE_NAME,
  NUGET_PACKAGE_ID,
  PLATFORMS,
  REPO_ROOT,
  REPOSITORY_URL,
} from "./platforms.mjs";
import { extractZipEntry, readTgzEntries, runNpm } from "./tar-zip.mjs";

export function buildPlatformPackageJson(platform, version) {
  const pkg = {
    name: platform.pkgName,
    version,
    description: `Native ${platform.label} binary for ${MAIN_PACKAGE_NAME}.`,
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
    os: [platform.os],
    cpu: [platform.cpu],
    ...(platform.libc ? { libc: [platform.libc] } : {}),
    files: ["bin/", "README.md", "LICENSE"],
    publishConfig: {
      access: "public",
    },
    preferUnplugged: true,
  };
  return pkg;
}

export function buildMainPackageJson(template, version) {
  const optionalDependencies = {};
  for (const platform of PLATFORMS) {
    optionalDependencies[platform.pkgName] = version;
  }

  return {
    ...template,
    version,
    optionalDependencies,
  };
}

export function detectVersionFromNupkgs(nupkgDir) {
  if (!existsSync(nupkgDir)) {
    throw new Error(`NuGet package directory does not exist: ${nupkgDir}`);
  }

  const firstRid = PLATFORMS[0].rid;
  const prefix = `${NUGET_PACKAGE_ID}.${firstRid}.`;
  const suffix = ".nupkg";
  const matches = readdirSync(nupkgDir).filter((name) => name.startsWith(prefix) && name.endsWith(suffix));
  if (matches.length !== 1) {
    throw new Error(
      `Expected exactly one '${prefix}<version>${suffix}' in '${nupkgDir}', found ${matches.length}. Pass --version explicitly.`,
    );
  }
  return matches[0].slice(prefix.length, -suffix.length);
}

export function packNpmPackages({
  version,
  nupkgDir = path.join(REPO_ROOT, "artifacts", "packages"),
  outDir = path.join(REPO_ROOT, "artifacts", "npm"),
  stageDir = path.join(REPO_ROOT, "artifacts", "npm-stage"),
} = {}) {
  const resolvedVersion = version || detectVersionFromNupkgs(nupkgDir);
  const licensePath = path.join(REPO_ROOT, "LICENSE");
  const mainSourceDir = path.join(REPO_ROOT, "npm", "ytup");

  rmSync(stageDir, { recursive: true, force: true });
  rmSync(outDir, { recursive: true, force: true });
  mkdirSync(stageDir, { recursive: true });
  mkdirSync(outDir, { recursive: true });

  const packedTarballs = [];

  for (const platform of PLATFORMS) {
    const nupkgName = `${NUGET_PACKAGE_ID}.${platform.rid}.${resolvedVersion}.nupkg`;
    const nupkgPath = path.join(nupkgDir, nupkgName);
    if (!existsSync(nupkgPath)) {
      throw new Error(`Missing RID NuGet package: ${nupkgPath}`);
    }

    const zipEntryPath = `tools/any/${platform.rid}/${platform.binary}`;
    const binaryBuffer = extractZipEntry(readFileSync(nupkgPath), zipEntryPath);
    if (binaryBuffer.length === 0) {
      throw new Error(`Extracted binary '${zipEntryPath}' from '${nupkgPath}' is empty.`);
    }

    const pkgStage = path.join(stageDir, platform.pkgName.replace(/^@/, "").replaceAll("/", "-"));
    const binDir = path.join(pkgStage, "bin");
    mkdirSync(binDir, { recursive: true });

    const binaryDest = path.join(binDir, platform.binary);
    writeFileSync(binaryDest, binaryBuffer);
    if (platform.os !== "win32") {
      chmodSync(binaryDest, 0o755);
    }

    const pkgJson = buildPlatformPackageJson(platform, resolvedVersion);
    writeFileSync(path.join(pkgStage, "package.json"), `${JSON.stringify(pkgJson, null, 2)}\n`, "utf8");
    copyFileSync(licensePath, path.join(pkgStage, "LICENSE"));
    writeFileSync(
      path.join(pkgStage, "README.md"),
      `# ${platform.pkgName}\n\n` +
        `This package contains the ${platform.label} binary for [${MAIN_PACKAGE_NAME}](https://www.npmjs.com/package/${MAIN_PACKAGE_NAME}).\n\n` +
        `Do not install this package directly. Install \`${MAIN_PACKAGE_NAME}\` instead:\n\n` +
        "```bash\n" +
        `npm install --global ${MAIN_PACKAGE_NAME}\n` +
        "```\n",
      "utf8",
    );

    const tgzPath = npmPackDirectory(pkgStage, outDir);
    verifyPlatformTarball(tgzPath, platform);
    packedTarballs.push({ name: platform.pkgName, path: tgzPath });
  }

  // Stage and pack the main '@ytup/cli' package.
  const mainStage = path.join(stageDir, MAIN_PACKAGE_NAME.replace(/^@/, "").replaceAll("/", "-"));
  cpSync(mainSourceDir, mainStage, { recursive: true });
  copyFileSync(licensePath, path.join(mainStage, "LICENSE"));
  chmodSync(path.join(mainStage, "bin", "ytup.js"), 0o755);

  const mainTemplate = JSON.parse(readFileSync(path.join(mainSourceDir, "package.json"), "utf8"));
  const mainPkgJson = buildMainPackageJson(mainTemplate, resolvedVersion);
  writeFileSync(path.join(mainStage, "package.json"), `${JSON.stringify(mainPkgJson, null, 2)}\n`, "utf8");

  const mainTgzPath = npmPackDirectory(mainStage, outDir);
  verifyMainTarball(mainTgzPath);
  packedTarballs.push({ name: MAIN_PACKAGE_NAME, path: mainTgzPath });

  const expectedCount = PLATFORMS.length + 1;
  const actualTarballs = readdirSync(outDir).filter((name) => name.endsWith(".tgz"));
  if (actualTarballs.length !== expectedCount) {
    throw new Error(`Expected ${expectedCount} .tgz files in '${outDir}', found ${actualTarballs.length}.`);
  }

  return { version: resolvedVersion, tarballs: packedTarballs };
}

function npmPackDirectory(cwd, outDir) {
  const result = runNpm(["pack", "--json", "--pack-destination", outDir], { cwd });
  if (result.status !== 0) {
    throw new Error(`npm pack failed in '${cwd}':\n${result.stdout}\n${result.stderr}`);
  }

  const parsed = JSON.parse(result.stdout);
  if (!Array.isArray(parsed) || parsed.length !== 1 || !parsed[0].filename) {
    throw new Error(`Unexpected npm pack --json output in '${cwd}': ${result.stdout}`);
  }

  const tgzPath = path.join(outDir, parsed[0].filename);
  if (!existsSync(tgzPath)) {
    throw new Error(`Packed tarball not found at '${tgzPath}'.`);
  }
  return tgzPath;
}

function verifyPlatformTarball(tgzPath, platform) {
  const entries = readTgzEntries(readFileSync(tgzPath));
  const names = entries.map((e) => e.name).sort();
  const expectedBinary = `package/bin/${platform.binary}`;
  const expected = ["package/LICENSE", "package/README.md", expectedBinary, "package/package.json"].sort();

  if (JSON.stringify(names) !== JSON.stringify(expected)) {
    throw new Error(
      `Unexpected files in '${path.basename(tgzPath)}': got [${names.join(", ")}], expected [${expected.join(", ")}].`,
    );
  }

  const binEntry = entries.find((e) => e.name === expectedBinary);
  if (!binEntry || binEntry.size === 0) {
    throw new Error(`Binary '${expectedBinary}' in '${path.basename(tgzPath)}' is missing or empty.`);
  }

  if (process.platform !== "win32" && platform.os !== "win32" && (binEntry.mode & 0o111) === 0) {
    throw new Error(
      `Binary '${expectedBinary}' in '${path.basename(tgzPath)}' is not executable (mode 0o${binEntry.mode.toString(8)}).`,
    );
  }
}

function verifyMainTarball(tgzPath) {
  const entries = readTgzEntries(readFileSync(tgzPath));
  const names = entries.map((e) => e.name).sort();
  const expected = [
    "package/LICENSE",
    "package/README.md",
    "package/bin/ytup.js",
    "package/lib/platforms.json",
    "package/lib/resolve.js",
    "package/package.json",
  ].sort();

  if (JSON.stringify(names) !== JSON.stringify(expected)) {
    throw new Error(
      `Unexpected files in '${path.basename(tgzPath)}': got [${names.join(", ")}], expected [${expected.join(", ")}].`,
    );
  }

  const launcher = entries.find((e) => e.name === "package/bin/ytup.js");
  if (process.platform !== "win32" && (!launcher || (launcher.mode & 0o111) === 0)) {
    throw new Error(`Launcher 'package/bin/ytup.js' in '${path.basename(tgzPath)}' is not executable.`);
  }
}

function parseCliArgs(argv) {
  const opts = {};
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === "--version") opts.version = argv[++i];
    else if (arg === "--nupkg-dir") opts.nupkgDir = path.resolve(argv[++i]);
    else if (arg === "--out-dir") opts.outDir = path.resolve(argv[++i]);
    else if (arg === "--stage-dir") opts.stageDir = path.resolve(argv[++i]);
    else throw new Error(`Unknown argument: ${arg}`);
  }
  return opts;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const opts = parseCliArgs(process.argv.slice(2));
  const { version, tarballs } = packNpmPackages(opts);
  console.log(`Packed ${tarballs.length} npm packages for version ${version}:`);
  for (const item of tarballs) {
    const sizeMb = (readFileSync(item.path).length / (1024 * 1024)).toFixed(2);
    console.log(`  - ${item.name} -> ${path.basename(item.path)} (${sizeMb} MB)`);
  }
}
