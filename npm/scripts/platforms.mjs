import { readFileSync } from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const scriptsDir = path.dirname(fileURLToPath(import.meta.url));
export const REPO_ROOT = path.resolve(scriptsDir, "..", "..");
export const CLI_COMMAND_NAME = "ytup";
export const NUGET_PACKAGE_ID = "ytup";
export const MAIN_PACKAGE_NAME = "@ytup/cli";
export const ORG_SCOPE = "@ytup";
export const REPOSITORY_URL = "git+https://github.com/justinyoo/ytup.git";
export const HOMEPAGE_URL = "https://github.com/justinyoo/ytup#readme";
export const BUGS_URL = "https://github.com/justinyoo/ytup/issues";

export const PLATFORMS = JSON.parse(
  readFileSync(path.join(REPO_ROOT, "npm", "ytup", "lib", "platforms.json"), "utf8"),
);

export const ALL_PACKAGE_NAMES = [
  ...PLATFORMS.map((p) => p.pkgName),
  MAIN_PACKAGE_NAME,
];
