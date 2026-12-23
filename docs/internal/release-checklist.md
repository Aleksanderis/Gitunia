# Release checklist

*Internal note for maintainers. How the pieces fit: `docs/architecture.md`, "Releases"; why: `docs/internal/decisions.md`.*

Tags are three-part from the next release (`v0.10.0`, then `v0.10.1`, ...). Earlier releases are two-part (`v0.9`). Both forms work everywhere: `release.yml` accepts `v0.8`, `v1.2.3` and `v1.2.3-rc.1`; `scripts/homebrew-formula.sh` takes `x.y` and `x.y.z` (#1278), and the install scripts take the tag as given (strip the `v`, compare as text, pick assets by suffix); `gitunia update` reads `v0.9` as `0.9.0`, so `v0.9 < v0.10.0` and `v0.9 == v0.9.0` (`ReleaseVersion`, #1299).

## 1. Before tagging

- `main` is the commit to release, pushed, and its CI is green. The release reuses that push run (or a green full `ci.yml` dispatch run of the commit), and `check` takes under a minute. Tag before it ends and the release dispatches a second CI run and waits for it.
- Optional dry run (builds and packs every leg, makes no release and no tag; archives stay as workflow artifacts):
  `gh workflow run release.yml --ref <branch> -f tag=v0.0.0-dryrun`
- Check the winget state: the `WINGET_SUBMIT` repository variable (only `true` submits) and any open `Gitunia.Gitunia` PR in winget-pkgs (an open one makes the run skip).

## 2. Tag

`git tag v0.10.0` and `git push origin v0.10.0` (agents do this without asking after a run that merged user-visible changes, #1500; otherwise only with the owner's say-so). Never tag a commit that already has a `v*` tag: its source archive holds one tag name, so the new tag can change the older archive and break packager checksums (#1613). Never move or delete a pushed tag or a published release: fix forward with the next patch, and ask the owner before deleting a draft. The tag push starts `release.yml`:

1. `check`: validates the tag shape, reuses a green `ci.yml` run for the commit (push to `main` or dispatch), else dispatches one.
2. `build-x64` (linux-x64, win-x64) and `build-extra` (osx-arm64, linux-arm64, win-arm64): AOT publish with `-p:Version` (osx-arm64 and win-arm64 first run the tests marked `Os=Platform`, linux-arm64 all tests), archive smoke test (`--version`), Linux `.deb`/`.rpm` install tests in clean containers. A red extra leg does not block the draft. The osx-arm64 leg runs on `macos-latest` and checks the runner is Apple silicon and the binary's `minos` is 12.0 (#1621); raising that minimum (a .NET upgrade) is a decision to log, then change the step.
3. `release`: makes a **draft** release with generated notes and writes an overview of the downstream steps to its step summary.

To re-run a real release by hand (the tag must exist; dispatch on the tag): `gh workflow run release.yml --ref v0.10.0 -f tag=v0.10.0 -f dry_run=false`.

## 3. Review the draft

- Asset list: archive and `.sha256` for every platform you expect (arm64 and osx files are missing when an extra leg was red), `.deb`, `.rpm`.
- A draft without the `osx-arm64` or `linux-arm64` archives makes Homebrew fail after publishing (and the AUR `gitunia-bin` package cannot update): fix the red leg and re-run `release.yml` first, or expect to catch that up by hand.
- Read and edit the generated notes; read the `release` job's step summary for what the downstream workflows will do.
- Tick "pre-release" only for a real pre-release: both downstream workflows skip those.

## 4. Publish

Publishing the draft triggers two workflows (`release: published`):

- `winget.yml`: submits with wingetcreate only when `WINGET_SUBMIT` is `true` and `WINGET_TOKEN` is set, and not while an earlier `Gitunia.Gitunia` PR of the owner is open in winget-pkgs. Otherwise it ends green with a notice and does nothing.
- `homebrew.yml`: commits `Formula/gitunia.rb` to `Aleksanderis/homebrew-tap` using `HOMEBREW_TAP_TOKEN` (no switch; green notice without the token, red if the tap cannot be cloned).

Every run that does nothing writes the reason to its job summary. After publishing, read both runs (`gh run list --workflow winget.yml -L 1`, same for `homebrew.yml`).

## 5. Catch up a downstream step by hand

Manual runs work for a published release and skip the pre-release check, but still need their secret (`WINGET_TOKEN`, `HOMEBREW_TAP_TOKEN`).

- Homebrew: `gh workflow run homebrew.yml -f version=0.10.0` (version without the `v`: `0.9` or `0.10.0`).
- winget: `gh workflow run winget.yml -f tag=v0.10.0` (with the `v`). Add `-f force=true` to submit although an earlier PR is still open. A manual run ignores `WINGET_SUBMIT`. A release skipped because of an open PR is not retried, so dispatch it once that PR is merged or closed.

Agents never dispatch the winget workflow and never write to winget-pkgs. An agent publishing a release after a run (#1500) opens a winget PR only through `winget.yml`, and only while the owner has `WINGET_SUBMIT=true`.

## Packagers

The AUR packages `gitunia` and `gitunia-bin` are maintained by the community; we have no step on the AUR. What they need from us:

- Tags and asset names stay stable.
- Published files are never replaced: the checksums in the AUR and Homebrew depend on them. A re-run of `release.yml` only adds missing files to a published release; never upload over one by hand either. Never re-run `release.yml` for v0.28.1 or older (not even "Re-run jobs"): a tag runs its own copy of the workflow, which still replaces published files.
- New dependencies (run or build time) and build changes (SDK, publish flags, project paths) are named in the release notes.
- A build from a tag's source archive reports that tag's version by itself (#1613). A build from a git clone should pass `-p:Version=<version>`, else it reports `0.0.0-dev`. Tags up to v0.28.1 have no version in their archive.

## 6. Afterwards

- `gitunia --version` from the released archive, and `gitunia update --check` on an older install, show the new release.
- Anything that went wrong becomes an issue, not a note.
