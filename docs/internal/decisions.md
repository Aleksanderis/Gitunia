# Decisions

*Internal design note for maintainers and agents. Not needed to use or contribute to Gitunia.*

Short dated log of live, non-obvious settled choices that cut across docs. Add an entry only when the choice is not already evident from `ux.md` and its parts (`ux-*.md`), `architecture.md` or the code, or when it overrides an earlier decision; a behaviour change documented in `ux.md` needs none. Agents follow these without asking. Open questions live in `roadmap.md`. Superseded, closed and purely historical entries are archived word for word in `history/decisions.md` (not required reading).

Format: dated heading, entries appended at the end, each starting with a bold topic tag (**Stack**, **Architecture**, **Git layer**, **UI**, **Testing**, **Process**, **Code structure**), one or two lines (decision and why), a blank line between entries. The full text of long entries, implementation detail, measurements and limits live in `docs/internal/history/` (moved there, same wording), the area docs (`architecture.md`, `git-layer.md`, `ux.md`, `testing.md`), or the issue or PR. When a decision changes, append a new entry that supersedes the old one; archive the old entry once the new one states the outcome (see 2026-10-30).

## 2026-10-10

**Stack:** C# on .NET with Native AOT (Rust was the runner-up). Why: the owner is a .NET developer doing heavy agentic development, so the code must stay reviewable by them.

**Git layer:** Git access via the `git` CLI, not libgit2. Why: it matches the user's real config, hooks, credentials and new git features such as worktrees.

**Architecture:** Standalone multi-repo client (tabs, picker, session restore), not bound to the current directory. Why: retrofitting multi-repo later is expensive, so the Git API is repository-scoped from the start.

**Platform:** Cross-platform from day one (Linux first; macOS lowest priority and droppable). Platform-specific code only behind a platform abstraction.

**Stack:** Minimum git 2.43, `net10.0`, JSON config with source generation, MIT licence, binary name `gitunia`, config in a `gitunia` dir (location: see the 2026-10-16 Platform entry). Why: LTS on current distros and AOT-safe.

**Process:** Other open-source Git clients are sources of ideas, never of copied code. Why: licence hygiene.

**Process:** Spikes live on unmerged `spike/` branches and close with findings; `needs-review` issues are merged by the owner while agents continue elsewhere.

**Process:** PRs are merged with a merge commit (never squash or rebase) and the branch is deleted afterwards. Why: the owner wants the full branch history visible in the graph.

