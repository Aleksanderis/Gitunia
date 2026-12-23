#!/usr/bin/env bash
# Tests the version a source archive builds with (#1613): git fills source-version.txt on export and Directory.Build.props
# reads it. Uses a throwaway repository with copies of those files and asks MSBuild for $(Version); no build, no network.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
fail() { echo "FAIL: $*" >&2; exit 1; }
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_NOSYSTEM=1
export GIT_AUTHOR_NAME=test GIT_AUTHOR_EMAIL=test@example.com GIT_COMMITTER_NAME=test GIT_COMMITTER_EMAIL=test@example.com

repo="$tmp/repo"
git init -q "$repo"
cp "$root/Directory.Build.props" "$root/.gitattributes" "$root/source-version.txt" "$root/global.json" "$repo/"
echo '<Project Sdk="Microsoft.NET.Sdk" />' > "$repo/probe.csproj"
git -C "$repo" add -A
git -C "$repo" commit -qm one

expect() { # <expected> <source dir> <label> [msbuild args]
  local expected="$1" dir="$2" label="$3" actual; shift 3
  actual="$(cd "$dir" && dotnet msbuild probe.csproj -getProperty:Version "$@")"
  [ "$actual" = "$expected" ] || fail "$label: version is '$actual', expected '$expected'"
}
expect_archive() { # <expected> <ref> <label> [msbuild args]
  local expected="$1" ref="$2" label="$3" dir; shift 3
  dir="$(mktemp -d "$tmp/archive.XXXXXX")"
  git -C "$repo" archive "$ref" | tar -x -C "$dir"
  expect "$expected" "$dir" "$label" "$@"
}

expect 0.0.0-dev "$repo" "clone without a tag"
expect_archive 0.0.0-dev HEAD "archive without a tag"
# Lightweight tags, as the releases use.
git -C "$repo" tag v1.2.3
expect 0.0.0-dev "$repo" "clone at a tag"
expect_archive 1.2.3 v1.2.3 "archive of a tag"
expect_archive 9.9.9 v1.2.3 "archive with -p:Version" -p:Version=9.9.9
git -C "$repo" commit -q --allow-empty -m two
expect_archive 0.0.0-dev HEAD "archive of a commit after a tag"
git -C "$repo" tag v1.3-rc.1
expect_archive 1.3-rc.1 v1.3-rc.1 "archive of a two-part pre-release tag"
git -C "$repo" commit -q --allow-empty -m three
expect_archive 0.0.0-dev HEAD "archive of a commit after a pre-release tag"
git -C "$repo" tag v1.3.0-rc-2
expect_archive 1.3.0-rc-2 v1.3.0-rc-2 "archive of a pre-release tag with a hyphen"
git -C "$repo" checkout -q HEAD~1
git -C "$repo" tag v1.3
expect_archive 1.3 v1.3 "archive of a final tag on the pre-release commit"
rm "$repo/source-version.txt"
expect 0.0.0-dev "$repo" "tree without source-version.txt"
echo "source version test passed"
