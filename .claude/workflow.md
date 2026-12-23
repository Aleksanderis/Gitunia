# Workflow profile

## Docs

- roadmap: `docs/internal/roadmap.md` (milestone goals, open questions)
- decisions: `docs/internal/decisions.md`
- testing: `docs/testing.md`
- routing: CLAUDE.md "Which doc to read" table; read the rows for the area an issue touches
- retrospectives: `docs/internal/retrospectives.md`

## Commands

- build: `dotnet build` (analyzers on, warnings are errors; also the lint step)
- test: `dotnet test`
- test, one project/filter: `dotnet test <project> --filter <expr>`
- lint: `dotnet build`; no code inspection step in a task or review (the daily `inspect.yml` does it, `docs/testing.md`)
- extra gate when dependencies or project files change: `dotnet publish src/Gitunia.Tui -c Release -o <outdir>` (Native AOT, fails on any `IL*` warning)
- start/smoke the real app: `<outdir>/gitunia` (see `tui-smoke-testing`)

## Policy

- default branch: `main`
- branch names: `feature/<issue>-<slug>`, `fix/<issue>-<slug>`, `spike/<issue>-<slug>`
- merge style: merge commits only, never squash or rebase, never force-push
- `needs-review` issues: `merge` (merge as usual, owner reviews afterwards); `spike` issues are never merged by an agent
- autonomy: `autonomous` (never wait for the owner: merge dependencies yourself, decide from the docs, report afterwards)
- push policy: as `CLAUDE.md` "Git conventions" (it wins): never push without the owner's confirmation, except the autonomous PR flow (agents push their `feature/`/`fix/` branches, open and merge PRs, and screenshots `publish`/`clean`, plain pushes only; release tags and publishing per the `release:` line below). Ad-hoc owner requests are committed locally and not pushed.
- CI: `automatic` (re-enabled at go-public, 2026-11-07, superseding the manual-only decision of 2026-10-18): runs on PRs, pushes to `main` and dispatch (release tags run `release.yml`). Local build and tests stay the first gate; a run takes about 4-6 minutes
- extra labels: `needs-owner` (only the owner can settle it; never picked), `blocked-upstream` (waits on an upstream fix or release; never picked), `windows-vm` (needs Windows; picked only by sessions running on Windows), `tracking` (never picked as work), `owner` (filed by the owner)
- a new issue gets a milestone (`gh issue create -m "<milestone>"`); an existing issue without a milestone is a backlog item on purpose and never gets one added (owner, 2026-11-18); bugs, follow-ups and loose ends go to the rolling "M11 - Ongoing improvements" unless they belong to an open goal milestone; a blocking condition is a label, never a milestone (`docs/internal/roadmap.md`, M11)
- release: `after-run` (a run that merged user-visible changes ends with a release; tag, pre-release flag and publish choices follow `docs/internal/release-checklist.md`). Cut as for v0.13.0 and v0.14.0 (default bump: minor for features, patch for fixes only): a lightweight `git tag vX.Y.Z` on the pushed `main` commit and `git push origin vX.Y.Z` starts `release.yml`, which makes a draft release; review its assets and notes, then publish it. No confirmation needed for the tag push or publishing (owner, #1500; `CLAUDE.md` "Pushing"); the run reports the release URL
- project board: https://github.com/users/Aleksanderis/projects/4, started work: `In progress`
- commit message format: Conventional Commits (`feat:`, `fix:`, `docs:`, `test:`, `refactor:`, `chore:`, `ci:`)
- context limit: 150000

## Hot paths

Git output parsers, graph layout and scrolling, per-frame rendering, caches, startup (well under 100 ms). Budgets and numbers: `docs/internal/performance.md`.

## Agent run-time rules

Owner rules from 2026-11-01, after hour-long runs, except the flaky-test bullet (owner, 2026-12-22) and the last bullet (CI decision 2026-10-18).

- No `scripts/measure.sh` or A/B performance rounds per issue (measure once at the milestone's composition-root issue, if at all).
- One normal `dotnet test`, then rerun only the affected project after a fix; never full-suite loops.
- The `reviewer` runs once and must not run tests or builds.
- Smoke runs of the binary use a private `XDG_STATE_HOME` and `XDG_CONFIG_HOME` (never the owner's real session file).
- Merge only after a CI run for the PR's head commit exists and is green; if none has appeared a few minutes after the push, say so in the report and stop (open PR), never merge on local tests alone.
- Red CI run (owner, 2026-12-22): read its failed log first (a rerun replaces it, #1290). A test failure, in the PR's own code or not, gets a root-cause fix with a repeat run that proves it (the loop leg of `ci.yml`, `docs/testing.md`) before the merge: no rerun until green, no retry and no swallowed exception that hides it. Rerun a job only when no test ran (for example no runner was available).
- GitHub API budget (the account has 5000 REST calls an hour, shared by every agent and session; `gh run watch` polls every 3 s by default and ran it dry on 2026-11-10): wait for CI with exactly one `gh run watch <id> --exit-status -i 60` per run, never several watchers for one run and no polling loops of `gh run list` / `gh pr checks`; run `gh api rate_limit` (free) before starting a wait and stop with a report instead of retrying when `remaining` is under 200; save a failed log once with `gh run view <id> --log-failed > file` and read the file.
- After the merge the agent starts no background watch, monitor or polling (no waiting on CI) and ends with its report.
- Verify locally, open the PR ready, push once; no screenshots without a visual change; no empty commits or comment-only nits.

## Self-review additions

- layering: Git -> Core (pure) -> App (effects, no Terminal.Gui) -> Tui (only console)
- no static or global current repo; every git call takes an explicit path, is async, cancellable and has a timeout
- destructive operations confirm in the UI and keep an undo path (reflog hint)
- Native AOT: no reflection or runtime codegen; run the AOT publish after adding a dependency
- keymap doc is generated (`scripts/gen-keymap-doc.sh`) and must be current
- no platform-specific APIs outside the platform abstraction; no hardcoded separators, `/tmp` or `/dev/null`

## Review checklist

`.claude/review-checklist.md` (read by the reviewer and by implementers before review).

## Visual verification

`scripts/screenshot.sh` (see the `screenshots` skill); images are hosted in the `<repo>-screenshots` repository.
