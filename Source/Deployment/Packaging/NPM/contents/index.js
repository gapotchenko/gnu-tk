#!/usr/bin/env node

// Gapotchenko.GnuTK
//
// Copyright © Gapotchenko and Contributors
//
// File introduced by: Oleksiy Gapotchenko
// Year of introduction: 2025

import platform from "./platform.js";
import { getMetaDirName } from "./polyfills.js";
import os from "node:os";
import path from "node:path";
import fs from "node:fs";
import { spawn } from "node:child_process";

try {
  run(process.argv.slice(2));
} catch (error) {
  console.error("Error: GNU-TK: " + error.message);
  process.exit(1);
}

function run(args) {
  const rid = platform.NET.getRid();

  const processPath = getProcessPath(rid);
  if (!fs.existsSync(processPath)) {
    throw new Error(`Platform '${rid}' is not supported.`);
  }

  const processHandle = spawn(processPath, args, {
    stdio: "inherit",
  });

  process.on("SIGINT", () => {}); // let the launched process handle it
  processHandle.on("exit", (code, signal) => exit(rid, code, signal));
}

function getProcessPath(rid) {
  let processPath = path.resolve(
    path.join(getMetaDirName(), "platforms", rid, "gnu-tk"),
  );
  if (rid.startsWith("win-")) processPath += ".exe";
  return processPath;
}

function exit(rid, code, signal) {
  if (!rid.startsWith("win-") && process.stdout.isTTY) {
    // Reset terminal cursor key and keypad modes.
    process.stdout.write("\x1b[?1l\x1b>");
  }

  // Node reports a null exit code when a signal terminates the child.
  if (code === null) {
    const signalNumber = os.constants.signals[signal];
    code = signalNumber ? 128 + signalNumber : 1;
  }

  process.exit(code);
}
