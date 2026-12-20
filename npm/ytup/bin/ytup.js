#!/usr/bin/env node
"use strict";

const { spawn } = require("node:child_process");
const os = require("node:os");
const { resolveBinary } = require("../lib/resolve");

function main() {
  let resolved;
  try {
    resolved = resolveBinary();
  } catch (err) {
    process.stderr.write(`${err.message}\n`);
    process.exit(1);
  }

  // On Ctrl+C, the terminal signals both this launcher and ytup. Ignore SIGINT here so ytup can finish its
  // ConsoleCancellation cleanup (saving upload progress and exiting with 130) before Node exits.
  const ignoreSigint = () => {};
  process.on("SIGINT", ignoreSigint);

  const child = spawn(resolved.binaryPath, process.argv.slice(2), {
    stdio: "inherit",
    windowsHide: false,
  });

  // Unlike terminal Ctrl+C, SIGTERM sent to the launcher PID is not automatically forwarded to the child.
  const forwardSigterm = () => {
    if (!child.killed) {
      child.kill("SIGTERM");
    }
  };
  process.on("SIGTERM", forwardSigterm);

  child.on("error", (err) => {
    process.off("SIGINT", ignoreSigint);
    process.off("SIGTERM", forwardSigterm);
    process.stderr.write(`ytup: Failed to launch '${resolved.binaryPath}': ${err.message}\n`);
    process.exit(1);
  });

  child.on("exit", (code, signal) => {
    process.off("SIGINT", ignoreSigint);
    process.off("SIGTERM", forwardSigterm);

    if (typeof code === "number") {
      process.exit(code);
    }

    if (signal) {
      const sigNum = os.constants.signals[signal];
      process.exit(typeof sigNum === "number" ? 128 + sigNum : 1);
    }

    process.exit(1);
  });
}

main();
