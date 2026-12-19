#!/usr/bin/env bash
# Fails when an x86-64 Linux binary does not start on a baseline x86-64 CPU (#1559): glibc refused v0.22.0 with "CPU
# ISA level is lower than required". The mark comes from the build machine's C runtime start files, so an image whose
# packages are built for x86-64-v3 (ubuntu-26.04 runners) raises it without any change in this repo. Two checks: the
# mark in the ELF notes, then `--version` under an emulated baseline CPU. Used by the linux-x64 legs of ci.yml and
# release.yml. Needs readelf and qemu-x86_64 (package qemu-user).
# Usage: scripts/check-cpu-level.sh <binary>
set -euo pipefail
if [ "$#" -ne 1 ]; then echo "usage: $0 <binary>" >&2; exit 2; fi
[ -f "$1" ] || { echo "missing $1" >&2; exit 2; }
binary="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
notes="$(LC_ALL=C readelf -n "$binary")"
needed="$(sed -n 's/.*x86 ISA needed: *//p' <<<"$notes")"
if grep -Eq 'x86-64-v[234]' <<<"$needed"; then
  echo "FAIL: $1 needs x86 ISA: $needed (only x86-64-baseline is allowed; build on an older image)" >&2
  exit 1
fi
command -v qemu-x86_64 >/dev/null || { echo "need qemu-x86_64 (apt install qemu-user)" >&2; exit 2; }
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
out="$(XDG_STATE_HOME="$tmp/state" XDG_CONFIG_HOME="$tmp/config" qemu-x86_64 -cpu qemu64 "$binary" --version 2>&1)" ||
  { echo "FAIL: $1 does not run on a baseline x86-64 CPU: $out" >&2; exit 1; }
echo "ok: $1 runs on a baseline x86-64 CPU (ISA mark: ${needed:-none}): $out"
