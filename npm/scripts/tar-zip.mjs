import { spawn, spawnSync } from "node:child_process";
import { existsSync } from "node:fs";
import path from "node:path";
import zlib from "node:zlib";

const ZIP_EOCD_SIG = 0x06054b50;
const ZIP_CD_SIG = 0x02014b50;
const ZIP_LOCAL_SIG = 0x04034b50;

/**
 * Extracts a single file entry from a standard ZIP archive (such as a .nupkg) using only Node.js built-ins.
 */
export function extractZipEntry(zipBuffer, targetPath) {
  const normalizedTarget = targetPath.replaceAll("\\", "/");
  const eocdOffset = findZipEocd(zipBuffer);
  if (eocdOffset < 0) {
    throw new Error("Invalid ZIP archive: End of Central Directory record not found.");
  }

  const totalEntries = zipBuffer.readUInt16LE(eocdOffset + 10);
  const cdOffset = zipBuffer.readUInt32LE(eocdOffset + 16);

  let cursor = cdOffset;
  for (let i = 0; i < totalEntries; i++) {
    if (cursor + 46 > zipBuffer.length || zipBuffer.readUInt32LE(cursor) !== ZIP_CD_SIG) {
      throw new Error(`Invalid ZIP Central Directory header at offset ${cursor}.`);
    }

    const method = zipBuffer.readUInt16LE(cursor + 10);
    const compressedSize = zipBuffer.readUInt32LE(cursor + 20);
    const uncompressedSize = zipBuffer.readUInt32LE(cursor + 24);
    const nameLen = zipBuffer.readUInt16LE(cursor + 28);
    const extraLen = zipBuffer.readUInt16LE(cursor + 30);
    const commentLen = zipBuffer.readUInt16LE(cursor + 32);
    const localHeaderOffset = zipBuffer.readUInt32LE(cursor + 42);

    const rawName = zipBuffer.subarray(cursor + 46, cursor + 46 + nameLen).toString("utf8");
    const entryName = rawName.replaceAll("\\", "/");

    if (entryName === normalizedTarget) {
      if (localHeaderOffset + 30 > zipBuffer.length || zipBuffer.readUInt32LE(localHeaderOffset) !== ZIP_LOCAL_SIG) {
        throw new Error(`Invalid ZIP Local File Header at offset ${localHeaderOffset} for '${targetPath}'.`);
      }

      const localNameLen = zipBuffer.readUInt16LE(localHeaderOffset + 26);
      const localExtraLen = zipBuffer.readUInt16LE(localHeaderOffset + 28);
      const dataStart = localHeaderOffset + 30 + localNameLen + localExtraLen;
      const dataEnd = dataStart + compressedSize;
      if (dataEnd > zipBuffer.length) {
        throw new Error(`Truncated ZIP entry data for '${targetPath}'.`);
      }

      const slice = zipBuffer.subarray(dataStart, dataEnd);
      let output;
      if (method === 0) {
        output = Buffer.from(slice);
      } else if (method === 8) {
        output = zlib.inflateRawSync(slice);
      } else {
        throw new Error(`Unsupported ZIP compression method ${method} for '${targetPath}'.`);
      }

      if (output.length !== uncompressedSize) {
        throw new Error(
          `Extracted size mismatch for '${targetPath}': expected ${uncompressedSize} bytes, got ${output.length}.`,
        );
      }

      return output;
    }

    cursor += 46 + nameLen + extraLen + commentLen;
  }

  throw new Error(`ZIP entry '${targetPath}' not found.`);
}

function findZipEocd(buf) {
  const minOffset = Math.max(0, buf.length - 22 - 65535);
  for (let offset = buf.length - 22; offset >= minOffset; offset--) {
    if (buf.readUInt32LE(offset) === ZIP_EOCD_SIG) {
      const commentLen = buf.readUInt16LE(offset + 20);
      if (offset + 22 + commentLen === buf.length) {
        return offset;
      }
    }
  }
  return -1;
}

/**
 * Reads regular file entries (name, mode, content) from a gzipped tar archive (.tgz).
 */
