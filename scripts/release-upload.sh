#!/usr/bin/env bash
# Puts the files of a release run onto the release of a tag (#1612). No release: makes a draft. A draft: replaces its
# assets (a re-run after a partial failure). A published release: adds only missing assets, never replaces one, because
# the Homebrew formula and the AUR packages pin the checksums of what was published.
# Usage: scripts/release-upload.sh <tag> <dist-dir>   (needs gh, GH_TOKEN and GITHUB_REPOSITORY)
# Used by the `release` job of release.yml; test: scripts/test-release-upload.sh.
set -euo pipefail
if [ "$#" -ne 2 ]; then echo "usage: $0 <tag> <dist-dir>" >&2; exit 2; fi
tag="$1"; dist="$2"; repo="${GITHUB_REPOSITORY:?}"

if ! draft="$(gh release view "$tag" --repo "$repo" --json isDraft --jq .isDraft 2>/dev/null)"; then
  # --verify-tag makes a missing tag an error: this never creates one.
  gh release create "$tag" "$dist"/* --repo "$repo" --draft --verify-tag --generate-notes --title "$tag"
  exit 0
fi
# Anything but a clear "true" is treated as published.
if [ "$draft" = "true" ]; then
  gh release upload "$tag" "$dist"/* --repo "$repo" --clobber
  exit 0
fi

assets="$(gh release view "$tag" --repo "$repo" --json assets --jq '.assets[].name')"
# GitHub stores `~` in an asset name (a pre-release .deb or .rpm) as `.`.
published() { grep -qxF -- "${1//\~/.}" <<<"$assets"; }
digest() { sha256sum "$1" | cut -d ' ' -f 1; }
upload() { gh release upload "$tag" "$@" --repo "$repo"; }
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT

# A file and its .sha256 are handled as a pair: a new build is not byte-identical, so its checksum must never join an
# older published file, nor the other way round.
for file in "$dist"/*; do
  case "$file" in *.sha256) continue ;; esac
  name="$(basename "$file")"; sum="$file.sha256"
  if published "$name" && published "$name.sha256"; then
    echo "kept: $name is already published"
  elif published "$name"; then
    [ -f "$sum" ] || continue
    gh release download "$tag" --repo "$repo" --pattern "${name//\~/.}" --output "$work/$name"
    (cd "$work" && sha256sum "$name" > "$name.sha256")
    upload "$work/$name.sha256"
  elif published "$name.sha256"; then
    gh release download "$tag" --repo "$repo" --pattern "${name//\~/.}.sha256" --output "$work/$name.sha256"
    if [ "$(cut -d ' ' -f 1 "$work/$name.sha256")" = "$(digest "$file")" ]; then upload "$file"
    else echo "::warning::$name is not added: it does not match its published checksum"; fi
  elif [ -f "$sum" ]; then
    upload "$file" "$sum"
  else
    upload "$file"
  fi
done
