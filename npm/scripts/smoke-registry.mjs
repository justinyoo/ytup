import crypto from "node:crypto";
import { readdirSync, readFileSync } from "node:fs";
import http from "node:http";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { readTgzEntries } from "./tar-zip.mjs";

/**
 * Starts an offline local npm registry serving packed .tgz files on 127.0.0.1.
 * Used by CI and local smoke tests to verify real npm optionalDependencies + os/cpu/libc resolution.
 */
export async function startLocalRegistry(tarballDir) {
  const tarballs = new Map();
  const packages = new Map();

  for (const filename of readdirSync(tarballDir).filter((f) => f.endsWith(".tgz")).sort()) {
    const fullPath = path.join(tarballDir, filename);
    const content = readFileSync(fullPath);
    const entries = readTgzEntries(content);
    const pkgEntry = entries.find((e) => e.name === "package/package.json");
    if (!pkgEntry) {
      throw new Error(`Tarball '${filename}' does not contain package/package.json.`);
    }

    const pkgJson = JSON.parse(pkgEntry.content.toString("utf8"));
    const shasum = crypto.createHash("sha1").update(content).digest("hex");
    const integrity = `sha512-${crypto.createHash("sha512").update(content).digest("base64")}`;

    tarballs.set(filename, content);

    if (!packages.has(pkgJson.name)) {
      packages.set(pkgJson.name, { versions: new Map(), latest: pkgJson.version });
    }
    const record = packages.get(pkgJson.name);
    record.versions.set(pkgJson.version, { pkgJson, filename, shasum, integrity });
    record.latest = pkgJson.version;
  }

  if (packages.size === 0) {
    throw new Error(`No .tgz packages found in '${tarballDir}'.`);
  }

  let baseUrl = "";
  const server = http.createServer((req, res) => {
    const reqUrl = new URL(req.url || "/", baseUrl || "http://127.0.0.1");
    const pathname = reqUrl.pathname;

    if (pathname.startsWith("/-/tarballs/")) {
      const filename = decodeURIComponent(pathname.slice("/-/tarballs/".length));
      const content = tarballs.get(filename);
      if (!content) {
        res.writeHead(404, { "Content-Type": "application/json" });
        res.end(JSON.stringify({ error: "Tarball not found" }));
        return;
      }

      res.writeHead(200, {
        "Content-Type": "application/octet-stream",
        "Content-Length": content.length,
      });
      res.end(content);
      return;
    }

    const pkgName = decodeURIComponent(pathname.slice(1));
    const record = packages.get(pkgName);
    if (!record) {
      res.writeHead(404, { "Content-Type": "application/json" });
      res.end(JSON.stringify({ error: "Not found" }));
      return;
    }

    const versionsObj = {};
    for (const [ver, info] of record.versions.entries()) {
      versionsObj[ver] = {
        ...info.pkgJson,
        dist: {
          tarball: `${baseUrl}/-/tarballs/${encodeURIComponent(info.filename)}`,
          shasum: info.shasum,
          integrity: info.integrity,
        },
      };
    }

    const packument = {
      name: pkgName,
      "dist-tags": { latest: record.latest },
      versions: versionsObj,
    };

    const body = Buffer.from(JSON.stringify(packument), "utf8");
    res.writeHead(200, {
      "Content-Type": "application/json",
      "Content-Length": body.length,
    });
    res.end(body);
  });

  await new Promise((resolve, reject) => {
    server.once("error", reject);
    server.listen(0, "127.0.0.1", () => {
      server.off("error", reject);
      const addr = server.address();
      baseUrl = `http://127.0.0.1:${addr.port}`;
      resolve();
    });
  });

  return {
    url: baseUrl,
    packageCount: packages.size,
    close: () =>
      new Promise((resolve, reject) => {
        server.close((err) => (err ? reject(err) : resolve()));
      }),
  };
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const dirArgIndex = process.argv.indexOf("--tarball-dir");
  const tarballDir =
    dirArgIndex >= 0 ? path.resolve(process.argv[dirArgIndex + 1]) : path.resolve("artifacts", "npm");
  const registry = await startLocalRegistry(tarballDir);
  console.log(`Local npm registry serving ${registry.packageCount} packages at ${registry.url}`);
  process.on("SIGINT", async () => {
    await registry.close();
    process.exit(0);
  });
  process.on("SIGTERM", async () => {
    await registry.close();
    process.exit(0);
  });
}
