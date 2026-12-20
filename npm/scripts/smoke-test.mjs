import { spawnSync } from "node:child_process";
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync } from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { CLI_COMMAND_NAME, MAIN_PACKAGE_NAME, PLATFORMS, REPO_ROOT } from "./platforms.mjs";
import { startLocalRegistry } from "./smoke-registry.mjs";
import { runNpmAsync } from "./tar-zip.mjs";

function parseArgs(argv) {
  const opts = {
    tarballDir: path.join(REPO_ROOT, "artifacts", "npm"),
    version: null,
    expectedPkg: null,
  };
  for (let i = 0; i < argv.length; i++) {
    const arg = argv[i];
    if (arg === "--tarball-dir") opts.tarballDir = path.resolve(argv[++i]);
    else if (arg === "--version") opts.version = argv[++i];
    else if (arg === "--expected-pkg") opts.expectedPkg = argv[++i];
    else throw new Error(`Unknown argument: ${arg}`);
  }
  return opts;
}

function getGlobalNodeModules(prefix) {
  return process.platform === "win32"
    ? path.join(prefix, "node_modules")
    : path.join(prefix, "lib", "node_modules");
}

function getGlobalBin(prefix, cmd) {
  return process.platform === "win32" ? path.join(prefix, `${cmd}.cmd`) : path.join(prefix, "bin", cmd);
}

