import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import { chmodSync, cpSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { createRequire } from "node:module";
import os from "node:os";
import path from "node:path";
import test from "node:test";
import zlib from "node:zlib";
import { buildMainPackageJson, buildPlatformPackageJson } from "../scripts/pack.mjs";
import { PLATFORMS, REPO_ROOT } from "../scripts/platforms.mjs";
import { resolveDistTag } from "../scripts/publish.mjs";
import { extractZipEntry } from "../scripts/tar-zip.mjs";

const require = createRequire(import.meta.url);
const { findPlatform, isLinuxMusl, resolveBinary } = require("../ytup/lib/resolve.js");

test("resolveBinary maps all 6 supported platforms to their @ytup package and binary", () => {
  for (const platform of PLATFORMS) {
    const fakePkgJson = path.join("/fake/node_modules", ...platform.pkgName.split("/"), "package.json");
    const expectedBin = path.join(path.dirname(fakePkgJson), "bin", platform.binary);

    const resolved = resolveBinary({
      platform: platform.os,
      arch: platform.cpu,
      resolvePackageJson: (spec) => {
        assert.equal(spec, `${platform.pkgName}/package.json`);
        return fakePkgJson;
      },
      existsSync: (p) => p === expectedBin,
    });

    assert.equal(resolved.binaryPath, expectedBin);
    assert.equal(resolved.entry.pkgName, platform.pkgName);
  }
});

test("resolveBinary reports unsupported OS/arch with .NET tool fallback guidance", () => {
  assert.throws(
    () => resolveBinary({ platform: "freebsd", arch: "x64" }),
    (err) => {
      assert.match(err.message, /Unsupported platform 'freebsd\/x64'/);
      assert.match(err.message, /dotnet tool install --global ytup/);
      return true;
    },
  );
});

test("resolveBinary reports Alpine Linux (musl) clearly when Linux package is missing on musl", () => {
  assert.throws(
    () =>
      resolveBinary({
        platform: "linux",
        arch: "x64",
        resolvePackageJson: () => {
          throw new Error("MODULE_NOT_FOUND");
        },
        isMusl: () => true,
      }),
    (err) => {
      assert.match(err.message, /Alpine Linux \(musl\) is not currently supported/);
      assert.match(err.message, /dotnet tool install --global ytup/);
      return true;
    },
  );
});

test("resolveBinary reports skipped optionalDependencies on glibc Linux and other platforms", () => {
  assert.throws(
    () =>
      resolveBinary({
        platform: "linux",
        arch: "x64",
        resolvePackageJson: () => {
          throw new Error("MODULE_NOT_FOUND");
        },
        isMusl: () => false,
      }),
    (err) => {
      assert.match(err.message, /@ytup\/linux-x64/);
      assert.match(err.message, /--omit=optional/);
      return true;
    },
  );
});

test("resolveBinary reports missing binary inside an installed platform package", () => {
  assert.throws(
    () =>
      resolveBinary({
        platform: "darwin",
        arch: "arm64",
        resolvePackageJson: () => "/fake/node_modules/@ytup/darwin-arm64/package.json",
        existsSync: () => false,
      }),
    (err) => {
      assert.match(err.message, /was not found inside '@ytup\/darwin-arm64'/);
      return true;
    },
  );
});

test("isLinuxMusl distinguishes glibc from musl and falls back to /etc/alpine-release", () => {
  assert.equal(isLinuxMusl({ getReport: () => ({ header: { glibcVersionRuntime: "2.39" } }) }), false);
  assert.equal(isLinuxMusl({ getReport: () => ({ header: { glibcVersionRuntime: undefined } }) }), true);
  assert.equal(
    isLinuxMusl({
      getReport: () => {
        throw new Error("disabled");
      },
      existsSync: (p) => p === "/etc/alpine-release",
    }),
    true,
  );
  assert.equal(
    isLinuxMusl({
      getReport: () => null,
      existsSync: () => false,
    }),
    false,
  );
});

test("launcher exits 1 with guidance when platform package is missing", () => {
  const tempDir = mkdtempSync(path.join(os.tmpdir(), "ytup-launcher-missing-"));
  try {
    cpSync(path.join(REPO_ROOT, "npm", "ytup"), tempDir, { recursive: true });
    const result = spawnSync(process.execPath, [path.join(tempDir, "bin", "ytup.js"), "--version"], {
      encoding: "utf8",
    });
    assert.equal(result.status, 1);
    const host = findPlatform(process.platform, process.arch);
    if (host) {
      assert.match(result.stderr, new RegExp(host.pkgName.replace("/", "\\/")));
    }
  } finally {
    rmSync(tempDir, { recursive: true, force: true });
  }
});

test(
  "launcher preserves exit codes 0, 1, 2, 3, 130 and waits on SIGINT / forwards SIGTERM",
  { skip: process.platform === "win32" },
  async () => {
    const host = findPlatform(process.platform, process.arch);
    assert.ok(host, `Expected supported POSIX host platform, got ${process.platform}/${process.arch}`);

    const tempDir = mkdtempSync(path.join(os.tmpdir(), "ytup-launcher-posix-"));
    try {
      cpSync(path.join(REPO_ROOT, "npm", "ytup"), tempDir, { recursive: true });
      const pkgDir = path.join(tempDir, "node_modules", ...host.pkgName.split("/"));
      const binDir = path.join(pkgDir, "bin");
      mkdirSync(binDir, { recursive: true });
      writeFileSync(path.join(pkgDir, "package.json"), JSON.stringify({ name: host.pkgName, version: "0.0.0-test" }));

      const fakeBinary = path.join(binDir, host.binary);
      writeFileSync(
        fakeBinary,
        `#!${process.execPath}
const mode = process.argv[2];
if (mode === "exit") {
  process.exit(Number.parseInt(process.argv[3], 10));
}
if (mode === "wait-signal") {
  const handle = (sig) => {
    setTimeout(() => {
      process.stdout.write("saved-on-" + sig + "\\n");
      process.exit(130);
    }, 60);
  };
  process.on("SIGINT", () => handle("SIGINT"));
  process.on("SIGTERM", () => handle("SIGTERM"));
  process.stdout.write("ready\\n");
  setInterval(() => {}, 1000);
}
`,
      );
      chmodSync(fakeBinary, 0o755);

      const launcherPath = path.join(tempDir, "bin", "ytup.js");

      // Exit codes 0, 1, 2, 3, 130 must be preserved verbatim.
      for (const expectedCode of [0, 1, 2, 3, 130]) {
        const res = spawnSync(process.execPath, [launcherPath, "exit", String(expectedCode)], { encoding: "utf8" });
        assert.equal(res.status, expectedCode, `expected exit code ${expectedCode}`);
      }

      // SIGTERM sent to launcher PID must be forwarded to child, and launcher must wait for child's 130 exit.
      const sigtermResult = await runAndSignal(launcherPath, "SIGTERM");
      assert.equal(sigtermResult.code, 130);
      assert.match(sigtermResult.stdout, /saved-on-SIGTERM/);

      // Terminal Ctrl+C signals the process group (both launcher and child); launcher must wait for child's 130 exit.
      const sigintResult = await runAndSignal(launcherPath, "SIGINT", { signalProcessGroup: true });
      assert.equal(sigintResult.code, 130);
      assert.match(sigintResult.stdout, /saved-on-SIGINT/);
    } finally {
      rmSync(tempDir, { recursive: true, force: true });
    }
  },
);

function runAndSignal(launcherPath, signal, { signalProcessGroup = false } = {}) {
  return new Promise((resolve, reject) => {
    const proc = spawn(process.execPath, [launcherPath, "wait-signal"], {
      stdio: ["ignore", "pipe", "pipe"],
      detached: signalProcessGroup,
    });
    let stdout = "";
    let stderr = "";
    let signaled = false;

    proc.stdout.on("data", (chunk) => {
      stdout += chunk.toString("utf8");
      if (!signaled && stdout.includes("ready\n")) {
        signaled = true;
        if (signalProcessGroup) {
          process.kill(-proc.pid, signal);
        } else {
          proc.kill(signal);
        }
      }
    });
    proc.stderr.on("data", (chunk) => {
      stderr += chunk.toString("utf8");
    });
    proc.on("error", reject);
    proc.on("exit", (code, exitSignal) => resolve({ code, exitSignal, stdout, stderr }));
  });
}

test("extractZipEntry extracts both stored and deflated ZIP entries and fails on missing paths", () => {
  const storedData = Buffer.from("stored-binary-payload");
  const deflatedData = Buffer.from("deflated-binary-payload-".repeat(20));
  const zip = buildTestZip([
    { name: "tools/any/linux-x64/ytup", data: storedData, compress: false },
    { name: "tools/any/win-x64/ytup.exe", data: deflatedData, compress: true },
  ]);

  assert.deepEqual(extractZipEntry(zip, "tools/any/linux-x64/ytup"), storedData);
  assert.deepEqual(extractZipEntry(zip, "tools/any/win-x64/ytup.exe"), deflatedData);
  assert.throws(() => extractZipEntry(zip, "tools/any/osx-arm64/ytup"), /not found/);
});

test("package.json builders set libc on Linux only, exact optionalDependencies, and public access", () => {
  const linux = PLATFORMS.find((p) => p.rid === "linux-x64");
  const mac = PLATFORMS.find((p) => p.rid === "osx-arm64");

  const linuxPkg = buildPlatformPackageJson(linux, "0.6.0");
  assert.deepEqual(linuxPkg.os, ["linux"]);
  assert.deepEqual(linuxPkg.cpu, ["x64"]);
  assert.deepEqual(linuxPkg.libc, ["glibc"]);
  assert.equal(linuxPkg.publishConfig.access, "public");
  assert.equal(linuxPkg.repository.url, "git+https://github.com/justinyoo/ytup.git");

  const macPkg = buildPlatformPackageJson(mac, "0.6.0");
  assert.equal("libc" in macPkg, false);

  const template = JSON.parse(readFileSync(path.join(REPO_ROOT, "npm", "ytup", "package.json"), "utf8"));
  const mainPkg = buildMainPackageJson(template, "0.6.0");
  assert.equal(mainPkg.name, "@ytup/cli");
  assert.equal(mainPkg.bin.ytup, "bin/ytup.js");
  assert.equal(mainPkg.version, "0.6.0");
  assert.equal(mainPkg.engines.node, ">=22");
  for (const platform of PLATFORMS) {
    assert.equal(mainPkg.optionalDependencies[platform.pkgName], "0.6.0");
  }
});

test("resolveDistTag routes stable releases to latest and prereleases to next", () => {
  assert.equal(resolveDistTag("0.6.0"), "latest");
  assert.equal(resolveDistTag("1.0.0+build.123"), "latest");
  assert.equal(resolveDistTag("0.6.0-rc.1"), "next");
  assert.equal(resolveDistTag("0.6.0-alpha.0.1+abc"), "next");
});

function buildTestZip(entries) {
  const localParts = [];
  const cdParts = [];
  let offset = 0;

  for (const entry of entries) {
    const nameBuf = Buffer.from(entry.name, "utf8");
    const method = entry.compress ? 8 : 0;
    const payload = entry.compress ? zlib.deflateRawSync(entry.data) : entry.data;

    const local = Buffer.alloc(30);
    local.writeUInt32LE(0x04034b50, 0);
    local.writeUInt16LE(20, 4);
    local.writeUInt16LE(method, 8);
    local.writeUInt32LE(payload.length, 18);
    local.writeUInt32LE(entry.data.length, 22);
    local.writeUInt16LE(nameBuf.length, 26);

    const cd = Buffer.alloc(46);
    cd.writeUInt32LE(0x02014b50, 0);
    cd.writeUInt16LE(20, 4);
    cd.writeUInt16LE(20, 6);
    cd.writeUInt16LE(method, 10);
    cd.writeUInt32LE(payload.length, 20);
    cd.writeUInt32LE(entry.data.length, 24);
    cd.writeUInt16LE(nameBuf.length, 28);
    cd.writeUInt32LE(offset, 42);

    localParts.push(local, nameBuf, payload);
    cdParts.push(cd, nameBuf);
    offset += local.length + nameBuf.length + payload.length;
  }

  const cdBuf = Buffer.concat(cdParts);
  const eocd = Buffer.alloc(22);
  eocd.writeUInt32LE(0x06054b50, 0);
  eocd.writeUInt16LE(entries.length, 8);
  eocd.writeUInt16LE(entries.length, 10);
  eocd.writeUInt32LE(cdBuf.length, 12);
  eocd.writeUInt32LE(offset, 16);

  return Buffer.concat([...localParts, cdBuf, eocd]);
}
