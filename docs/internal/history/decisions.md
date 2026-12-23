# Decisions history

Archive of `docs/decisions.md`: decisions that are superseded, closed or purely historical, moved here word for word with their dated headings and in their original order. Not required reading; the live decisions are in `docs/decisions.md`. Nothing in this file is edited, only appended when `docs/decisions.md` is archived again.

## 2026-10-10

**Architecture:** `Gitunia.Platform` holds config/state dirs and console capability detection, so Core stays free of OS code. SDK pinned to 10.0.400 (`rollForward: latestFeature`), test projects use xUnit v3, underscores allowed in test names.

**UI:** External tools (`$EDITOR`, difftool, mergetool) get the terminal by suspending the TUI; clipboard via OSC 52; commit messages use a built-in Insert-mode editor or `$EDITOR` (2026-10-15).

**UI:** Terminal.Gui needs `Application.MaximumIterationsPerSecond` ~100 (default 25 gave ~34 ms key latency), an append-only list source for streamed commits, and key handling at the application level. Why and further pitfalls: `docs/internal/history/architecture.md`.

**Git layer:** Standalone launch resolves paths with `git -C <path> rev-parse` and dedupes tabs by the resolved toplevel (spike #3). Detail: `docs/internal/history/git-layer.md`.

## 2026-10-11

**Code structure:** Conventions from the PR #60 review live in `.claude/rules/csharp-style.md`: no truncated names, one type per file, scripts in `scripts/`, tmux-based interactive testing is Linux/macOS only.

**UI:** The owner confirmed Terminal.Gui as the renderer, so M1 UI work may start. Key style for M1 (#8): agents draft it from common vim-style patterns, the owner adjusts after use, so the keymap stays data-driven.

**UI:** M1 key design (#8): `Tab` and `Ctrl-w` + direction move pane focus, single keys per view with a `<space>` leader for global actions, chords show which-key after 500 ms and never time out, Insert mode swallows printable keys. Detail: `docs/internal/history/ux.md`.

**Git layer:** Commit ids are a fixed 40-byte `ObjectId` struct (#13) instead of interned strings. Why: no allocation per parent link or comparison; the default log excludes `refs/stash`.

**Git layer:** The diff parser (#15) is incremental, keeps every header and hunk line verbatim so patches reproduce git's text, and partial staging builds patches from hunk and line selections. Limits (combined diffs, invalid UTF-8, binary files): `docs/internal/history/git-layer.md`.

**Architecture:** Graph lane layout (#16) is incremental with stable columns: a lane waits for exactly one commit id, lanes are not shifted left. Why: columns must not jump while scrolling or loading, and cost is O(open lanes) per commit.

**Architecture:** Workspace state (#17) is immutable records with a pure reducer; tab ids are never reused, late results for closed tabs are dropped, tabs dedupe by root path.

**Architecture:** The graph view (#22) keeps Terminal.Gui code in `Views` and `Input`; `Rendering` has only text frames (`--print-frame WxH` prints one for snapshot tests and CI smoke). Graph rows keep a compact entry, not the full `CommitInfo`. Detail: `docs/internal/history/architecture.md`.

**Git layer:** File watching (#27) uses one `RepositoryWatcher` per tab and a shared watcher budget, with polling as the fallback where watching fails. Why: `FileSystemWatcher` is cross-platform, so no Platform involvement.

**Architecture:** Session persistence (#18) is a versioned `session.json` written atomically; a corrupt file is renamed to `.corrupt` and never blocks startup.

**Architecture:** Graph search (#26) scans on the UI thread in 5000-row slices (100k rows ~70 ms) so no other thread touches the graph; plain text matches the subject only.

## 2026-10-12

**UI:** The repository picker (#21, #81) is pure state with an injected file-system context, discovers repositories under conventional folders (depth 3, rescanned at most every 30 s) and never resolves paths against the process working directory.

**Architecture:** Session wiring (#81): restore at startup, `gitunia <path>` opens or focuses a tab, no tabs opens the picker, save is debounced 500 ms and flushed on exit; tab markers stay current through `TabRefresher` (#90).

**UI:** Sidebar (#23) state (cursor, folding, filter) lives per tab in the pure state layer; it is a quarter of the screen (20-36 columns) and hidden under 60 columns.

**UI:** Help, palette and which-key (#20) are pure overlay state fed by an action catalog and key formatter, so nothing is hand-listed. The palette lists every registered action; unimplemented ones say so in the status bar.

**Architecture:** Session save failures post one status error per failing streak (#93); replacing a missing tab opens the new repository first so a failed open never loses the entry.

**Git layer:** Commit details (#24) read the full message with `git log -1` and files with `diff-tree` against the explicit first parent. Why: `diff-tree` shows merges against every parent and ignores `--first-parent`. Loading was later changed in #215.

**UI:** The diff viewer (#25) always loads the whole commit's diff (against its first parent), not one file, because file jumps and rename detection need all files; layout is pure data (`PaneLayout`). Detail: `docs/internal/history/ux.md`.

**UI:** Status messages (#93) go through one global `StatusChannel` with a log of the last 50; key-action notices stay transient. Dismiss `<space>x`, history `<space>m`.

**Git layer:** Graph reload after a refresh is incremental (#126). Why: a full re-read of 100k commits took ~840 ms (git itself ~780 ms), the incremental one ~105 ms; only a `git replace` ref that keeps the commit count goes unnoticed until a manual refresh (`r`).

**UI:** Diff extras (#106): word wrap is real wrapping, "Load anyway" lifts the row caps, and the diff follows the graph selection. Dropped: progressive display while streaming and binary content.

**UI:** The mouse follows the key path (#64): gestures map to action ids through a mouse map and run the same handlers as keys; the toolkit's own wheel scrolling is replaced. Detail: `docs/internal/history/ux.md`.

## 2026-10-13

**UI:** The bottom pane has three tabs (#169: Details, Changes, Files), a fresh tab opens on Changes, and the Files tab is a placeholder until its own issue.

**UI:** Graph rows are a table (#168): lanes, message, author, date, short hash; narrowing the terminal drops hash, then date, then author (#318: the date column shows `yyyy-MM-dd HH:mm`; the time goes before the date). Why: fixed widths keep columns still while commits stream in.

**UI:** Look and feel (#171): background tint for the selected row, GitHub-like palette in 24-bit colour with a 16-colour tier and `NO_COLOR` fallback, dark unless `COLORFGBG` says light. Contrast is a test (4.5, dividers 3.0).

**Process:** CI skips draft PRs, `review/**` bases and docs-only PRs (#211). Why: the free plan allows 2,000 Actions minutes a month and M1 burned 690 in days; agents open drafts and mark them ready after review.

**UI:** Graph ref labels (#214) fold a remote-tracking branch into the local branch of the same name on the same commit and hide `*/HEAD`; merging is by name, not by configured upstream.

**UI:** Every pane is a titled box with shared edges and one column of padding (#197), rounded outer corners, focus shown by the accent box and filled title chip. Why: separate boxes cost two rows and columns each.

**UI:** Owner review of PR #198 (#217-#223): the header row is removed (its command-palette click moved to a ` : commands ` button), remote branches are purple, tabs show `N name markers`, `Ctrl-w r` renames a tab, and a pin keeps a repository at the top of the picker.

**Architecture:** Commit details load faster (#215): a selection after a pause reads at once, the next 3 and previous 1 commits are prefetched into a bounded LRU cache. Why: stepping with `j` took ~118 ms and now takes ~20 ms.

**UI:** Ref label glyphs (owner review of #198): `◆ ` marks the current branch and ` ↔` a branch that also stands for its remote; the bottom pane's tabs are buttons on a panel background. Why: emoji looked odd; both glyphs are one cell wide in common fonts.

**UI:** Diffs are part of the Changes tab (owner decision): at 72 columns or more the diff sits beside the file list and `j`/`k` in the list show that file's diff at once; narrower screens keep the on-demand open. Rules for `h`/`l`: `docs/internal/history/ux.md`.

**Architecture:** Diff prefetch (#225) reads the neighbours of the shown commit into a bounded cache (`diff_step_ms` ~37 to ~20 ms); bigger commits are not prefetched, a partial-diff cache was tried and dropped (#235).

**UI:** Picker improvements (#232): a ` + ` button after the last tab, `Tab` or `Right` accepts the highlighted suggestion, folder-name matching is case-insensitive. Known limit: the directory part of a typed path is resolved by the file system, so case matters on Linux.

## 2026-10-14

**UI:** M1 follow-ups from the owner: same-branch commits drawn as a line (#238), `Alt-1`..`Alt-9` keep jumping tabs with `3gt` as the multiplexer-safe alternative (#242), more space between graph columns (#244).

**UI:** `G` stops at the last loaded commit and shows a hint while loading (#194); the notice for `Enter` on Details and Files stays (#190). The owner's M1 review (#200) comes first.

**UI:** Key notation is the spelled-out `Ctrl-d` / `Alt-1` form everywhere, and keys and descriptions sit in separate columns (help) or as key plus description pairs (status hints) (#242). Why: `^d` and bare key lists were unreadable without knowing the keys.

**UI:** Inactive repository tabs are buttons: a chip on its own tint (`PaletteTable.TabButtonBackground`, visibly apart from the bar in both schemes), underlined without colours, bracketed in ASCII. Why: plain muted text did not read as clickable (#240).

**UI:** Graph (#238): unlabelled single-parent, single-child commits are drawn as part of the line, node dots only where a lane starts, ends, forks or merges. Partly superseded by #280.

**UI:** The detail list view paints cells its rows leave blank in the panel colour, also with the cursor on the last row (#243); a frame test cannot see this, so it is checked in a real terminal and screenshots.

**UI:** `Enter` on the Details or Files tab keeps showing a notice instead of switching to Changes (#190, owner decision). Why: the tab switch is explicit (`1`-`3`, click), a key that jumps tabs would surprise.

## 2026-10-15

**UI:** Graph (#280, owner): a commit that carries any ref (branch, tag, remote, HEAD) keeps the node dot; only unlabelled commits become the line. Why: the line glyph under a label read as missing.

**UI:** Palette (#96, owner did not answer, recommended default taken): modal-only actions (`confirm.*`, `picker.*` except open, palette/input accept, `Esc`) are hidden; actions bound before their feature are listed greyed out. Keeps the palette to what a user can run.

**UI:** Graph lane 0 (#301, #307, #308, owner): with a branch checked out, lane 0 is the first-parent chain of its tip and ahead branches continue it upwards, so the current branch is a straight shaft on the left. A detached or unborn HEAD keeps the leftmost-free-lane layout.

**UI:** Bottom pane tabs (#300): inactive tabs reuse the repository tab chip role (`TabButton` removed); the selected tab of an unfocused pane has its own role (`SelectedTab`: bold on the chip, bold underline without colours), so it stays distinct in every tier.

**UI:** Diff title buttons (#302, owner): chips like the tabs with words (`‹ file`, `hunk ›`, `wrap`, `zoom`) instead of key-like brackets; the `[x]` close button is gone (the diff is part of the Changes tab).

**UI:** Pane padding (#244, owner): two blank columns inside History and the bottom panes from 100 columns of width, one below; the sidebar keeps one.

**UI:** (Superseded in part by #537: the file buttons are back.) The diff title row has no `‹ file` / `file ›` buttons (#310): files are chosen in the file list, `[f`/`]f` stay. Buttons count every click of a quick burst (the toolkit reports the second and third as double and triple click); a triple click elsewhere stays ignored.

**UI:** Commit messages (#32, owner): a built-in Insert-mode editor and the `$EDITOR` hand-off (#51) both exist. The working tree is its own view with a message box (#28).

**UI:** Diff options (#312, owner): context lines, whole files and ignore-whitespace can be changed from the diff pane, per tab and not saved (keys in `docs/ux.md`). Side-by-side (README says "later") and visible whitespace are split off as follow-ups, not part of this change.

**UI:** Diff options follow-up (#312, #315): every option has a title button; whole-file mode keeps per-group hunk navigation; side-by-side is in, unified stays when the pane is under 80 columns.

**UI:** Working-tree view keys (#28) are designed in workflow 2 of `docs/ux.md` and stay out of the Keymap table until implemented, because the keymap test requires every row there to be bound.

**UI:** The working-tree view mode (#29) is tab state and is not saved with the session; a restart opens the history.

**UI:** External tools (#51): `git commit`, `git difftool` and `git mergetool` run with the real terminal by suspending the TUI (`docs/architecture.md`, "External tools").

**UI:** Stage and unstage (#30): stage all skips conflicted files and counts them; one index operation per tab at a time; paths are always literal.

**UI:** Commit (#32): comment lines of a typed message are kept; a prompting hook or signing program fails with a hint to use `<space>te`. The quit guard is superseded by #347 and #369.

**UI:** `q` quits from the working-tree view too (#333 rule applied to #29/#30, which left `q` unbound there): `h`/`Esc` leave it.

**UI:** Working-tree diff (#330): `q` quits, `h`/`Esc` go back; a conflicted file shows git's combined diff folded into one old/new pair.

**UI:** A double-click on a row of the working-tree diff stages or unstages its hunk (#31); lines are picked with `v` or a drag and staged with `<space>a` / `<space>u` or the palette.

**UI:** Quick jump (#334): `<space>j` labels only rows in view; a letter that would continue a match is never a label.

## 2026-10-16

**Process:** CI cost (free plan): CI runs once per ready PR, weekly on main and by dispatch; AOT publish only on PRs touching project files; agents verify locally and push once. Supersedes the draft-PR flow. Revisit at v1.0.

**UI:** Commit drafts (#347) are saved in the session file (message, SignOff, No-Verify, not Amend) and restored per tab, so the quit guard is gone (partly restored by #369, see below); closing a tab with an unsent message needs a second `Ctrl-w c` instead.

**Git layer:** The working-tree diff of a non-UTF-8 name (#344) streams the unfiltered diff and picks the file by its lossy path; untracked ones are read through a small `open(2)` P/Invoke (Linux/macOS).

**UI:** Working-tree diff chrome (#343): zoom ends when focus leaves the diff; the title row has `stage`/`discard` (Unstaged) or `unstage` (Staged) buttons. Click-through on narrow screens is #376.

**Git layer:** Lines of an untracked text file (#351) are staged via `git add -N` first, undone when nothing is staged; untracked symlinks go whole (#379). Supersedes "new files go whole" of #31.

**UI:** Quick jump (#353) is one action on `<space>j` in the graph, diffs and working-tree lists; the side-by-side diff (#381) and the detail pane (#382) have it too.

**UX:** working-tree diff units (#386, owner): every group of consecutive added/removed lines is its own unit for `]c`/`[c`, the `change n/m` title and stage/unstage/discard, even inside one hunk. The history diff keeps its hunks (only the working tree stages).

**UI:** Commands popup (#385): `Ctrl-j`/`Ctrl-k` move, `Ctrl-l` runs (like the picker), `Ctrl-h` stays unbound (some terminals send it for Backspace). The footer reuses the status bar hint rendering.

**UI:** Working-tree pane jumps (#361): `<space>1` Unstaged, `<space>2` Staged, `<space>3` Diff, `<space>4` Message, bound in every working-tree pane in Normal mode. Why: leader chords keep vim keys intact, `Alt-1`..`Alt-9` already jump tabs, and the digits match the pane order on screen. Insert mode has no jump (space is text).

**UI:** Current change group of the working-tree diff (#393): a bar in the left margin plus a quiet tint (`GroupBackground`); the 16-colour and NO_COLOR tiers get the bar alone. Why: selection must never rely on colour. Stage/discard buttons stay in the title row; buttons beside the group are #405.

**UI:** Group buttons (#405): the change group under the cursor carries the title row's `stage`/`discard`/`unstage` chips on its first line, same views and actions (discard still confirms); dropped below 30 columns of text. Why: the action sits where the eye is.

## 2026-10-17

**UI:** M3 key flows (ux.md workflows 3-7): prefixes `<space>b` branches, `<space>g` commit operations and continue/abort/skip, `<space>T` tags, `<space>w` worktrees, `<space>S` stashes; reset is `<space>gx` (no single letter, no vim clash); `<space>t` stays the tools prefix. Planned keys live in prose; table rows arrive with each implementing issue.

**UI:** Stash keys are `<space>S` chords (`Ss` `Su` push without/with untracked; sidebar `Sa` `Sp` `Sd`), not the bare `a` `p` `d` of the first draft, which clash with vim. Apply, pop and drop refuse outside a stash row instead of opening a picker; only drop asks.

**UI:** Branch operations (#35): `<space>bc` `bC` `bs` `br` `bd` in the graph and the sidebar; no sidebar `d`/`r` shortcuts (vim-clash rule, supersedes workflow 3 item 5). Deleting an unmerged branch (not on HEAD or its upstream) asks a second Confirm. Why: chords keep vim keys intact and the unmerged case is the one that loses commits.

**UI:** Worktree add (#41) prompts for the branch first, then the path (default: sibling directory named after the branch), instead of path first plus a picker. Why: the default path needs the branch. Details in ux.md workflow 6.

**UI:** Upstream (#36): `<space>bu` picks a remote branch (type-to-filter) and `<space>bU` unsets, no Confirm; the status line prints the restoring `--set-upstream-to` command. Why: both are config-only and reversible.

**UI:** Worktree switch (#42) re-points the tab at the other worktree in place: same tab id and view state, new location, session and watcher (a new load). `wt` opens a tab instead. The sidebar overview runs `git status` in each other worktree (on change and every 30 s) because their changes raise no event for this tab. Details in ux.md workflow 6.

**UI:** Tags (#397): `<space>Tc` `Td` `Tp` `TD` in the graph and the sidebar, no sidebar `d` (vim-clash rule, supersedes workflow 3 "Tags"). A tag push is a plain one-ref push with no progress and no prompts; #44 generalizes it. Why: tags are usable before the full push flow.

**UI:** Reset (#392) is a one-key prompt (`s`/`m`/`h`) after `<space>gx`; soft and a mixed reset with nothing staged run at once, the rest opens a Confirm with the files lost and the old hash. Why: ux.md reset flow; the undo for commits is the printed old hash (ORIG_HEAD, reflog).

**UI:** The in-progress operation banner (#37) is drawn on the frame's bottom edge, not as a row under the tab bar. Why: a new row shifts every pane coordinate (views, mouse, layouts) for a rare state, and the edge line carries no information. Under 10 rows the status bar carries its text. Supersedes the "row under the tab bar" wording of workflow 4.

**UI:** The reflog (#398) is a modal list overlay with its own keymap view, not a tab view: reset, branch and detached checkout close it first and reuse the status bar prompts and Confirm. Why: keeps tab state unchanged and reuses #392 and #35; the ref picker, `/` search and entry mouse actions are #424.

**UI:** Merge (#38): `<space>gm` (ff when possible), `<space>gM` (`--no-ff`), `<space>gs` (squash) act on the selected commit or sidebar ref and run at once, no Confirm. Why: a merge loses nothing and the status line prints the `reset --hard <old>` undo; a squash that conflicts leaves unmerged files but no operation, so the message says to resolve and commit.

**UI:** Rebase onto (#39) is `<space>gr` with a Confirm naming the old tip for the undo; a dirty tracked tree, a detached HEAD or a running operation is refused with no git call. Why: git would refuse or leave a half-state; a stop on conflicts reuses the #37 banner and continue/abort/skip.

**UI:** Cherry-pick and revert (#40): `<space>gp`/`<space>gv` act on the cursor commit, a Visual range or a sidebar ref tip and run at once, no Confirm (the status prints the `reset --hard <old>` undo). A pick applies oldest first, a revert newest first; a detached HEAD is allowed. Detail: ux.md workflow 3.

**UI:** Checkout (`<space>bs`, `<space>bc`, reflog detached checkout) is refused while an operation is in progress, no git call (#419). Create-only (`<space>bC`) stays allowed. Why: git would switch under a half-done merge or rebase.

**UI:** Mouse follow-ups of M3 (owner accepted the defaults, 2026-10-17): sidebar actions (branches, worktrees, stashes, tags) get buttons in the section header; graph commit operations (merge, rebase, reset, cherry-pick, revert) open from a right-click that selects the row and shows the command popup filtered to that row's actions. A plain rebase warns in its Confirm that merge commits are flattened (`--rebase-merges` stays with #399). A branch merge passes the full ref and fixes the message when a tag has the same name (#425).

**UI:** Tag and merge mouse paths (#434): chips in the Tags header (`[tag]` `[delete]` `[push]` `[remote-del]`) and merge chips in the Branches and Tags headers; graph-commit merge rides on the right-click popup of #428. Header chips superseded by #469.

**UI:** Sidebar header buttons (#414) are chips drawn on the section header row and hit-tested by the sidebar list (`SidebarHeaderButtons`); they act on the selected row, no row is chosen by the click. After a branch operation the graph cursor follows by saving the target commit as the tab's selection before the refresh. Header chips superseded by #469.

**Git:** Merge (#425): the UI passes a branch as its full ref; the writer uses the short name unless a tag of the same name would win, then the full ref with `-m` (git would write the full ref into the message).

**UI:** Rebase and reset by mouse (#428): header chips plus a right-click menu on graph and sidebar rows. A plain rebase's Confirm warns that merge commits are flattened (`--rebase-merges` stays with #399); details in ux.md workflow 3. Header chips superseded by #469.

**UI:** Reflog follow-ups (#424): the ref picker opens with `<space>l` inside the list (the graph key keeps opening HEAD in one step), `/` search lives in the list footer, and the mouse paths of an entry are action rows under the list (no right-click or header button: the overlay is modal and has no pane header).

**UI:** Cherry-pick and revert by mouse (#432): `[pick]` and `[revert]` header chips after `[rebase]`/`[reset]`, no Confirm (same as the keys). The mainline prompt of a merge commit stays key-only (#449). Header chips superseded by #469.

**UI:** Upstream by mouse (#436): `[upstream]` and `[unset-up]` chips close the Branches header, after `[revert]`, so narrow sidebars drop them first (right-click menu is the path); not on Tags. Header chips superseded by #469.

**UI:** Reflog mouse paths (#441): the four action rows and a ref picker row are mouse views in `DefaultMouseMap` (overlay views), so ux.md lists them; an entry click only highlights (a position, no action). Why: one table for every gesture.

**UI:** Mainline prompt by mouse (#449): a small overlay beside the status-line keys; a click on a parent row answers, any other click cancels. Supersedes the key-only note of #432.

## 2026-10-18

**Process:** M4 plan (owner): themes in M4 are light, dark and auto only, named themes are M5 (#61); the Windows CI leg (#155) is M4 and blocks release packaging (#48), the macOS leg and anything costly in CI minutes is M5 and runs on release tags only; interactive rebase refuses ranges with merge commits (`--rebase-merges` post-MVP) and supports `--root`; background remote calls never prompt, a credential failure offers a retry on the real terminal (#45); #399, #45 and #48 are `needs-review`.

**UI:** Which-key group rows (#443) read `+more (branch operations)` etc. for the named `<space>` leader groups; other prefixes stay plain `+more`. The table is hand-written (the keymap has no group metadata); a test checks every prefix exists. Why: the owner wants to see what a group holds before opening it.

**Process:** CI is manual-dispatch only (supersedes the 2026-10-16 CI cost entry): no PR, push or scheduled runs. Why: the free-plan minutes still ran out; local `dotnet build`/`dotnet test` are the gate. Dispatch CI (`gh workflow run ci.yml`) before closing a milestone or cutting a release. Revisit at v1.0.

**UI:** Which-key rows (#472) list plain actions first, then `+more` groups, each alphabetical by key label (lowercase before uppercase), instead of keymap declaration order. Why: stable, scannable rows.

**UI:** Row actions are a real popup menu, not the palette (#471, owner): `<space>.` or a click on the `...` marker of the selected row (#479) opens a menu under the row listing that row's actions with their keys; replaces the narrowed palette of #428. It covers every action of the sidebar header chips, which #469 drops. Details in ux.md, "Actions menu".

**UI:** Sidebar header chips removed (#469, owner): the actions menu (#471) is the mouse path of every sidebar action, so the section headers are plain again. Why: chips were dropped at narrow widths and duplicated the menu. Supersedes the chip entries of #414, #428, #432, #434, #436.

**UI:** Graph row menu opens on double-click, the graph `...` marker is gone (#482, owner): double-click on a graph row runs `menu.open-for-row`; the details pane is reached by clicking it, `Enter` or `l`. The sidebar keeps its marker. Supersedes the graph part of the #479 entry. An "Open details" menu row was considered and not added (keeps the menu to keyed actions; #483 reshapes it). Why: the marker cost columns on every graph row.

**UI:** Graph double-click on blank space below the last row is ignored (#484): it would open the menu of the still-selected row. The "Open details" route for a hidden details pane (under 14 rows) is registered as #486.

**UI:** Palette and row menu list actions under subheaders (#483, owner), groups from `ActionCatalog.GroupOf` (shared with which-key, superseding the hand-written table of #443); the menu groups only above 5 actions and 2+ groups, help and which-key stay flat. The palette orders by group first, superseding view-first.

**UI:** The graph row menu ends with "Open details" (`Enter`, #486): the mouse route to the details pane, which is hidden under 14 rows and no longer reached by a double-click. Always listed, not only when hidden, so the menu does not change shape with the screen size. Supersedes the "Open details" sentence of the #482 entry.

**UI:** Subheaders in the row menu and palette get a blank line before each but the first (#489, owner), like the help overlay sections. On a short screen the gaps go before any row: the menu drops them when gaps plus rows exceed its height, the scrolling palette when it has fewer than 8 list rows. Refines #483.

**Git layer:** Working-tree watching (#83) is ignore-aware: one non-recursive watcher per directory that `ls-files --cached --others --exclude-standard` lists, none for ignored trees; a tab over 2048 directories polls. Supersedes the recursive working-tree watcher of the #27 entry. Detail in `git-layer.md`.

**UI:** Fetch, pull and push (#456): `<space>F`/`L`/`P` global, tab-row chips (100+ columns) and the Remotes header menu; progress is one live status-bar line, not history messages; `Esc` in the graph or `<space>C` (any pane, also the cancel chip) cancels. All-remotes fetch is the palette action `remote.fetch-all`, not a second key press.

**Process:** CI also runs on `v*` tags and weekly (Monday), besides dispatch (owner, 2026-10-18; supersedes the manual-dispatch-only entry above). The Windows leg (#155) is a second job in `ci.yml` on the same triggers, never per PR. Why: minutes are scarce but a Windows break must surface before release.

**Process:** The weekly CI schedule is dropped; CI runs on `v*` tags and manual dispatch only (owner, 2026-10-18; supersedes the weekly part of the entry above). The Windows test step is disabled (`if: false`) until #494 fixes its 43 failures; build, AOT publish and smoke still run. Why: a Windows run takes 10-11 min (about 20 billed) against 3 on Linux and minutes are scarce.

**UI:** Remote management (#400): `<space>Ra` `Rd` `Rn` `Ru` (global) add, remove, rename and re-point a remote; only remove asks (Confirm naming the tracking branches that vanish), rename and set URL are reversible config edits. Why: `<space>R` was free, and `git remote` keeps tracking branches consistent itself.

**UI:** Status messages (#500) are coloured by kind (success/info green, warning, error), drawn as a filled chip for 1.5 s, and expire: info 5 s, warning 15 s, error 30 s, by an injected clock in the state layer. Then the hints return; `<space>m` history keeps them. Why: a stale result must not look current.

**UI:** Files tab (#173): the whole tree is read at once, not per directory (timings in `architecture.md`). `h` in Detail is now `detail.collapse` (closes a directory, climbs to the parent, else back), `/` is `detail.filter`. `Enter` on a file does nothing: a content view is outside the MVP (asked in #511).

**UI:** Graph search `body:` (#97) asks `git log --grep` on demand and filters rows by the returned hit set. Why: bodies stay out of graph rows, so load time and memory are unchanged.

**UI:** Settings screen (#465): one overlay opened by `<space>,` (default, owner may change) or `:settings` edits `config.json` by a minimal text edit of the changed key (comments kept, unparsable file never written); the theme picker is an entry of it, not a second UI. Key bindings stay hand-edited. Design in `ux.md`.

## 2026-10-19

**UI:** Config options (#453): `frameStyle` (`rounded`/`square`), `tabs.showBranch` and `scanRoots` (replaces the conventional picker folders). A bad value or entry is reported and skipped, defaults apply; rules in `ux.md`, "Config file".

**UI:** Clone and init (#401) live in the picker (`Alt-c`, `Alt-i`, mouse buttons) and open the result in a new tab; a cancelled or failed clone removes what it made. Credential prompts stay with #45. Details: `ux.md`, `git-layer.md`.

**UI:** Settings screen (#523): overlay on `<space>,`; each change is saved when committed and applied at once; a folder removal asks `y`/`n` inside the overlay. Its single letters (`x` `a` `d` `J` `K`) are keys of a modal list, so the vim-clash rule for the panes does not apply. Rules in `ux.md`.

**Architecture:** The frame corner style is a settable property of the one shared `GraphGlyphSet` (the settings screen changes it while the app runs) and part of the frame-grid cache keys.

**UI:** `DisplayWidth` follows Terminal.Gui per character (#503): skin tone modifiers, spacing combining marks and conjoining Hangul vowels are zero width; a test compares all code points. ZWJ sequences still differ (#547, fixed: see the entry at the end); supplements the #99 entry above.

**Git layer:** Directory watchers are created outside the watcher gate (#504); empty and ignored-only directories stay unwatched. Inotify instances, not the 2048 cap, bind first (#543). Details: `git-layer.md`, `performance.md`.

**UI:** Theme in the settings screen (#524): the cursor previews a theme, `Enter` writes `theme`, `Esc` restores; the mouse previews on the first click. `settings.open-theme` is a key-less palette action. Run-time `auto` uses `COLORFGBG` (no OSC 11 once the UI runs). See `ux.md`.

**UI:** Quick rebase (#459): `<space>gf` fixup, `<space>gw` reword, `<space>gd` drop on the graph commit, each behind a Confirm with the undo. Fixup melds the commit into the one before it (melding the next commit into the selected one would need a commit step the engine lacks). Details: `ux.md` workflow 3.

**UI:** Key reference in the settings screen (#525) is generated by `KeyReferenceBuilder` from the running key table and action titles, so `keys` rebinds show and no key text is hand-written; it is read-only, `Enter` shows the `keys` entry. See `ux.md`.

**UI:** Interactive rebase editor (#458) is a modal list opened by `<space>gi` with git's todo words as single keys (`p` `r` `s` `f` `d`, `J`/`K` to move), like the settings screen's modal-list keys, not buffer commands. Why: they match what git users type in a todo. The Confirm opens over the editor so `n` keeps the todo; an edited todo needs a second `Esc` to discard.

**UI:** The interactive rebase of the whole history (`--root`, #561) is `<space>gI` in the graph and the sidebar, plus a row in the actions menu of the root commit only. Why: the root rewrite needs no target, so it is a separate action rather than a special selection of `<space>gi`.

**UI:** The settings filter also matches key reference lines by title, keys and action id, and the collapsed layout lists the Key reference last (#558). Why: the reference is ~330 rows; amends the #525 entry.

**UI:** Copy status (#538) is short, "Copied <what>", on success; the OSC 52 hint is kept only on a failed terminal write. Supersedes the best-guess hint of the #52 entry.

**UI:** A log cut at the soft row limit shows a faint, selectable `more commits below` item after the last row (#555). Why: it is a real list item so scrolling reaches it; it holds no commit and all consumers already bounds-check the index.

**UI:** The terminal retry of #45 also covers the remote branch delete and the tag push and remote tag delete (#512): same Confirm, arguments built in `RemoteCommands` next to the writer.

**UI:** Files tab shows file content (owner, #511): `Enter` on a file opens the blob read-only in the diff pane's place (size cap, binary notice). Supersedes the "listing only" scope; implementation is #511.

**UI:** Chips show key plus label (owner, #536): tab-bar remote chips and diff title buttons share one pattern, key text from the keymap; narrow rows drop it first. Cancel chip is `<space>C cancel`. List-title and change-group chips follow in #578. Supersedes #456's label-only chips.

**UI:** Theme auto asks the terminal for its background with OSC 11 before the UI starts (#527), 50 ms timeout, falling back to `COLORFGBG`, then dark; skipped when not interactive and on Windows (unsupported there). Why: most terminals do not set `COLORFGBG`. Supersedes the COLORFGBG-only detection of #47.

## 2026-10-21

**UI:** The file content view (#511) lives in the diff pane and belongs to the commit and tab it was opened on; it closes when either changes. Details: `ux.md` 1c item 11.

**UI:** File paths in the Changes tab and the working-tree lists (owner, #540): a per-tab view chip and key (`<space>vn`, not saved) switches between name first with the directory dimmed after it (default, directory cut from the left first) and the full path. Not a setting; the tree style is M5. Details: `ux.md` (Changes tab).

**UI:** Merge parent switch (#497): `<space>vp` cycles a merge commit's parent for the Changes list and the diff; per selected commit, first parent stays the default, `--cc` still not offered, difftool stays first-parent. Details: `ux.md` Changes tab.

**UI:** A bracketed paste (Terminal.Gui's `Paste` event) is replayed key by key through the keymap in Insert and Command mode, so every text input takes it like typing (#575). Single-line inputs turn line breaks into one space and drop them at the ends, so a paste never submits; message editors keep them as new lines. Details: `ux.md` Modes.

**UI:** The diff pane shows one file at a time (#537); `]c`/`[c` stop at its ends, `]f`/`[f` and the file buttons move the file list cursor, the diff follows. Reverses PR #567 dropping file switching and the no-file-buttons part of #310; details in ux.md 1c.

**UI:** File content rows (#580): one line number column and no marker; no row cap beyond the 1 MiB blob limit (worst case 1M rows measured fast enough, `performance.md`).

**UI:** Keyed chips (#578): the `stage all`/`unstage all` list title chips and the change-group staging chips show their keys like the tab bar and diff title chips, dropped first when narrow (before any chip is dropped).

**UI:** File content wording (#579): while the diff pane shows a file's content, hints and title chips name no hunk, file or diff option (only `zoom` and `wrap` chips remain); hunk and file jumps explain there is nothing to jump to.

**UI:** The `frameStyle` option (rounded/square, #453) is removed: it only swapped the frame and overlay corners, which the owner could not tell apart. Frames stay rounded; an old `frameStyle` key in `config.json` is ignored like any unknown key.

**UI:** The bottom pane no longer has its own panel background (owner review): it looked like an unexplained second tone next to the other panes. The frame line and the tab buttons separate it; `PaletteTable.PanelBackground` and `StyledSegment.OnPanel` are gone.

## 2026-10-23

**UI:** Tree style of the Changes tab (#548): folder rows are not collapsible yet, and the working-tree lists keep two styles (their rows are index-addressed by staging, discard and ranges); the folder view reuses the loaded commit diff, cut to the folder, so it costs no git call. Supersedes "the tree style is M5" in the #540 entry; details in `ux.md`.

**UI:** Changes tree folders collapse (#616; supersedes "not collapsible yet" in the #548 entry): `za`, `h` and a click, since `o` is a vim command and `Enter`/`l` open the folder diff; closed folders are per tab, not saved.

**UI:** Issue links (#213): `.issuetracker` in the working tree root, read with `git config --file`; `gx` opens the first link of a line, a count picks another (no picker). Why: no parser of our own, no new overlay. Detail: `ux.md` (Details tab).

## 2026-10-24

**UI:** Conflict editor edit, undo, base, re-create (#690, owner-approved post-MVP): `u` is undo as in vim (the old hunk reset is `r`) and `Esc` in a text edit keeps the text, since an edit is one undo step; the base is the file's `diff3` section, and for merge-style files the stages merged in memory (#706). Detail: `ux.md` workflow 4.

**UI:** Conflict editor shows ours, base and theirs as three panes (#726, owner scope): from a 108-column frame; `B` is kept for the narrower two-pane and stacked layouts (base below the sides) and does nothing (state untouched), with no chip, in three panes; the status hint `B base` stays. The base pane has a blank gutter; 108 is a frame width (screen minus 6). Why: no key removal, the fallback still needs the toggle.

## 2026-10-30 (full text of entries shortened 2026-11-01)

**UI:** Conflict editor redesign (#742, owner; supersedes the one-hunk-at-a-time editor of #689/#690/#726 and the `B` base toggle, the `]c`/`[c` and `Ctrl-d`/`Ctrl-u` side scrolling, `b` for both and the under-width stacked layouts), modelled on KDiff3: full screen (the frame covers the tab row and the banner, the status bar stays), the whole file in base, ours and theirs side by side (rows aligned, filler rows pad the shorter versions) and the whole result below as a real text editor (the commit box's `MessageEditor` and Normal/Insert keys). The cursor moves like the working-tree diff (`j`/`k`, `n`/`N` conflict jumps, `v` Visual lines) and `<space>a` takes the pane's version (or the selected lines), the staging key; `o` `t` `b` `B` `O` `T` stay as shortcuts (`b` is now the base, `B` both). Why: the owner's request; a hunk with two lines of context could not show where a conflict sits in the file or let the user mix lines.

**UI:** Typing in the result and picks (#742): each conflict is a tracked region of the result (a line diff after every key moves the regions after the change; a change inside a region makes it `edited`; lines opened just before or after a region stay outside it). A later pick or reset on a conflict replaces its region wholesale (undo brings the typed text back); picks on other conflicts and text outside regions are never touched; an edited conflict counts as resolved once none of its lines is a conflict marker. A Visual line pick replaces an unresolved conflict's markers and is appended to a conflict that already has lines. Why: the conservative reading of "manual edits survive": edits are lost only where the user picks again on the very conflict they edited, and one `u` restores them. Line endings: the result is written with the file's dominant ending and keeps a missing final newline; a file that mixes CRLF and LF is written in the dominant one everywhere and the status bar warns when it opens (an editor with one line list cannot keep each line's own ending; refusing such files was the alternative).

**UI:** Conflict editor interaction (#742, owner feedback; supersedes parts of the keymap entry above, which stays as history): one focus concept, so the `[taken]` marker on a version pane's header is gone and the state of a conflict sits on the conflict itself (margin marks: a check on the version taken, a dot on the others, `~` for picked lines or typed text, `?` unresolved) and in the position strip; `<space>u` untakes as `<space>a` takes (the whole conflict, or the selected lines in Visual) and replaces `r`, whose key is freed (`u` stays vim's undo); a click on a header, version row or result line moves the cursor and focus there and a double-click on a conflict row of a version pane takes that version, because a click selects and a double-click acts everywhere else in the mouse model (clicking a pane row, #861, is done); `e` is kept and renamed "edit in result" (it already moved into the result at the conflict in Insert mode; the unclear part was its name and the missing feedback). Why: owner feedback after trying it.

**UI:** Keymap rework design (#833, proposal until the owner approves the tables in the PR; built by #839 and #840): one noun per `<space>` group (`b` branch with rebase as `br`, `t` tag, `w` worktree, `k` stash, `r` remote, `o` repositories and tabs, `g` operation in progress, `e` external tools, `v` view options), no unrelated lowercase/uppercase pairs, aliases on one row, Everyday/Advanced/Advanced+ level per action (hidden, never disabled; default Everyday), fast toggle `<space>*` cycling the levels. Resolves #834 (nothing to change: `Ctrl-h/j/k/l` main keys of pane focus, bare `h`/`l` in-pane) and #742 (`conflict.open` moves from `<space>to` to `<space>gr`). Stash gets `k` because `s` stays the working tree and `S` would be an unrelated pair. Tags and worktrees keep their own groups instead of moving under `b` (deviation from the issue wording, listed for the owner). Existing `keys` entries bind keys to action ids, and no id changes. Detail and the tables: `ux.md`, "Keymap rework".

**Keymap:** The default key bindings live in an embedded data file, `src/Gitunia.Core/Keymap/keymap.default.json` (#857, owner), read by `DefaultKeymap` with `Utf8JsonReader` (hand-written reader, no reflection, AOT-safe; source-generated System.Text.Json was not needed). One row per action, view and mode set: `{action, view, modes, keys}` with the main key first and aliases after; it is a superset of the user's `keys` entry (`mode`, `view`, `key`, `action`) with plural `modes` and `keys`; aligning the two (for example accepting `keys` lists in the config) is left to #840/#838. Other properties (level, label, group, help cluster) are skipped by the reader and added by the consumers (#838 help, #839 level) so each field arrives with the code that reads it. Why: the key layout change of #840 is written once, in the data file. Parity with the former C# tables was checked binding for binding (550 identical mode, view, key, action tuples at the time, 551 with the Ctrl-c row of #856; the snapshot test was dropped in the #1064 test audit). The view hierarchy (`ViewParents`) stays in code. Build-time C# generation was not needed: parsing is far below the startup budget (`performance.md`).

## Former header of decisions.md (replaced 2026-10-30)

Short dated log of non-obvious settled choices that cut across docs. Add an entry only when the choice is not already evident from `ux.md`, `architecture.md` or the code, or when it overrides an earlier decision; a behaviour change documented in `ux.md` needs none. Agents follow these without asking. Open questions live in `roadmap.md`.

Format: dated heading, entries appended at the end, each starting with a bold topic tag (**Stack**, **Git layer**, **UI**, **Testing**, **Process**, **Code structure**), one or two lines (decision and why), a blank line between entries. The full text of long entries, implementation detail, measurements and limits live in `docs/internal/history/` (moved there, same wording), the area docs (`architecture.md`, `git-layer.md`, `ux.md`, `testing.md`), or the issue or PR. When a decision changes, append a new entry that supersedes the old one.

## 2026-10-31 (archived 2026-12-22, superseded by #1295 and #1607)

**Process:** Release tags only package (#899): the `v*` legs skip the build and test steps (the AOT publish still builds with warnings as errors), and the `release` job fails unless a successful `workflow_dispatch` run of `ci.yml` with both legs green exists for the tagged commit. Before tagging, run `gh workflow run ci.yml` and wait for green. Why: Native AOT cannot cross-compile, so the legs stay separate, but repeating the slow Windows suite on every tag buys nothing.

## 2026-11-01 (archived 2026-12-22, superseded by #1295 and #1607)

**Process:** The release guard is replaced by a `check` job (#937, owner): on a `v*` tag it only looks for a green full run for the tagged commit. Green: the legs only package; not green or lookup error: the same tag run builds and tests first. It never starts or awaits a run. Supersedes the #921 entry. Why: `gh run watch` billed runner minutes while waiting.

## 2026-11-01 (archived 2026-12-22, superseded by #937, #1295 and #1607)

**Process:** The release guard (#921, owner) starts the full CI run itself: it reuses a green `workflow_dispatch` run for the tagged commit, else awaits an active one or starts `ci.yml` (platform all) on the tag and watches it; only a red run fails the release. Supersedes the "run `gh workflow run ci.yml` before tagging" step of the #899 entry. Why: the first tag failed at the guard; tests still run once per release.

## 2026-11-01

**Process:** AUR package `gitunia-bin` (#944): template `packaging/aur/PKGBUILD.in`, filled by `packaging/aur/update.sh` (version plus the SHA-256 of the linux-x64 and linux-arm64 `.tar.gz` from their `.sha256` assets; x86_64 and aarch64 via `source_<arch>`), run by its own workflow `.github/workflows/aur.yml` in an Arch container when a non-pre-release is published (`ci.yml` only drafts releases, and a draft triggers nothing). Installs `/usr/bin/gitunia` and the licence; `depends=git`. Owner steps: AUR account, register `gitunia-bin`, repo secret `AUR_SSH_KEY`. Why: publishing is the owner's moment, and `.SRCINFO` needs `makepkg`.

Superseded 2026-12-23 (#1612): the AUR packages are maintained by the community.

## 2026-11-04 (archived 2026-12-23, superseded by #1621)

**Process:** macOS CI leg moved from `macos-14` to `macos-15` (#1273). `macos-14` (and `macos-14-large`) stopped being offered ("The configuration 'macos-14-arm64-us-default' is not supported"), which cancelled the leg on the v0.6 and v0.7 tag runs, so no osx-arm64 archive shipped. A label probe on 2026-11-08 showed `macos-15`, `macos-26`, `macos-latest` and `macos-15-intel` work for this public repository (no billing error); a dispatch of the leg on `macos-15` was green. Pinned to `macos-15` (Apple silicon, explicit) rather than `macos-latest`, which moves with new images. Revisit when GitHub retires `macos-15`.
