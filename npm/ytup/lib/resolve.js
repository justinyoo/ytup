"use strict";

const fs = require("node:fs");
const path = require("node:path");
const platforms = require("./platforms.json");

function findPlatform(platform, arch) {
  return platforms.find((entry) => entry.os === platform && entry.cpu === arch) || null;
}

function isLinuxMusl({ getReport = defaultGetReport, existsSync = fs.existsSync } = {}) {
  try {
    const report = getReport();
    if (report && report.header && Object.prototype.hasOwnProperty.call(report.header, "glibcVersionRuntime")) {
      const glibc = report.header.glibcVersionRuntime;
      return !(typeof glibc === "string" && glibc.length > 0);
    }
  } catch {
    // Fall through to filesystem probe when process.report is unavailable.
  }

  return existsSync("/etc/alpine-release");
}

function defaultGetReport() {
  if (process.report && typeof process.report.getReport === "function") {
    return process.report.getReport();
  }
  return null;
}

function formatSupportedPlatforms() {
  return platforms.map((entry) => `${entry.os}/${entry.cpu}${entry.libc ? ` (${entry.libc})` : ""}`).join(", ");
}

function resolveBinary({
  platform = process.platform,
  arch = process.arch,
  resolvePackageJson = require.resolve,
  isMusl = isLinuxMusl,
  existsSync = fs.existsSync,
} = {}) {
  const entry = findPlatform(platform, arch);
  if (!entry) {
    throw new Error(
      `ytup: Unsupported platform '${platform}/${arch}'. ` +
        `Supported npm platforms: ${formatSupportedPlatforms()}. ` +
        `For other platforms, install the .NET tool instead: 'dotnet tool install --global ytup'.`,
    );
  }

  let pkgJsonPath;
  try {
    pkgJsonPath = resolvePackageJson(`${entry.pkgName}/package.json`);
  } catch {
    if (platform === "linux" && isMusl()) {
      throw new Error(
        `ytup: Alpine Linux (musl) is not currently supported by the npm package. ` +
          `Use a glibc-based Linux distribution (such as Debian or Ubuntu), ` +
          `or install the .NET tool instead: 'dotnet tool install --global ytup'.`,
      );
    }

    throw new Error(
      `ytup: Platform package '${entry.pkgName}' is not installed. ` +
        `This usually happens when optional dependencies were skipped (for example with '--omit=optional' or '--no-optional'). ` +
        `Reinstall without skipping optional dependencies: 'npm install --global @ytup/cli'.`,
    );
  }

  const binaryPath = path.join(path.dirname(pkgJsonPath), "bin", entry.binary);
  if (!existsSync(binaryPath)) {
    throw new Error(
      `ytup: Expected binary '${binaryPath}' was not found inside '${entry.pkgName}'. ` +
        `Reinstall the package: 'npm install --global @ytup/cli'.`,
    );
  }

  return { binaryPath, entry };
}

module.exports = {
  platforms,
  findPlatform,
  isLinuxMusl,
  resolveBinary,
};