function quoteCmdArg(arg) {
  return /[\s"&|<>^]/.test(arg) ? `"${arg.replaceAll('"', '\\"')}"` : arg;
}

function runCommand(binPath, args, env) {
  const result =
    process.platform === "win32"
      ? spawnSync("cmd.exe", ["/d", "/s", "/c", `"${[binPath, ...args].map(quoteCmdArg).join(" ")}"`], {
          encoding: "utf8",
          windowsVerbatimArguments: true,
          env,
        })
      : spawnSync(binPath, args, {
          encoding: "utf8",
          env,
        });
  if (result.error) {
    throw result.error;
  }
  return result;
}

function assertStatus(result, expectedStatus, label) {
  if (result.status !== expectedStatus) {
    throw new Error(
      `${label}: expected exit code ${expectedStatus}, got ${result.status}.\n` +
        `STDOUT:\n${result.stdout}\nSTDERR:\n${result.stderr}`,
    );
  }
}

export async function runSmokeTest({ tarballDir, version, expectedPkg }) {
  const hostEntry = PLATFORMS.find((p) => p.os === process.platform && p.cpu === process.arch);
  const targetPkg = expectedPkg || (hostEntry ? hostEntry.pkgName : null);
  if (!targetPkg) {
    throw new Error(`No expected platform package for host ${process.platform}/${process.arch}.`);
  }

  const registry = await startLocalRegistry(tarballDir);
  const tempRoot = mkdtempSync(path.join(os.tmpdir(), "ytup-npm-smoke-"));
  const globalPrefix = path.join(tempRoot, "global");
  const omitOptionalPrefix = path.join(tempRoot, "no-optional");
  const npmCache = path.join(tempRoot, "npm-cache");
  const spec = version ? `${MAIN_PACKAGE_NAME}@${version}` : MAIN_PACKAGE_NAME;

  try {
    console.log(`Installing ${spec} from isolated local registry ${registry.url}...`);
    const install = await runNpmAsync(
      [
        "install",
        "--global",
        "--prefix",
        globalPrefix,
        "--registry",
        registry.url,
        "--cache",
        npmCache,
        "--no-audit",
        "--no-fund",
        spec,
      ],
    );
    assertStatus(install, 0, "npm install --global");

    const globalModules = getGlobalNodeModules(globalPrefix);
    const ytupModules = path.join(globalModules, ...MAIN_PACKAGE_NAME.split("/"), "node_modules");

    // npm may hoist the optional dependency to globalModules or nest it under @ytup/cli/node_modules.
    const isInstalled = (pkgName) =>
      existsSync(path.join(globalModules, ...pkgName.split("/"), "package.json")) ||
      existsSync(path.join(ytupModules, ...pkgName.split("/"), "package.json"));

    if (!isInstalled(targetPkg)) {
      throw new Error(`Expected host platform package '${targetPkg}' was not installed.`);
    }

    for (const platform of PLATFORMS) {
      if (platform.pkgName !== targetPkg && isInstalled(platform.pkgName)) {
        throw new Error(`Unexpected foreign platform package '${platform.pkgName}' was installed on ${process.platform}/${process.arch}.`);
      }
    }
    console.log(`Verified only '${targetPkg}' was installed among ${PLATFORMS.length} platform packages.`);

    const binPath = getGlobalBin(globalPrefix, CLI_COMMAND_NAME);
    if (!existsSync(binPath)) {
      throw new Error(`Installed launcher shim not found at '${binPath}'.`);
    }

    // Invalidate DOTNET_ROOT to prove the binary runs completely self-contained without any .NET SDK/runtime.
    const isolatedEnv = {
      ...process.env,
      DOTNET_ROOT: path.join(tempRoot, "no-dotnet"),
      DOTNET_MULTILEVEL_LOOKUP: "0",
    };

    assertStatus(runCommand(binPath, ["--help"], isolatedEnv), 0, "ytup --help");

    const verResult = runCommand(binPath, ["--version"], isolatedEnv);
    assertStatus(verResult, 0, "ytup --version");
    const verOut = verResult.stdout.trim();
    console.log(`ytup --version -> ${verOut}`);
    if (version && verOut !== version && !verOut.startsWith(`${version}+`)) {
      throw new Error(`Tool --version '${verOut}' does not match expected version '${version}'.`);
    }

    const schemaResult = runCommand(binPath, ["schema"], isolatedEnv);
    assertStatus(schemaResult, 0, "ytup schema");
    const committedSchema = readFileSync(path.join(REPO_ROOT, "schemas", "ytup.schema.json"), "utf8").replaceAll(
      "\r\n",
      "\n",
    );
    const actualSchema = schemaResult.stdout.replaceAll("\r\n", "\n");
    if (actualSchema !== committedSchema) {
      throw new Error("Output of 'ytup schema' differs from committed schemas/ytup.schema.json.");
    }

    const sampleMeta = path.join(REPO_ROOT, "samples", "video.json");
    assertStatus(runCommand(binPath, ["validate", sampleMeta], isolatedEnv), 0, "ytup validate");

    const dryRunEnv = {
      ...isolatedEnv,
      YTUP_HOME: path.join(tempRoot, "ytup-empty-home"),
    };
    assertStatus(
      runCommand(binPath, ["upload", "--meta", sampleMeta, "--dry-run"], dryRunEnv),
      0,
      "ytup upload --dry-run",
    );

    // Verify invalid CLI input preserves ExitCodes.InvalidInput (2).
    assertStatus(
      runCommand(binPath, ["upload", "--nonexistent-option-smoke-check"], isolatedEnv),
      2,
      "ytup invalid option exit code",
    );

    // Verify missing optionalDependencies produces exit code 1 with a helpful remediation message.
    // npm's --omit=optional skips optionalDependencies on local installs (not --global).
    mkdirSync(omitOptionalPrefix, { recursive: true });
    const omitInstall = await runNpmAsync(
      [
        "install",
        "--omit=optional",
        "--registry",
        registry.url,
        "--cache",
        npmCache,
        "--no-audit",
        "--no-fund",
        spec,
      ],
      { cwd: omitOptionalPrefix },
    );
    assertStatus(omitInstall, 0, "npm install --omit=optional");

    const omitBin = path.join(
      omitOptionalPrefix,
      "node_modules",
      ".bin",
      process.platform === "win32" ? `${CLI_COMMAND_NAME}.cmd` : CLI_COMMAND_NAME,
    );
    const omitResult = runCommand(omitBin, ["--version"], isolatedEnv);
    assertStatus(omitResult, 1, "ytup --version with --omit=optional");
    if (!omitResult.stderr.includes(targetPkg) || !omitResult.stderr.includes("--omit=optional")) {
      throw new Error(`Expected helpful missing-package error on stderr, got:\n${omitResult.stderr}`);
    }

    console.log("All npm smoke-test checks passed.");
  } finally {
    await registry.close();
    rmSync(tempRoot, { recursive: true, force: true });
  }
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const opts = parseArgs(process.argv.slice(2));
  await runSmokeTest(opts);
}