**UI:** Renderer is Terminal.Gui v2 (2.5.0), not a custom renderer (M0 decision #7, owner chose after the spikes). Why: toolkit widgets are far easier to read and maintain, and it is fast enough; accepted costs are startup near the 100 ms budget, a larger binary and a native library. Numbers: `docs/internal/history/architecture.md`.

## 2026-10-11

**Architecture:** The keymap engine (#19) is pure: bindings are rows with a view hierarchy, and a binding that is a strict prefix of a longer one is a conflict (no chord timeout). Key notation is the `ux.md` one.

**UI:** An Esc followed by a key within a few milliseconds arrives as `Alt-<key>` (terminal limitation); scripts must send them separately.

**UI:** Clipboard (#52) uses OSC 52 with env-based detection (injected lookup, tmux and screen passthrough). Why: no platform clipboard APIs; success is a best guess because OSC 52 has no acknowledgement.

## 2026-10-12

**Architecture:** Background tabs load lazily (#91, #111): only the active tab loads, idle preloading was rejected (first visit ~37 ms, ~0.5-1 MB per loaded tab). Background markers come from a status poller (#129).

**UI:** `Ctrl-j`, `Ctrl-^` and `Ctrl-h` arrive as other keys in Terminal.Gui 2.5.0 under tmux; `KeyTranslator` maps `Ctrl-j` and `Ctrl-^` back so the documented bindings work; `Ctrl-h` arrives as `Ctrl-Backspace` and is not mapped.

**UI:** Mouse is optional and the keyboard path stays complete; if Terminal.Gui's mouse is limited over tmux or ssh, document the limits.

**UI:** Drag, resize, buttons and overlays (#100) follow the same rule; drag-select is the existing Visual mode, and pane resizing has keys (`Ctrl-w > < + - =`) because nothing may be mouse-only.

**Git layer:** Background status polling (#135) uses `--untracked-files=normal`. Why: the tab bar only needs to know the tree is dirty, and it is far cheaper on trees with many untracked files.

## 2026-10-13

**UI:** The default palette (#216) is Catppuccin Mocha (dark) and Latte (light), colour values from https://catppuccin.com/palette (MIT, values only); Latte accents are darkened until they pass the contrast test.

**Process:** Screenshots of the real UI (#227) are made from a tmux capture of the live binary with `tools/AnsiToSvg`, local only, never in CI. Why: no extra dependency and it shows real key-driven states.

**Process:** Screenshots are hosted in the separate private repository `Aleksanderis/Gitunia-screenshots` (#229, owner decision); agents may push there with plain pushes. Why: the images' history can be reset without touching the code repository.

## 2026-10-14

**Process:** Decision entries are short: 1-3 lines (decision and why), a bold topic tag, a blank line between entries; detail lives in the area doc or the issue. Why: the log grew to ~62 KB and was hard to read. Done in #253.

**Code structure:** Folders group by domain first, technical kind second (`Models/` inside a domain); test folders mirror the code. Why: one flat folder with 72 files hides what belongs together. Done in #246.

**Code structure:** Pure parsers and formatters are static; classes with I/O, a clock or a cache are instances with constructor injection, wired by hand, no DI container (AOT). Why: static leaves no seam for fakes (#252).

**Code structure:** Git readers are instances holding a `GitRunner` and taking a `RepositoryLocation` per call; `GitServices.Create` is the hand-wired composition root and the Tui sees reader interfaces (#252).

## 2026-10-15

**UI:** User-visible text spells out "Repository", never "Repo" (sidebar title fallback, picker tag, docs; #262, owner decision). Stable ids such as `repo.pin` keep the short form.

**Code structure:** `RepositoryOperationDetector` and `FramePrinter` are instances, not static, so they can be faked (#269).

**Code structure:** Unused usings (IDE0005) fail the build; Roslyn needs `GenerateDocumentationFile` for it, so doc warnings CS1573/1591 are silenced (CS1574/1734 were re-enabled in #295). Small `Models/` folders (Refs, Watching, Execution) stay for consistency (#258).

**UI:** Status bar hints (#287, owner): wording stays short and is not derived from `ActionCatalog` titles; each hint names an `ActionId` per key and a test checks the default keymap binds the key to it.

**Git layer:** Non-UTF-8 paths (#94) are decoded surrogate-escaped and reach git on stdin, never as arguments; line patches of such files are refused and the files staged whole.

**UI:** Commit message editor (#314): an own `MessageEditor` in Core drawn by our renderer, not Terminal.Gui `TextView` (obsolete, its replacement is a separate package to vet for AOT); testable without a terminal.

**UI:** `q` always quits from any pane (#333); `h` and `Esc` step back. Supersedes "q goes back one level".

**UI:** Vim-safe keys (#335, owner): standard vim keys keep their vim meaning; Gitunia actions use `<space>` chords or `Ctrl-`/`Alt-` keys. Mapping in `docs/ux.md` ("Key rule").

**Git layer:** Hunk and line staging (#31): the file's diff is re-read with default context and the picked lines applied with `git apply --cached` (`-R` to unstage), never built from the rows on screen.

**UI:** Discard (#33) is always behind a Confirm dialog that states what is lost; no dangling stash; one file at a time.

## 2026-10-16

**UI:** vim-safe keys (#338, owner): diff display toggles move to the `<space>v` family (`w` `i` `f` `s` `l`), `@` to `<space>h`, `gr` to `<space>f`; `q` `h` `l` `]` `[` `?` `Y` `+` `-` `gd` `gc` `gf` stay as documented exceptions (read-only panes or navigation, muscle memory; list in `docs/ux.md`).

**Platform:** Untracked names that are not valid UTF-8 are deleted on Linux only, by raw bytes through libc `unlink`/`rmdir` (P/Invoke) after `git ls-files -o -z` lists them; Windows and macOS keep the refusal (#358). Why: process arguments cannot carry such bytes and .NET paths are strings.

**UI:** Drafts and quit (#369): a missing tab's draft moves to the replacing tab; `q` quits at once unless the final session save fails with an unsent message. Supersedes the quit-guard removal of #347.

**Platform:** Config and state dirs are the same on every OS: `$XDG_CONFIG_HOME/gitunia` or `~/.config/gitunia`, `$XDG_STATE_HOME/gitunia` or `~/.local/state/gitunia` (supersedes the per-OS dirs, e.g. `%APPDATA%`). Why: Gitunia is a terminal app, config is hand-edited and kept in dotfiles repositories, and config stays apart from machine-local state.

## 2026-10-17

**Git layer:** M3 calls that could open an editor pass `--no-edit` or `-c core.editor=true`. Pull is fast-forward only, fetch prunes, force push is `--force-with-lease` only. Cancel of fetch/pull/push is `Esc`, never `<space>x`.

**Git layer:** A call that runs or advances a merge, rebase, pick or revert returns `OperationResult` (`Completed` or `Conflicted`), decided in one place (`OperationRunner`); editor-capable calls pass `-c core.editor=true`. Why: #38-#40 and the interactive rebase reuse it instead of each guessing "did it stop?".

**Git:** Pick/revert cancelled or timed out midway (#439) is aborted like any other failure, so no half-applied sequence stays; the old tip is in the reflog. Why: the user cancelled the whole action, and a banner for a state they never chose is worse.

## 2026-10-18

**UI:** Prompts that ask for text or a choice are centred popups (#470): one `PromptPopup` record and frame builder, exposed by prompt handlers; the status bar keeps transient messages and find-as-you-type bars (search, jump, filters). Why: a status-bar input is not evident, especially for mouse-started actions. Supersedes the status bar prompts of the reflog entry.

**UI:** Pane focus by `Ctrl-h/j/k/l` (#473, owner): Alt clashes with multiplexers; same actions as `Ctrl-w h/j/k/l`, Normal mode only so Backspace/Enter in text entry are never stolen; `Ctrl-Backspace` is the Ctrl-h fallback.

**UI:** No right-, middle- or Ctrl-click bindings (#479, owner): they feel like a desktop app and multiplexers may swallow them. The mouse path of the row actions menu is a `...` marker at the right edge of the selected graph or sidebar row (not click-on-selected-row: it clashes with sidebar activate and graph double-click). Supersedes the right-click wording of #428, #434, #436 and #471; #477 is moot.

**UI:** Settings (owner, 2026-10-18): one general settings screen (#465), no separate theme picker (#464 folded in); it writes the config file by a minimal text edit of the changed key (comments kept) and refuses to save a file that does not parse. **Stack:** config format stays JSON with comments and trailing commas (source-generated, AOT-safe); TOML and YAML rejected for now.

**UI:** Below 14 rows (no details pane) the graph row menu omits "Open details" and `Enter` shows a notice instead of moving focus (#490). Zooming was rejected: the pane is hidden by design and the graph is the useful view there. Supersedes the "always listed" sentence of the #486 entry.

**Git layer:** Interactive rebase engine (#399) writes the todo itself and hands it to git through `-c sequence.editor` pointing at `gitunia --sequence-editor` (no new env var; a set `GIT_SEQUENCE_EDITOR` is refused); rewords are `exec git commit --amend -F`. Ranges with merge commits are refused and `--root` is supported (owner, 2026-10-18); details in git-layer.md.

**UI:** Merge commits (#95) keep showing the diff and file list against the first parent (what the merge brought into the branch); the Changes heading names that parent. Combined diffs and a per-parent switch were not added: a clean merge has an empty `--cc` diff, and a switch needs a new key (follow-up: #497).

**Git:** Remote calls (#44) set `GIT_SSH_COMMAND` with `-o BatchMode=yes` (the one env var beyond `LC_ALL` and `GIT_TERMINAL_PROMPT`): ssh prompts on the tty, not stdin. Pull is always `--no-rebase --ff-only`. Detail in `git-layer.md`.

**UI:** `DisplayWidth` treats East Asian Width W/F (Unicode 16.0) as two columns, from a constant sorted range table with binary search (#99). Regional indicators and text-presentation symbols stay one column; sequences (flags, ZWJ) are not joined.

**UI:** Force push is `<space>Rf`, remote branch delete `<space>RD` (#457), not `<space>Pd`: the key engine always waits for a longer chord, so a binding that is complete and a prefix never fires. Force is only a lease behind a Confirm.

**UI:** Credentials (#45): remote calls stay in the background with prompts off; on an auth failure a Confirm offers the same command with the terminal handed to git (TUI suspends like `$EDITOR`), not an inline pty. Why: ssh prompts on /dev/tty, so a pty needs a terminal emulator in the TUI. Detail: `git-layer.md`.

**Process:** Release packaging (#48) lives in `ci.yml`, tag runs only: each leg archives its AOT binary with `scripts/package.sh` (tar.gz, zip on Windows, plus SHA-256) and a `release` job attaches them to a draft release. Linux x64 and Windows x64 only; macOS and linux-arm64 follow with #455. Why: no extra workflow or build, so no extra minutes; draft so the owner publishes.

**UI:** Key config (#46): `config.json` has a `keys` list of entries (mode, view, key, action; `none` unbinds) applied over the defaults; each entry is validated alone and bad ones are skipped with a startup warning, so config never blocks startup. An entry that would make a key both complete and a chord prefix is refused (the engine always waits for a longer chord, #457). Detail in `ux.md`.

**Performance:** Cold-tab eviction (#199): only the 5 most recently used tabs keep their graph; older idle tabs reload on activation (view state stays in the workspace, search and diff position do not); a tab with a running operation is never evicted. Why 5: recent tabs stay instant, RSS stays bounded. Soft row limit deferred to #515 with numbers.

**UI:** Theme setting (#47): `theme` in `config.json` is `auto` (default, follows the detected terminal background), `dark` or `light`; it only forces which side of the existing Catppuccin Mocha/Latte and 16-colour tables is used. Unknown values warn and mean `auto`. `auto` still uses `COLORFGBG` only; the OSC 11 query is #527. Named themes stay in #61.

## 2026-10-19

**Architecture:** Config writer (#522): `ConfigWriter` (Core) sets one key through `ConfigTextEditor`, a pure minimal text edit on top of `ConfigKeyLocator.Locate` (last duplicate wins). Writes go through `AtomicFileWriter`; a file that does not parse is never written; a changed file (content hash) is reported as stale. Rules in `ux.md`, "Settings screen".

**Testing:** Startup smoke test (#532): `TuiApplication.Run` runs headless on the `ansi` driver in `dotnet test` (public `DriverName` and `ExitAfterFirstIteration`, no InternalsVisibleTo). Why: two startup crashes passed green unit tests. Details: `testing.md`.

**Performance:** No throttle for the refresh-triggered `body:` re-run (#509): `log --grep` takes ~0.4-0.8 s on 100k commits, a restart cancels the earlier run and runs off the UI thread. Numbers: `performance.md`.

**UI:** A zero-width-joiner emoji sequence measures as one wide cell, as Terminal.Gui does for the sequences in `TerminalGuiWidthComparisonTests` (#547): `WidthCounter` joins an emoji to an emoji in `DisplayWidth.Of(string)`, the per-character wrap and fit loops and the title cells. Supersedes the "ZWJ sequences still differ" note in the #503 entry.

**Performance:** Soft row limit (#515, finishes #199 step 4): a tab loads its newest 100,000 commits and the rest on demand (`G`, search reaching the end, jumps). Measured on 1M commits: ~76 MB instead of ~390 MB until the end is asked for. Supersedes the "deferred to #515" part of the #199 entry. Details: `performance.md`.

**UI:** Bare-key exception for modal lists (owner, #549): the settings screen's `x` `a` `d` `J` `K` `+` `-` (#523) and the rebase editor's `p` `r` `s` `f` `d` `J` `K` (#458) stay bare, because a modal list is not a buffer and no vim normal-mode command applies there. Supersedes the #335 rule for these two views only; every other view keeps the rule.

**Process:** User guide (#50, `docs/user-guide.md`) holds a hand-written subset of the keymap and points to `docs/ux.md` for the full table, instead of generating a key reference; a rebinding of a listed key updates both.

## 2026-10-23

**UI:** Themes (#61) are JSON files (format and 16-colour rule: `docs/ux.md`, "Theme files"), built-ins embedded in the binary. Published values are nudged where they fail contrast (`docs/ux.md`).
**Git layer:** Interactive rebase keeps merge commits (#461; supersedes "interactive rebase refuses merges, `--rebase-merges` post-MVP"): git prepares the `--rebase-merges` todo, read through a sequence editor that prints it and fails; label, reset and merge lines are kept and only reordered. Why: the todo is git's to get right; cost is one aborted `rebase` start per read.

**Git layer:** Refresh polls by default (#543; supersedes the ignore-aware watcher of #83/#504 as the default): the active tab reads a fingerprint every 2 s and the status every 5 s, with back-off on slow repositories; file watching is opt-in (`watchFiles`). Why: each `FileSystemWatcher` takes a scarce inotify instance and polling is cheap. Detail: `git-layer.md`.
**UI:** File content follows the tree cursor (#635; supersedes "opened with `Enter`, closes when the commit or tab changes" in the #511 entry): beside the tree the pane is always there with a placeholder, a commit change shows the placeholder until the new tree loads, `Esc` returns focus and keeps the content; reads start 40 ms after the cursor rests so a held key does not spawn one per row.

## 2026-10-24

**UI:** Conflict editor (#689) is in the MVP, with per-hunk picks only (supersedes "post-MVP"). Hunks come from the markers in the working-tree file, not from `show :2:`/`:3:`, so hand edits are kept. Detail: `ux.md` workflow 4.
**Testing:** Windows screenshots use `scripts/screenshot.ps1` with resvg (`winget install linebender.resvg`, a single exe) instead of rsvg-convert (no native Windows build). Why: smallest dependency that renders the existing AnsiToSvg output with the same options; `tools/AnsiToSvg` gained `--in`/`--out` file options because redirected Windows stdio is not UTF-8.

## 2026-10-28

**UI:** File lists scroll the diff beside them with `D`/`U` (half page) and `J`/`K` (line) (#755, owner): bare `D`/`U` break the vim-clash rule on purpose, so `Ctrl-d`/`Ctrl-u` keep paging the focused list.

**UI:** Graph lane order (#757, owner): the branch with the newest tip is leftmost, the next newest to its right, with no exception for the checked-out branch (supersedes the lane 0 rule of #308). Why: the most compact graph; HEAD keeps its checked-out mark and label. The HEAD reads (`ReadHeadLayoutAsync`, the above-HEAD walk) are gone, one git call less per graph load.

## 2026-10-29

**Issue links** (#213, reopened by the owner; supersedes the source of the earlier #213 entry): the `[issuetracker "name"]` sections are read from the effective git config (repository, global, system) as well as from `.issuetracker`; a section of the same name in the file wins. Why: the owner's Jira section was not detected and it belongs in the effective git config; the file as quoted in the issue already parsed. Cost: one more `git config --list -z` per load.

**UI:** Graph colours (#761, owner): one colour per branch name (remote prefix ignored), a hash of the name moved to a free slot. Why: colours that follow the name, not the position; local and remote of one branch match. Detail: `git-layer.md`.

**UI:** Graph lanes (#759, owner): a branch keeps one lane and colour from tip to fork and joins at the fork commit; names on a line are labels; where lanes meet the leftmost (the newest tip's) goes on to the bottom and the others, main included, bend into it. Why: the owner's reference image and review of #793. Detail: `ux.md`, `git-layer.md`.

**UI:** Bare `h`/`j`/`k`/`l` stay inside a pane, `Ctrl-h`/`Ctrl-j`/`Ctrl-k`/`Ctrl-l` move between panes everywhere (#834, owner, agreed in #748; supersedes the `h`/`l` navigation exception of #338 and the `l`/`h` focus moves of #198, finishes the commit-box part of #818). Bare `h`/`l` keep their within-pane meanings (fold and unfold a tree, collapse and expand the sidebar, cursor in the message box); `Enter` goes into a pane and `Esc` back. Modal screens that replace the panes (reflog, rebase todo, conflict editor, settings, help) keep `h` as close or back, since they are not panes. Detail: `ux.md`, "Focus model and key style".

## 2026-10-30

**UI:** Conflict editor redesign (#742, owner; supersedes the one-hunk-at-a-time editor, the `B` base toggle and the side-scrolling keys), modelled on KDiff3: full screen, the whole file in base, ours and theirs side by side with aligned rows and the whole result below as a real text editor. The cursor moves like the working-tree diff and `<space>a` takes the pane's version (or the selected lines); `o` `t` `b` `B` `O` `T` stay as shortcuts. Why: the owner's request; a hunk with two lines of context could not show where a conflict sits or let the user mix lines. Full text: `history/decisions.md`.
**UI:** Typing in the result and picks (#742): each conflict is a tracked region of the result; a change inside it makes it `edited`, a later pick or reset on that conflict replaces its region wholesale (one `u` restores the typed text), picks elsewhere never touch it. An edited conflict is resolved once none of its lines is a conflict marker. The result keeps the file's dominant line ending and a missing final newline; a mixed file warns when it opens. Why: edits are lost only where the user picks again on the very conflict they edited. Full text: `history/decisions.md`.
**UI:** Conflict editor keymap views (#742): `ConflictEditor` (all panes), `ConflictSide` (the three versions) and `ConflictResult` (the result editor, reusing the message box's `working-tree.message-*` actions, retitled "Message box and conflict result"). `n`/`N` and `r` are bound bare in the result pane on purpose: the editor has no search or replace-character command. Narrow terminals show two (from 66 columns) or one version pane and `Tab` switches. Not in this change: clicking a pane row (#861; the wheel and the chips cover the mouse) and horizontal scrolling of long lines in the version panes (#862; they are cut with an ellipsis).
**UI:** Conflict editor interaction (#742, owner feedback; supersedes parts of the keymap entry above): one focus concept, the state of a conflict sits on the conflict itself (margin marks and the position strip), `<space>u` untakes as `<space>a` takes (replaces `r`), a click moves cursor and focus and a double-click on a version row takes that version, `e` is renamed "edit in result". Why: owner feedback after trying it. Full text: `history/decisions.md`.
**UI:** Branch chips are coloured per branch, not per lane (#849, owner; supersedes the "label takes its lane's colour" rule of #759/#760 for tips in the middle of another branch's lane). Different branches get different colours even when stacked on one lane (`test` on `main`); only a local branch and its remote-tracking branches of the same short name share one. Lane line and node keep the lane colour. Why: the owner read same-coloured chips as related branches. Detail: `ux.md`, `git-layer.md`.

**UI:** Keymap rework design (#833, built by #839 and #840): one noun per `<space>` group (`b` branch, `t` tag, `w` worktree, `k` stash, `r` remote, `o` repositories and tabs, `g` operation in progress, `e` external tools, `v` view options), no unrelated lowercase/uppercase pairs, aliases on one row, Everyday/Advanced/Advanced+ level per action (hidden, never disabled), fast toggle `<space>*`. Resolves #834 and #742 (`conflict.open` moves to `<space>gr`). Tags and worktrees keep their own groups (deviation from the issue wording). Detail and tables: `ux.md`, "Keymap rework"; full text: `history/decisions.md`.

**Docs:** `docs/ux.md` is split into flat files (#860, owner): `ux.md` (index, principles, workspace, modes, focus), `ux-workflows.md`, `ux-keymap.md`, `ux-mouse.md`, `ux-settings.md`, `ux-look.md` (look, colours, config file); no subfolder. Why: the single file was over 2000 lines; the tests read the keymap, mouse and settings tables from their own files.

**Docs:** Closed decisions are archived (#865, owner-reviewed audit): an entry that is superseded, closed or purely historical moves word for word, under its dated heading and in order, from `decisions.md` to `history/decisions.md` (flat file, no subfolder); a superseding chain keeps the latest entry live and archives the older ones only when the live entry states the outcome. Why: the log passed 480 lines and agents read it before asking the owner anything.

**Keymap:** The default key bindings live in an embedded data file, `src/Gitunia.Core/Keymap/keymap.default.json` (#857, owner), read by `DefaultKeymap` with a hand-written `Utf8JsonReader` (no reflection, AOT-safe). One row per action, view and mode set: `{action, view, modes, keys}`, main key first; other properties (level, label, group, help cluster) are skipped by the reader and added by the consumers (#838, #839). Why: the key layout change of #840 is written once, in the data file. Parity with the former C# tables was checked binding for binding. `ViewParents` stays in code. Full text: `history/decisions.md`.

**UI:** Conflict editor keys beyond the #847 table (#840, owner): take-both is `m` (was `B`) and re-create is `Ctrl-x` (was `R`); `b` stays take-base. Why: the Shift-letter pairs were easy to hit by mistake and `R` is destructive. Existing `keys` entries are unaffected (they bind action ids).

## 2026-10-31

**Process:** Release tags only package (#899): the `v*` legs skip the build and test steps (the AOT publish still builds with warnings as errors), and the `release` job fails unless a successful `workflow_dispatch` run of `ci.yml` with both legs green exists for the tagged commit. Before tagging, run `gh workflow run ci.yml` and wait for green. Why: Native AOT cannot cross-compile, so the legs stay separate, but repeating the slow Windows suite on every tag buys nothing.

## 2026-11-01

**Process:** The project keeps the name "Gitunia" (#896, owner). Why: the collision risk is small and a rename stays cheap before the first release. Re-check name availability and the package registries right before the repository goes public; `gitkeel` is the fallback.

**UI:** Fetch, pull and push sit on `<space>f`, `<space>p`, `<space>P` (#918, owner); `<space>rf/rl/rp` stay as aliases and jump-to-ref moves to `<space>J`. Why: the most common remote actions deserve two strokes; no bare keys, no new picker key (`Ctrl-t` is named in the `<space>o` entry, hints and empty screen instead). Supersedes the `<space>f` jump and the "`<space>P` is push no more" notes of #840.
**Process:** Supersedes the reasoning of the 2026-11-01 name entry (#919, owner): the third-party description is no longer relied on; the decision stands, the name "Gitunia" is kept and `gitkeel` stays the fallback. Check the package registries right before the repository goes public.

**Process:** The release guard (#921, owner) starts the full CI run itself: it reuses a green `workflow_dispatch` run for the tagged commit, else awaits an active one or starts `ci.yml` (platform all) on the tag and watches it; only a red run fails the release. Supersedes the "run `gh workflow run ci.yml` before tagging" step of the #899 entry. Why: the first tag failed at the guard; tests still run once per release.

**UI:** The main loop runs 100 iterations per second while the user works and 50 after 2 s without input (#909). Why: Terminal.Gui wakes three threads per iteration even when idle (idle CPU ~2.4% at 100, ~1.5% at 50) and the first key after a pause costs about 9 ms more; the full rate stays for key latency. Numbers: `docs/performance.md`, "Idle CPU".

**UI:** The idle main-loop rate is 5 iterations per second, down from 50 (#1209, owner: stopgap). Why: Terminal.Gui writes cursor home + hide every iteration (47/s at 50/s, 51 per 10 s at 5/s); the first key after 2 s idle costs about +70 ms median (+90 ms worst) and background results shown on an idle screen can wait up to ~200 ms. Supersedes the 50/s part of the #909 entry; the active rate stays 100/s. The real fix is upstream (#1218). Numbers: `docs/internal/performance.md`, "Idle output". Superseded (#1218): Linux and macOS idle at 25/s.

**Process:** The release guard is replaced by a `check` job (#937, owner): on a `v*` tag it only looks for a green full run for the tagged commit. Green: the legs only package; not green or lookup error: the same tag run builds and tests first. It never starts or awaits a run. Supersedes the #921 entry. Why: `gh run watch` billed runner minutes while waiting.

**Process:** Linux packages (#942): `.deb`, `.rpm` and the Arch `.pkg.tar.zst` (#966) are built by nfpm (`scripts/package-linux.sh`, `scripts/nfpm.yaml`) in the Linux leg on tags, nfpm installed with `go install` at a pinned version. nfpm 2.43 only expands `${BINARY}` in `contents.src` with `expand: true` (without it every format fails with "glob failed"). Why: one config for all formats, no distro tooling or container on the runner; building from source avoids trusting an unverified download.

**Process:** macOS CI leg and release binary (#455): `macos-arm64` runs on `v*` tags and on `platform=macos` dispatch only, never in `all`; it always builds and tests (OS-sensitive tests), the `check` lookup stays Linux and Windows. The release does not wait for a green macOS leg: a macOS failure cannot block the Linux and Windows assets. The binary is unsigned (browser downloads need `xattr -d com.apple.quarantine`). Why: macOS minutes cost 10x; arm64 only because `macos-latest` is Apple silicon and AOT cannot cross-compile (osx-x64 not shipped).

**Docs:** Docs are split by audience (#902, owner): `docs/` for readers, `docs/internal/` for maintainer and agent notes.
**Process:** Issue #919 was deleted at the owner's request before the repository goes public (#902, owner). References to it in earlier entries are intentionally left as they are and no longer resolve.

**Code:** Collaborators are objects, not callbacks (owner, grand code review): no `Func<>`/`Action<>` constructor parameters or settable delegate properties for dependencies, no late-filled `null!` fields, at most five constructor parameters; delegates only for decorators (rules in `.claude/rules/csharp-style.md`, "Dependencies, not callbacks"). Why: classes such as `BranchActions` (10 parameters, 7 delegates) and `PushActions` (13, 9) hide their real dependencies, wire in an order only comments enforce and are hard to read; the project is not released, so the migration (#965) is done now.

**Architecture:** Effects as data (owner, grand code review, 2026-11-01; M7, #990). One root `AppState` (Workspace plus interaction state plus running operations); sealed command and effect records per feature in `Core/<Feature>/`; one effect handler per effect type in a new `Gitunia.App` project (type switch, per-tab cancellation, failures as result commands); `Gitunia.Tui` keeps views and input translation. Big data stays in stores outside the immutable state, referenced by id and version, so the key path never copies it. Migration is strangler, one complete feature per PR. Why: `TuiApplication` (2300+ lines, 43 `null!`) and delegate-wired controllers cannot be tested without a terminal and conflict on every change. Spec and worked example: `architecture.md`, "Effects as data". Extends the **Code** entry on collaborators (#965).

**Architecture:** Prompts are one model in `ShellState.Prompt` (#971). A request while a prompt is open is ignored (a late result such as the remotes of a tag push must not replace what the user types); a prompt with an owner tab closes when that tab is closed or another becomes active (before, only the tag prompts did; the tab rename prompt kept renaming the tab it started in). The caret is always at the end of the text, as the editor always edited there. The legacy `FilterPicker<T>` pickers and `IPromptHandler` are gone (#1008), so the guard sees every picker prompt; quick jump, search and ref-jump are separate sessions the guard does not see.

**Architecture:** The shell is composed in stages and cycles are cut with shared state objects (#988). `TuiApplication` only runs `ShellComposition`; the runner and the shell effects need each other, so the open tabs' sessions live in a `TabSessionRegistry` both read, and a refresh that a handler or the shell asks for goes through the new `TabRefreshRequested` command and `RefreshTabEffect(Announce)` instead of a call on the runner. The overlay cover pushes "an overlay is open" into a `MouseGate` the widgets read, because the widgets are built before the overlays. Considered and rejected: a late-bound shell effects object or `Lazy`/delegate wiring (the rule against late wiring would hold only in the letter).

**Process:** AUR package `gitunia-bin` (#944): template `packaging/aur/PKGBUILD.in`, filled by `packaging/aur/update.sh` (version plus the SHA-256 of the linux-x64 and linux-arm64 `.tar.gz` from their `.sha256` assets; x86_64 and aarch64 via `source_<arch>`), run by its own workflow `.github/workflows/aur.yml` in an Arch container when a non-pre-release is published (`ci.yml` only drafts releases, and a draft triggers nothing). Installs `/usr/bin/gitunia` and the licence; `depends=git`. Owner steps: AUR account, register `gitunia-bin`, repo secret `AUR_SSH_KEY`. Why: publishing is the owner's moment, and `.SRCINFO` needs `makepkg`.
## 2026-11-02

**Git layer:** Blame reads the lines and the blame separately: `cat-file blob` (or the working tree file) for the text, `blame --incremental` for the commits. `--porcelain` prints only when the whole blame is done, so the incremental form is the only one that lets a 50k-line file show its lines at once.

**UI:** Blame opens with `<space>gb` (leader chord, vim-clash rule) and "show commit" reuses the sidebar's commit lookup (`LocateGraphCommitEffect`) instead of a flow of its own, so a commit outside the loaded graph gets the same status message.
**Process:** The landing page (#900) lives in its own repository, `Gitunia/gitunia.github.io` (owner, 2026-11-02): static `index.html` plus copies of `docs/assets` and `docs/media/demo.gif`, served at the organisation site root, no build step and no workflow in this repository. Why: an organisation `<name>.github.io` repository serves from `/` without Pages settings, and `docs/` stays the reader docs. The main repository stays under the user account for now. The Features list on the page is a copy of the README one; update both.

## 2026-11-03

**UI:** Message box selection keys (#1165): copy is `Alt-w`, cut `Ctrl-x`, redo `Ctrl-y` with `Ctrl-z` undo in Insert mode (`Ctrl-r` redo in Normal mode, as in vim), paste is the terminal's bracketed paste only. Why: `Ctrl-c` is quit, `Ctrl-v` is not delivered as paste by most terminals, and OSC 52 cannot read the clipboard. A drag in the box selects text and never starts a Visual range; the wheel moves the cursor 3 lines (no pure scroll, as in the lists).

**Process:** winget (#943): PackageIdentifier `Gitunia.Gitunia` (permanent once merged), PackageName `Gitunia`, moniker `gitunia`, MIT, no code signing. Portable installer on the bare `.exe` from #941; the alias comes from `Commands` (installer part superseded by #1156, below). The update runs from its own workflow `winget.yml` (trigger `release: published`, which ci.yml does not listen to) with wingetcreate and the secret `WINGET_TOKEN`; the first submission is a manual owner PR. Why: ci.yml tag jobs stay untouched and drafts never trigger a submission.

**UI:** Changes view diff mouse (#1177, owner): a double-click selects the word under the pointer instead of staging the change group, as in the history diff; no triple-click there. Why: staging on a double-click in the text was confusing; drag and double-click select text everywhere, staging is `<space>a` / `<space>u`, the chips or the file list. Supersedes the staging double-click of the diff rows in the mouse table.

**UI:** Checked-out branch marker (#1184, owner): `◉⎇ main`, the `◉` (U+25C9) directly in front of `⎇` with no space, instead of `◆ ⎇ `. Why: picked by the owner from a glyph sheet in Windows Terminal; one cell, no gap, nicer than the diamond. Supersedes the diamond of #198 (history/ux.md). Other local branches (`⎇ `) and the ASCII set are unchanged. Changed 2026-11-04 (owner): the marker is `◉ main` (no `⎇` after the `◉`).

## 2026-11-04

**UI:** Copy on select and Ctrl-c (#1188, owner): releasing a mouse selection copies it (setting `copyOnSelect`, on by default), and while a selection is active the first `Ctrl-c` copies it and a second within 2 s quits; with no selection `Ctrl-c` quits at once. Why: Gitunia draws its own selection (mouse reporting), so the terminal's copy never applies, and `Ctrl-c` right after selecting is a reflex that must not quit. Supersedes "Ctrl-c force-quits from any mode" of #856 for that one case.
**Process:** winget installs the release zip, not a bare exe (#1156). Tested on Windows with a local manifest: `InstallerType: zip`, `NestedInstallerType: portable`, `PortableCommandAlias: gitunia` validates, installs, resolves `gitunia` in a new shell and uninstalls cleanly (`winget uninstall --manifest <dir>` for a local manifest). Why: one Windows file per release instead of two. Supersedes the bare `.exe` of #941 and the portable manifest of #943.
**UI:** Undo hints in plain words (#1194, owner): confirm dialogs and the status line name the short hash and say in one line whether and how an action can be undone (dialogs superseded by #1480: no restore or undo note there); the exact restore command and the full hash are the `Detail` of the status message, shown under its entry in the message history (`<space>m`). Supersedes the "show the undo command in the dialog" wording of the older workflow notes; an undo is still never claimed unless it exists.
**Process:** NU1903 for ILCompiler 10.0.12 is suppressed per advisory (#1213). `Directory.Build.props` has `NuGetAuditSuppress` for GHSA-p3jp-9v83-76w9 only; auditing stays on for everything else. Why: the SDK implies that ILCompiler version, 10.0.14 exists but an explicit `PackageReference` to it breaks the AOT publish (`PrivateSdkAssemblies` error, "delete explicit reference"), and ILCompiler is a build-time tool, not part of the shipped binary. Remove the suppression when the pinned SDK in `global.json` implies a fixed ILCompiler. Superseded 2026-12-13 (#1215): the pinned SDK now implies ILCompiler 10.0.15, the suppression is removed.

**Process:** CI runs automatically again (owner, 2026-11-07, go-public). `ci.yml` triggers on `pull_request` (not drafts), pushes to `main`, `v*` tags and dispatch; Linux and Windows legs run on all of them, macOS only on tags and `platform=macos` dispatch. Supersedes the manual-only decision of 2026-10-18. Why: minutes are free on a public repository.

**Process:** linux-arm64 and win-arm64 release binaries (#1247, owner request). Two CI legs on native runners (`ubuntu-24.04-arm`, `windows-11-arm`, free for public repositories) because AOT cannot cross-compile. Like macOS they run on `v*` tags and `platform=arm64` dispatch only, never in `all`, and always build and test; the `check` lookup stays x64 and a red arm64 leg does not block the x64 release assets. Packages: `.deb`/`.rpm`/Arch for arm64 from `scripts/package-linux.sh <dir> <version> <out> arm64`. Not shipped: osx-x64 (see #455), 32-bit. The winget arm64 installer entry is left out for now: winget on Windows arm64 runs the x64 build under emulation. The draft release waits for every leg but needs only the x64 ones, so check the asset list for arm64 files before publishing; the packaging steps run on tags only, so a `platform=arm64` dispatch before tagging covers build and publish, not packaging.

**Process:** One-line install scripts (#1248; Linux default superseded by #1473, owner request): `scripts/install.sh` (POSIX sh, no jq) and `scripts/install.ps1`, served from `raw.githubusercontent.com` on `main` (a landing page short URL can come later). They read the GitHub API's latest release, pick the asset by name suffix (the package version `0.6.0` and the tag `v0.6` differ, so names are never built), verify the `.sha256`, skip when `gitunia --version` already equals the latest tag, and so double as the updater. Linux uses pacman/apt/dnf when root or sudo is available, else the archive in `~/.local/bin`; a fitting package that fails to install is an error, not a silent fallback. Each script is one function called on the last line, so a cut-off download runs nothing. Tests run against a fake release on disk (`GITUNIA_RELEASE_URL` accepts a file URL or path), never the network, so CI does not depend on GitHub. Not covered: the package paths (need root) and macOS (no osx-arm64 asset in the releases so far; the script says so).

**Process:** No macOS code signing or notarisation, ever (owner, 2026-11-08): no paid Apple developer account. The osx-arm64 binary stays unsigned; docs carry the `xattr -d com.apple.quarantine` line, and Homebrew (shared tap, #945) is the supported macOS route. #952 closed as not planned. Why: cost.

**Process:** macOS CI leg moved from `macos-14` to `macos-15` (#1273). `macos-14` (and `macos-14-large`) stopped being offered ("The configuration 'macos-14-arm64-us-default' is not supported"), which cancelled the leg on the v0.6 and v0.7 tag runs, so no osx-arm64 archive shipped. A label probe on 2026-11-08 showed `macos-15`, `macos-26`, `macos-latest` and `macos-15-intel` work for this public repository (no billing error); a dispatch of the leg on `macos-15` was green. Pinned to `macos-15` (Apple silicon, explicit) rather than `macos-latest`, which moves with new images. Revisit when GitHub retires `macos-15`.

**Process:** winget submission waits for the previous PR (#1275). `winget.yml` first lists open microsoft/winget-pkgs PRs by the repository owner titled `Gitunia.Gitunia ...` (read-only, `github.token`; filter in `scripts/winget-open-pr.sh`, test `scripts/test-winget-open-pr.sh`). If one is open it ends green with a notice naming it and submits nothing; a manual `workflow_dispatch` with `tag` and `force=true` submits anyway. Why: release 0.7 opened a second New-Package PR while the 0.6 one (microsoft/winget-pkgs#474463) was still waiting for a moderator. If the lookup itself fails the job goes red and submits nothing (fail closed). A manual run skips the prerelease check. Consequence: a skipped release is not retried, so dispatch it by hand once the earlier PR is merged or closed. Agents never dispatch this workflow and never write to winget-pkgs or any repo other than this one; read-only `gh` queries there are fine.

**Process:** AUR workflow green without secret; two-part release versions (#1279, #1278). Without `AUR_SSH_KEY` `aur.yml` ends green with a notice (the AUR account is in Backlog, #1261), like `homebrew.yml`; a set secret with a failing push still fails. Release tags and archives are two-part (`v0.8`, `gitunia-0.8-*`), so `homebrew-formula.sh` and `packaging/aur/update.sh` accept `x.y` and `x.y.z`. Why: every release showed red runs for steps that cannot work yet.

**Process:** Landing page changes are always pushed (owner, 2026-11-09). The landing page repository (`gitunia.github.io`) is pushed in the same task as the change, without asking; this is an exception to the "never push without confirmation" rule in `CLAUDE.md`, which still applies to this repository.

## 2026-11-10

**UX:** Continue of a cherry-pick or revert whose staged resolution equals HEAD drops the commit (`--skip`) with a status line instead of failing with git's "now empty" (#1284). Why: the owner saw "nothing happens" (the reason was cut off in the status bar); a rebase already drops such commits, and dropping loses nothing because HEAD already has the change. `--allow-empty` was the alternative.

**Process:** Self-update (#1291; package advice superseded by #1473, owner approved the scope 2026-11-10; an addition to the README Features list). `gitunia update` runs outside the TUI (no state or reducer: a command-line path like `--version`), in `Gitunia.App/Updates/` with the OS parts in `Gitunia.Platform/Updates/`. The install route comes from a marker file `gitunia.install-source` beside the binary (written by `install.sh` and `install.ps1`), falling back to the binary's path (the script's default folders, a package manager's prefix) and `/etc/os-release`; only a script install is replaced, package-managed ones (Homebrew, winget, deb, rpm, pacman) get their command printed, so root-owned files are never touched. The release's per-asset `.sha256` files are the checksums (there is no `SHA256SUMS`). Windows swaps the running exe the rename-aside way and removes `.old` at the next start; no PowerShell. Exit codes: 0 up to date or done, 1 failed, 10 `--check` found a newer release (a plain non-zero for "newer exists" could not be told from a failure). Decided for the in-app hint (separate issue): on by default, at most once a day, a setting and the `GITUNIA_NO_UPDATE_CHECK` environment variable turn it off, and nothing is sent but the `User-Agent` (it makes GitHub a second outbound host after the git remotes). Why on by default: a hint nobody sees does not help the user who never reads release pages; the cost is one small request a day that is trivially disabled.

**UX:** Conflict editor text editing (#1285; clipboard model superseded by the #1593 entry): the result pane gets the commit box's clipboard model instead of a platform clipboard reader. Copy (`yy` line, Visual `y` in a version pane, `Alt-w` selection) writes OSC 52 and also fills an editor-local register that `p`/`P` put back; terminal paste inserts at the cursor (Normal or Insert mode); `Ctrl-x` cuts while typing; a mouse drag in the result selects text. Why: the owner could not copy or paste; OSC 52 cannot be read back (Clipboard #52), and reading the OS clipboard would need a platform branch per OS (`wl-paste`, `xclip`, `pbpaste`, PowerShell) that fails over ssh, so paste stays the terminal's own paste. Scope kept inside README (no new feature, only editing keys of an existing editor). Registers shared with the other editors and `Ctrl-v` were not done.

**UX:** In-app update hint (#1292, defaults from the #1291 entry above). The state keeps only `UpdateHintState` (whether a check is allowed, the notice); the setting and the environment variable arrive in the `UpdateCheckRequested` command, so the reducer stays pure and a result that lands after the setting was turned off is dropped. A failed request counts as the day's attempt (the earlier answer stays), so an offline or firewalled machine is not retried on every start. The bar names `gitunia update` for every route except Homebrew and winget (their own command): the Linux package routes' commands are a long curl line that `gitunia update` prints in full. Why: the status bar is one line.

**Process:** Release packaging moves out of `ci.yml` into `release.yml` (#1295, owner). The `v*` tag push stays the trigger; `ci.yml` no longer runs on tags (PRs, `main` and dispatch are unchanged, and it keeps the macOS and arm64 legs for dispatch). The `check` job now reuses a green full `ci.yml` dispatch run for the tagged commit (#899, #937) or else dispatches `ci.yml` and waits for it, so the x64 legs only publish and pack; macOS and the arm64 legs still always build and test and never block the draft release (#455, #1247). A `workflow_dispatch` dry run (`tag`, `dry_run=true`) builds and packs without a release or tag. Supersedes the "never starts or awaits a run" part of the #937 entry and the "`v*` tags" trigger and tag-run macOS/arm64 parts of the #455, #1247 and 2026-11-07 entries. Why: the owner wants a testable release path and no guarantee-by-convention (a tag on an untested commit now gets tested); a waiting job costs minutes only on a tag without a prior green run, and minutes are free on a public repository. Full flow: `architecture.md`, "Releases".
**Process:** Downstream package workflows (#1297) share one convention: pre-releases never run, a missing token is a green notice, a run that does nothing writes a job summary line. Only `winget.yml` has a switch, the repository variable `WINGET_SUBMIT` (must be `true` for a published release to submit; manual runs ignore it), because its first package is not accepted yet; remove it when it is. Homebrew and AUR have no switch. Why: an unaccepted package must not pile up PRs in winget-pkgs by itself. The release-run overview of skipped downstream steps waits for the release jobs to move into `release.yml` (#1295). Done in #1300: the `release` job's step summary predicts winget, Homebrew and AUR before publishing (it reuses `winget-gate.sh`; the pre-release flag is the owner's choice at publish time, so it is stated as a condition).

**Testing:** `ci.yml` keeps test evidence on failure only (#1298): trx and blame output uploaded as `test-results-<leg>` by an `if: failure()` step, no hang dump (size; sequence file and `RunningTests` suffice), so success runs cost nothing extra. Why: the #1290 Windows failure log was lost on rerun.
**Testing:** `release.yml` test legs use the same failure-only trx and blame upload as `ci.yml`, artifact `test-results-<rid>` (#1303), verified on linux-arm64 by a dry run with a temporary failing step (removed); the other legs ran green with the new flags.

**Architecture:** Two Gitunia processes: a lock file, not a merge (#1314). The first instance to load holds `session.lock` in the state directory; a second one warns "Session owned by another Gitunia" and saves nothing. Why: a merge of recents and pins still loses tab changes and needs a conflict policy; detail in `docs/architecture.md`, "Persistence".

**UI:** Windows console polish (#1320). OSC 52 is marked unsupported only on the classic console (Windows, no `WT_SESSION`) when `TERM` and `TERM_PROGRAM` are also unset, since conhost sets neither while mintty, WezTerm and VS Code set one and handle OSC 52. Non-interactive output on Windows uses the ASCII glyph set instead of changing `Console.OutputEncoding`. Stderr error text is UTF-8, falling back to the OEM code page when invalid, with CRLF turned into LF (lone CR progress redraws stay); streamed segments stay UTF-8.

## 2026-11-12

**Git layer:** Background remote calls also set `GCM_INTERACTIVE=never` (#1313, owner chose it over pausing the idle timeout or documenting the wait). Measured on Windows 11, Git 2.53, GCM 2.7: with an HTTPS remote that needs a sign-in, GCM ignores `GIT_TERMINAL_PROMPT=0`, opens its window after about 2 s without focus (behind the terminal) and git prints nothing, so the call waited for the 2-minute idle timeout; with the variable it fails in 0.6 s with `terminal prompts disabled`, an auth failure that offers the terminal retry, where GCM signs in as usual (the retry sets nothing). Adds a fourth variable to the git-layer environment rule. An unquoted `core.sshCommand` path with spaces is not handled: git's shell splits it and the call fails at once, so there is no prompt to prevent.

**UI:** The idle main-loop rate is 8/s on Windows, 5/s elsewhere (#1379). Measured on Windows 11 (AOT, psmux, 5000-commit repository): the first key after 2 s idle paid +116-123 ms at 5/s against the +100 ms budget, +43 ms at 8/s and +25 ms at 10/s, with idle CPU under 1% at every rate. 8/s has the lower p95 (120 against 171 ms at 10/s); Linux keeps 5/s (+71 ms, and the floor for idle writes). Waking the loop on input instead still needs a Terminal.Gui change (#1209). Superseded (#1218): Linux and macOS idle at 25/s.

## 2026-11-14

**Git layer:** The post-exit read cut waits up to 2 s while the thread pool has queued work (#1340), in `DrainingReader`. Why: on Windows a redirected pipe is a synchronous `FileStream`, whose `ReadAsync` hops to the pool and checks its token before `ReadFile` (dotnet/runtime `AsyncOverSyncWithIoCancellation`), so a cut that beats a read still queued loses output git wrote before exiting (windows-x64 flake, empty stdout). Keyed on the global `PendingWorkItemCount` (zero means the read was taken by a worker) plus a 10 ms settle; probabilistic by nature. Rejected: a test-only fix (the bug is real under load), dropping the token on reads (a held pipe could then never be cut), a probe work item (its queue position says nothing about the read).

## 2026-11-17

**UI:** Remote glyph on capped branch labels (owner): the Nerd Font cloud (U+EBAA) stays and keeps one space before the right cap (`◉ main  `). Why: terminals such as Ghostty, kitty and WezTerm draw a Private Use Area icon or a fallback-font glyph over the next cell and clip it when that cell is not blank. Tried and dropped: `⇅` (JetBrains Mono lacks it, so it came from a fallback font and clipped too) and `↕` (fits, but the owner found it uglier than the cloud with a space). Labels without a remote stay tight against their caps.

**UI:** One wording and value format (#1444, defaults of `ui-consistency.md` decisions 1 and 6 taken, not overridden): texts through `UiTexts` and `HintVerb`, values through `ValueFormat`. File history lists `yyyy-MM-dd HH:mm` (git `--date=format:`), the reflog asks git for Unix seconds and the app words the age. The compact path row keeps its trailing `<- old` while every other rename text reads `old -> new`: that row already shows the new path, so only the old one is added. Why: one place per text, and no clock or relative wording in the git layer.

**UI:** Hints declared once, clickable, one wheel rule (#1448, default of `ui-consistency.md` decision 4 taken, not overridden): `HintSet` (Core) holds the keys as declared text next to the action of each key alternative, and a test binds every one in the keymap, instead of deriving key text at draw time; the `ActionRow` rows take their keys from the keymap by action, so a rebinding follows there. A click on a hint runs its action through the same route as the key (not a mouse-map row per hint); the key of one alternative of `j/k` runs its own action, the label the first. The wheel is 3 rows in panes and long lists (and the message box, which lost its own constant) and 1 in popups; both steps are data of `DefaultMouseMap`.

**Process:** Install script defaults to the archive (#1473, owner decision 2026-11-20; supersedes the "Linux uses pacman/apt/dnf when root or sudo is available" default of #1248, and the package-route advice of #1291). `install.sh` puts the archive's binary in `~/.local/bin` unless `GITUNIA_METHOD=package`, so `gitunia update` can always replace a script install; the updater still never runs sudo and still only prints a command for package-managed copies (now the script with `GITUNIA_METHOD=package`, plus how to remove the package and switch). A package or other copy already on the PATH is not touched: the script installs the archive and says which other copy exists and how to remove it (chosen over silently keeping the package updated, which would leave the updater permanently inert). `install.ps1` already installed per user; unchanged. `GITUNIA_METHOD=package` over an existing archive copy is not warned about (the opt-in is deliberate). Why: the default install must be the one that can update itself.

**UI:** No restore or undo notes in confirm dialogs (#1480, owner 2026-11-22; supersedes the dialog part of #1194): the notes ("the message history shows how to bring it back", the reflog line) were confusing, and a Git user knows the way back. Dialogs keep only warnings about what is lost. The status message `Detail` still carries the exact restore command.
## 2026-11-22
**UI:** Local branch glyph `◇` (U+25C7) instead of `⎇` (#1479, owner request): `⎇` (U+2387) is missing from many fonts and rendered small, clipped or misaligned through fallback; `◇` is in the geometric shapes block that common monospace fonts cover, one cell at default width (East Asian ambiguous, like `●` `○` `◉`). No Nerd Font option existed for the local glyph, so none was removed; adding one would be a new setting beyond README (U+E0A0 can follow if asked). Per-terminal screenshots (kitty, alacritty, ghostty, foot, Windows Terminal) need those terminals and are not part of this change. Supersedes the `⎇` of #826 and #1184.

**UI:** The operation banner has a row of its own between the frame and the status bar (#1482, owner, option B of #1457), superseding the choice of drawing it over the frame's bottom edge (`history/decisions.md`, #37); the frame is one row shorter while an operation runs and keeps its border. Why: every pane keeps its bottom border. The row is layout data (`PaneSizing.BannerRows`/`FrameHeight`) and is dropped under 10 rows, where the frame keeps the full height.

## 2026-11-23

**Process:** Releases after a run (#1498, #1500, owner): `release: after-run` in `.claude/workflow.md`; after a run that merged user-visible changes, agents push the next `v*` tag and publish the draft without confirmation (exception in `CLAUDE.md` "Pushing"), fixing forward instead of moving tags. Overrides the "tag only with the owner's say-so" step and "the owner publishes" of the #1295 flow. Why: the owner does not want to ask for each release.

## 2026-11-27

**UI:** Tab switching is `Shift-l` / `Shift-h` (`L` / `H`), not `Alt-l` / `Alt-h` (#1505, owner; supersedes the Alt choice of the same issue). Vim keymaps are not blockers by themselves (Gitunia does not run inside vim); the real constraint is not clashing with multiplexers (tmux, Herdr, ...), and `Alt-h` / `Alt-l` clash with Herdr. `H` / `L` are bound nowhere else (checked in every view), `gt` / `gT` stay as aliases. Exception to the vim-clash rule (#335) for `H` / `L` only; the rule is otherwise unchanged. They are global in Normal mode like `gt`, so they also switch tabs behind a modal view (accepted, same as `gt`).

## 2026-12-13

**Stack:** Terminal.Gui 2.6.0 (#1218): `System.Text.Json` is pinned to 11.0.1 through central transitive pinning because 2.6.0 pulls 11.0.0 (GHSA-jhxf-6qff-p2jg, GHSA-mr7c-36pq-2g89); drop the pin when Terminal.Gui depends on a fixed version.

**UI:** The idle main-loop rate is 25/s on Linux and macOS, 8/s on Windows (#1218; supersedes #1209 and the Linux/macOS part of #1379). Why: Terminal.Gui 2.6.0 skips unchanged cursor writes, so idle output no longer depends on the rate (the reason for 5/s); a higher rate only costs idle CPU (~1% from the 2.5.0 measurement, not repeated on 2.6.0) and buys first-key latency (~+30 ms against +71 ms at 5/s). Not the active 100/s, to keep idle wakeups low. Windows stays at 8/s (the #1379 latency evidence) until measured higher.

## 2026-12-14

**UI:** `h`/`l` scroll text sideways and `0` returns in every view of file contents (diffs, file content, Blame, File history, the conflict editor's version panes), like in Vim; `Esc` is the only back there (#1531, owner; supersedes the "`h` steps back" of #834 for these screens). Views where `h`/`l` mean something else (graph, sidebar, trees, pickers, reflog, rebase todo, settings) keep them; the conflict result keeps `h`/`l` as its text cursor, and Visual selection keeps them as character moves. `zh`/`zl` stay as aliases.

## 2026-12-19

**UI:** `theme = auto` takes the terminal's own colours (#1548, owner; supersedes the Catppuccin default of #216 for `auto` and the OSC 11-only query of #527): a 24-bit table computed from OSC 10, 11 and 4;0..15, asked before the UI starts (the terminal is queried because most terminals do not set `COLORFGBG`; 50 ms timeout; not when not interactive or on Windows; light or dark falls back to `COLORFGBG`, then dark), re-read on a mode 2031 report or focus-in, the 16 named colours unless all 18 answer. Catppuccin stays as the `dark`/`light` values and theme files. No palette indexes and no polling (spike #1547): indexes next to stale 24-bit tints give unreadable rows after a dark-to-light switch. Windows is not asked yet (#1549; superseded 2026-12-19). Detail: `ux-look.md`, "Following the terminal".

**UI:** Under tmux or screen, a theme re-read that leaves both foreground and background unchanged is dropped (#1550). Why: tmux over a terminal without mode 2031 answers the old pair with the new palette, and re-asking it does not help. The old page and text are then painted, not left to the terminal, whose own are already new. A palette-only change is picked up there only by a restart.

## 2026-12-19

**UI:** `theme = auto` draws the terminal's colours as they are by default (only below 2:1 moved); 4.5:1 (the #1548 behaviour) and 7:1 are the `contrast` levels `readable` and `high` (#1556, owner request: "similar dim as the terminal"). Supersedes "every text colour reaches 4.5" for `auto` only.
**UI:** The history shows an `Uncommitted changes` row while the worktree is dirty (#1557, owner; supersedes "not a graph pane or pseudo-row" for the Changes view): a user could not find their changes. It only opens the Changes view; it is no commit, so commit actions on it are refused rather than falling back to HEAD.

**Git layer:** Linux watching reads inotify itself, behind `IDirectoryWatching` (#1572): .NET's `FileSystemWatcher` takes an instance per watcher and never frees it when its directory is deleted, and its API cannot reach the reader thread. The per-tab directory cap follows `max_user_watches`, no longer `max_user_instances`. Supersedes the instance reason in the #543 entry; polling stays the default.

## 2026-12-19

**Process:** Code inspection (JetBrains inspectcode) left the task and review loop for a daily CI run on `main` that files one issue (#1579, owner). Why: the local runs cost agent time on every change; the build analyzers stay the pre-merge gate, so a finding can reach `main` and is fixed afterwards.

**UI:** `theme = auto` asks Windows Terminal for its colours too (#1549, owner; supersedes "Windows is not asked" of #1548): all 18 queries answer there, and a live scheme change not being picked up is accepted. Other Windows terminals stay on the 16 named colours (conhost gives no reliable answer).

**UI:** Blame's switches follow the diff (#1583, owner, supersedes the Alt-w/Alt-m/Alt-c keys and chips of #1117): `<space>vi`/`vm`/`vo` and the `view ▾` dropdown (`<space>vv`); actions a screen offers for its line are key-and-label chips, never a key at one edge and a sentence at the other.

## 2026-12-22

**UI:** Status bar, one row (#1588, owner; supersedes both two-row entries of PR #1590 and PR #1591): the background spans the width, mode, position, message and update notice are on the left, the hints are right-aligned with `q quit  : commands  ? help` at the right edge and always shown, the pane's hints fill the rest whole-or-not-at-all. No filled chip for `? help`. Consequences, chosen here: the update notice moved from the right end to the left, and a long message is cut before the three fixed hints.

**UI:** Every `h j k l` binding has its arrow twin, `Ctrl-` pane focus and `Ctrl-w` chords included (#1587, #1588, owner; supersedes "no arrow mirror for Ctrl-h/j/k/l"). Hints show both as keys in the letters' order (`j/k/↓/↑`). Exceptions: text inputs (picker, palette, filter list, where `Ctrl-l` accepts), `<space>` leader mnemonics, the `il` text object; uppercase `H J K L` are separate keys and have none. Where the keys are Ctrl letters and bare arrows (palette, prompt popups) the hint reads `↓/↑/Ctrl-j/k`, so it does not read as `Ctrl` plus an arrow.

**UI:** Help group headers use `GroupHeading` (second accent, bold; bold underline only without colour) so they do not read as keys (#1588, owner; underlining them in colour too was rejected).

**UI:** One component, `BarRow`, lays out every bar row (status bar, operation banner, key lines of settings, reflog, blame, file history, rebase message): status left, hints right, full-width background, hints whole or left out (#1588, owner). Popup footers and the action chip rows are not bars and stay left-aligned (owner).

**UI:** The four pane keys read `Ctrl-hjkl/←↓↑→` in hints and the basic help (each key still clickable), the fold hints read `close/open` instead of `fold`, and the basic help has an `h/l/←/→` row (#1588, owner).

## 2026-12-22

**UX:** One text editor for the conflict result, commit box, reword box and (on one line) the text fields (#1593); supersedes the clipboard model of the #1285 entry and the key list of #1165: `Ctrl-v`/`p` read the system clipboard through the platform (fallback: the last copy), `Ctrl-a` selects all in fields too, `u` undoes a typing session. Why: the owner found the editors did not behave like a text editor.

**UI:** Editors show their key hints once, in the status bar; the conflict editor's actions menu (`<space>.`) replaces its button rows as the mouse path, and re-create moved from `Ctrl-x` (cut) to `<space>R`. Why: the owner asked for no duplicated hints.

**UI:** Conflicts are led to, not only reachable by `<space>gr` (#1592, owner): the yellow row also shows without an operation, a `Conflicts in N files` row tops the graph (`Enter` or one click opens the editor), and a dialog follows an action of Gitunia that left conflicts. The resolve key shows once: on the conflicts row only the row says `Enter resolve`; elsewhere the yellow row names the key and the row has a plain `resolve`.

**UI:** Discarding a conflicted file is one dialog with `Enter resolve`, `d discard my changes`, `Esc cancel` (#1592, owner). It deviates from "destructive actions go through Confirm mode (`y`/`n`)" and from #1480's "no restore note": the same key press asks to resolve or discard, so `Enter` must stay the safe choice, and the dialog says whether a stash still holds the changes because that decides whether anything is lost. No second Confirm. With an operation in progress discard is not offered; abort is the way out.

**UI:** While a dialog is open the status bar shows the Confirm badge and no key hints (#1592, owner: keys only in the dialog).

**Testing:** Every test class is marked logic (`Os=Independent`, Linux only) or platform (`Os=Platform`, every system), and an unmarked class fails its project (#1607, owner). Real git that only feeds our logic is logic. Supersedes the "unmarked means it runs on Windows" default of #637.

**Process:** `release.yml` also reuses a green `push` run of `ci.yml` on `main` (#1607, owner): such a run does everything an `all` dispatch does, and the `check` job requires the AOT publish step of both x64 legs to have run. Supersedes the dispatch-only part of the #1295 entry.