export function readTgzEntries(tgzBuffer) {
  const tar = zlib.gunzipSync(tgzBuffer);
  const entries = [];
  let offset = 0;
  let paxPath = null;

  while (offset + 512 <= tar.length) {
    const header = tar.subarray(offset, offset + 512);
    if (isZeroBlock(header)) {
      break;
    }

    const rawName = readTarString(header, 0, 100);
    const mode = parseInt(readTarString(header, 100, 8), 8) || 0;
    const size = parseInt(readTarString(header, 124, 12), 8) || 0;
    const typeFlag = String.fromCharCode(header[156]);
    const prefix = readTarString(header, 345, 155);
    const fullName = paxPath || (prefix ? `${prefix}/${rawName}` : rawName);
    paxPath = null;

    const dataStart = offset + 512;
    const dataEnd = dataStart + size;
    if (dataEnd > tar.length) {
      throw new Error(`Truncated tar entry '${fullName}'.`);
    }

    const content = Buffer.from(tar.subarray(dataStart, dataEnd));
    if (typeFlag === "x") {
      paxPath = parsePaxPath(content.toString("utf8"));
    } else if (typeFlag === "0" || typeFlag === "\0") {
      entries.push({ name: fullName, mode, size, content });
    }

    const paddedSize = Math.ceil(size / 512) * 512;
    offset = dataStart + paddedSize;
  }

  return entries;
}

function isZeroBlock(block) {
  for (let i = 0; i < block.length; i++) {
    if (block[i] !== 0) {
      return false;
    }
  }
  return true;
}

function readTarString(buf, start, length) {
  const end = buf.indexOf(0, start);
  const sliceEnd = end >= start && end < start + length ? end : start + length;
  return buf.subarray(start, sliceEnd).toString("utf8").trim();
}

function parsePaxPath(paxText) {
  for (const line of paxText.split("\n")) {
    const space = line.indexOf(" ");
    if (space < 0) continue;
    const kv = line.slice(space + 1);
    if (kv.startsWith("path=")) {
      return kv.slice("path=".length);
    }
  }
  return null;
}

function resolveWindowsNpmCli() {
  const candidates = [
    path.join(path.dirname(process.execPath), "node_modules", "npm", "bin", "npm-cli.js"),
  ];

  if (process.env.npm_execpath && path.basename(process.env.npm_execpath).toLowerCase() === "npm-cli.js") {
    candidates.push(process.env.npm_execpath);
  }

  if (process.env.APPDATA) {
    candidates.push(path.join(process.env.APPDATA, "npm", "node_modules", "npm", "bin", "npm-cli.js"));
  }

  for (const candidate of candidates) {
    if (existsSync(candidate)) {
      return candidate;
    }
  }

  for (const dir of (process.env.PATH ?? "").split(path.delimiter)) {
    if (!dir) continue;
    const candidate = path.join(dir, "node_modules", "npm", "bin", "npm-cli.js");
    if (existsSync(candidate)) {
      return candidate;
    }
  }

  throw new Error(
    "Unable to locate npm-cli.js on Windows. Ensure Node.js and npm are installed and on PATH.",
  );
}

function resolveNpmInvocation(args) {
  if (process.platform === "win32") {
    return {
      command: process.execPath,
      spawnArgs: [resolveWindowsNpmCli(), ...args],
    };
  }

  return {
    command: "npm",
    spawnArgs: args,
  };
}

/**
 * Runs the npm CLI cross-platform without invoking a shell or cmd.exe quoting.
 */
export function runNpm(args, options = {}) {
  const { command, spawnArgs } = resolveNpmInvocation(args);
  return spawnSync(command, spawnArgs, {
    encoding: "utf8",
    ...options,
  });
}

/**
 * Asynchronous version of runNpm so an in-process HTTP server (e.g. smoke-registry) can serve requests while npm runs.
 */
export function runNpmAsync(args, options = {}) {
  const { command, spawnArgs } = resolveNpmInvocation(args);

  return new Promise((resolve, reject) => {
    const child = spawn(command, spawnArgs, options);
    let stdout = "";
    let stderr = "";
    if (child.stdout) {
      child.stdout.on("data", (chunk) => {
        stdout += chunk.toString("utf8");
      });
    }
    if (child.stderr) {
      child.stderr.on("data", (chunk) => {
        stderr += chunk.toString("utf8");
      });
    }
    child.on("error", reject);
    child.on("close", (status) => resolve({ status, stdout, stderr }));
  });
}

export function compareSemverTriplet(a, b) {
  const parse = (v) =>
    v
      .trim()
      .replace(/^v/, "")
      .split("-")[0]
      .split(".")
      .map((part) => Number.parseInt(part, 10) || 0);
  const pa = parse(a);
  const pb = parse(b);
  for (let i = 0; i < 3; i++) {
    const diff = (pa[i] || 0) - (pb[i] || 0);
    if (diff !== 0) return diff;
  }
  return 0;
}
