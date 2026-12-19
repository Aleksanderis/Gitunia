# Performance

*Internal design note for maintainers and agents. Not needed to use or contribute to Gitunia.*

Targets and verified numbers. The checklist for writing hot-path code is the `performance` skill; the measurement harness is in `docs/testing.md`. Record new numbers here when a target is verified.

## Targets

- Cold start to first frame: < 100 ms with a warm git cache.
- Commit graph: open a 100k-commit repo and scroll without dropping frames. Load incrementally (`git log` streamed, paged); never materialize the whole graph eagerly in the UI.
- Many tabs: background tabs hold only compact state and are refreshed lazily or on a throttled timer; only the active tab does continuous work. Tab switch to a recent tab is instant (no reload); tabs beyond the 5 most recently used drop their graph and reload on activation.
- Memory: compact commit model (struct-of-arrays or interned hashes), virtualized lists.
- Render: diff against the previous frame, write one buffered flush per frame.


## Verified numbers

Native AOT linux-x64, 120x40 under tmux, medians (they include 1-3 ms of polling). Per-issue logs, harness faults and machine details: `docs/internal/history/performance.md`.

| Case | Result |
|---|---|
| Many tabs (`scripts/measure-tabs.sh`): 12 restored tabs, cold start to the active tab's first frame | ~50 ms, RSS ~36 MB (only the active tab loads) |
| Many tabs: first visit of a background tab / back to a loaded tab | ~37 ms / ~10-30 ms; all 12 visited ~46 MB |
| Graph, 100k commits (`scripts/gen-big-repo.sh`, `scripts/measure.sh`): cold start to first rows | ~72-89 ms (p95 ~106), 80x24 to 200x60 |
| Graph: `j` / `Ctrl-d` latency, 200 queued `j` settle | ~7-9 ms / ~7-12 ms / ~15 ms |
| Graph: RSS with all 100k loaded | ~69-73 MB (~340 bytes per commit) |
| Graph: whole log streamed and laid out | ~0.8 s, input never blocked |
| Search over 100k loaded commits (no match) | ~70 ms in 5000-row slices |
| Incremental reload (HEAD or refs moved) | ~105 ms vs ~840 ms full read; a branch ref moving onto a loaded commit 90-125 ms |
| Commit details / diff while moving | ~20 ms per step (LRU caches with neighbour prefetch: 64 commits, 12 diffs) |
| `body:` search (`log --grep`, 100k commits) | ~0.4 s no match, ~0.8 s matching nearly all; one process per tab, off the UI thread |
| Terminal colour query (OSC 10, 11, 4;0..15, `theme = auto`) | 18 replies in 1.5 ms (Ghostty) and 2.9 ms (tmux), measured by the #1547 spike; a terminal that answers only DA1 ends the wait at once, a silent one costs the 50 ms timeout (first frame ~75-80 ms, measured with the former OSC 11 query) |
| File content, worst case 1 MiB of newlines (1M rows) | ~50 ms build, ~56 MB; no row cap |
| `DiffDocument.ForFile` for a 100,000-row file | 2-9 ms per cursor move; no cache |
| Keymap defaults (#857): read the embedded `keymap.default.json` (438 rows, 551 bindings) with `Utf8JsonReader` and build the bindings | JIT debug first call ~8 ms including JIT of the code path (an upper bound only; the AOT startup was not timed separately, the keymap is a small part of the ~50 ms cold start), ~0.24 ms to rebuild from parsed rows; measured once by a throwaway test; AOT publish has no `IL*` warnings |
| Staging lines (#878): a Visual range runs 4 process calls one after the other: the file's diff, `apply --cached`, the status, then the diff again for the shown file (an untracked file adds `add -N` and, on failure, a cleanup call) | Linux, 2000-line file with 400 changed lines, single calls timed by hand: diff ~3 ms, apply ~1 ms, status ~1-5 ms (about 10 ms summed). Key press to redrawn diff was not measured end to end; nothing was optimised and the pending key was left out. Windows spawns slower; the owner checks its feel by hand |
| `WordDiff.Compare` per changed row | 0.002 ms typical, 0.31 ms worst case; visible rows only, bounded |

Known limit: at 80x24 the newest row is cut inside the harness marker; pass `--marker "Commit #97500"` there.

### Windows baseline (#1321)

Windows 11 Pro 26200, Intel i7-14700K, 24 GB, Git 2.53.0.windows.1, Defender real-time protection on; Native AOT win-x64 (22.6 MB), 120x40 under psmux, main @ aa6d8067, 2026-11-12. `scripts/measure.ps1` polls through psmux, which costs far more than tmux: its floor (a new session showing a line of `more.com`) is ~107 ms for cold start, and key latencies carry tens of ms of polling. Compare these numbers only with other `measure.ps1` runs, never with the Linux table above.

| Case | Result |
|---|---|
| Cold start to first rows, 5k / 100k commits (10 runs, two rounds) | median 251-281 / 228-233 ms, p95 290-466 / 253-259 ms; minus the ~107 ms harness floor, ~120-175 ms is Gitunia's, above the < 100 ms target; breakdown below (#1378) |
| `j` / `Ctrl-d` latency, 5k / 100k | median 35 / 40 ms, p95 85 / 78 ms; `Ctrl-d` median 30 / 28 ms |
| 200 queued `j` settle, 5k / 100k | 59 / 70 ms |
| Details step (`j` until the details pane shows the next commit), 5k / 100k | median 71 / 71 ms, p95 96 / 98 ms; 10 `j` in one burst 424 / 437 ms |
| Diff step (`j` until the diff pane shows the next commit's diff), 5k / 100k | median 76 / 74 ms, p95 96 / 87 ms (measured after the #1380 harness fix) |
| Working set, 5k / 100k (all loaded) | 48 / 85 MB (Windows working set, only loosely comparable with Linux RSS) |
| Idle CPU over 60 s after a 15 s settle, 5k repository: Gitunia process / its git children | 0.31% / 0.36% of one core (20 git processes in the window); children counted through a Job Object, which keeps the CPU time of exited processes |
| First `j` after 2 s idle vs 0.3 s after the previous key, by idle rate (#1379, 20 samples each, idle CPU of the app / its git children in the same run) | 5/s: median 171 / 55 ms, +116 ms (a second run: 167 / 44, +123 ms; 0.55% / 0.39%), over the +100 ms budget of "Idle output"; 8/s: 96 / 54 ms, +43 ms, p95 120 ms (0.42% / 0.36%); 10/s: 80 / 55 ms, +25 ms, p95 171 ms (0.60% / 0.42%). Windows idles at 8/s since #1379; the idle CPU differences are within run-to-run noise |
| One git process, spawn floor (`git --version`) | median 22 ms (Linux ~1 ms) |
| `git status --porcelain=v2 -z --branch`, 2,397-file checkout (a clone of this repository) | median 113 ms |
| Full refresh, the 3 processes of #1310 (`status`, `for-each-ref`, `worktree list`) one after the other | ~156 ms; the 5 s status poll alone is ~113 ms, ~2% of the interval |
| Same git timings with Defender's real-time scanning excluded for the repository folder | no measurable change (status 113 ms, refresh 163 ms): the cost is the process start of `git.exe`, which a folder exclusion does not touch, and repeated reads hit Defender's cache |
| Blame view (`measure.ps1 -Blame`, `gen-big-file-repo.sh` repository, 50k lines, 501 commits): open until first blamed rows (clock starts at the last key of `<space>gb`) | 363-389 ms over three runs |
| Blame view: `j` / `Ctrl-d` / `G` | median 75-79 / 75-80 ms (p95 176-202 / 87-97), `G` 70-86 ms; working set 69 MB |

Reading: process start is the cost, ~20 times Linux, so the per-action process counts of "Processes per action" matter most on Windows; a status-only refresh is one process and a full refresh about 0.16 s off the UI thread. Not measured: macOS. Harness faults fixed in #1380: the diff step keyed on a commit hash the Diff title no longer shows (`measure.sh` had the same check, fixed in #1390), and those steps then waited out their 10 s timeouts, about 200 s of nonstop polling at ~18 ms per psmux call that ran Windows out of ephemeral ports (TIME_WAIT); `-OnlyStart` exited 1 because the cleanup `kill-server` found the server already gone. Reproduce: `scripts/gen-big-repo.sh` and `gen-big-file-repo.sh` from Git Bash, `scripts/measure.ps1 [-Blame]`; idle CPU and the git timings used throwaway probes (a Job Object around the pane's gitunia process; `git` started 30 times per case after 3 warm-ups with Gitunia's environment), not kept in `scripts/`. Re-run this table after the refresh and spawn issues of this milestone land.

Cold start breakdown (#1378), from a throwaway build that wrote timestamps (process start time, `Main`, discovery done, shell built, first graph batch appended) next to `GIT_TRACE`, 5k repository under psmux, medians of 8-10 runs:

| Step | Time |
|---|---|
| Process start to `Main` | 30-43 ms in a psmux pane, against 25-38 ms (median ~36) for a whole `gitunia --version` started as a plain child process, so the pane start adds little or nothing measurable; explained below (#1393) |
| `Main` to discovery done (one `rev-parse` process; `git version` runs alongside) | 25-55 ms, serial in front of everything else (#1392); a later run with in-process timestamps (below, #1439) gave a median of 60 ms (43-70) including the process start |
| Discovery to shell built and started (Terminal.Gui, config, session) | ~7 ms; ~10.6 ms (7-19) in the later run below |
| Started to the graph `log` running (dispatch plus ~20 ms of git's own start) | ~31-38 ms |
| `log` running to the first rows appended | 44.5 ms before #1378, 12.3 ms after |
| `Main` to the first rows appended | 118.6 ms before, 98.1 ms after |

The first rows wait for the log and for its branch-tip read (`log --no-walk --all`, a second process). .NET starts processes one at a time on Windows, and about eight git reads start together when a tab opens, so the tip read queued behind the refs, status, stash and config reads (their `GIT_TRACE` lines land ~6 ms apart). Since #1378 the loader queues the log and the tip read before the metadata and sidebar reads (the processes start on pool threads, so it is the queue order, not a guarantee). `measure.ps1 -OnlyStart`, two rounds of 10: 5k 253-260 to 223-234 ms; 100k unchanged (243-264 ms in these runs; the 228-233 ms in the table above is an earlier run on the same machine), because there `git log --date-order` itself needs ~54 ms to its first bytes (all commits walked before the first row; ~23 ms without an order), so the tip read was not the critical path. Not a Windows-only cause: the same walk runs on Linux. The OSC 11 background query costs nothing measurable here (theme `auto` 239 ms against `dark` 236 ms), and the headless `--print-frame` (no Terminal.Gui, no psmux, plain process) already takes 251 ms, so the time goes to git and loading, not to the terminal.

Pre-`Main` time on Windows (#1393): it is the platform's process start, not Gitunia's startup work. Measured once (30 starts after 5 warm-ups, started from PowerShell with `Measure-Command`, so each number includes PowerShell's own spawn cost; same machine as the baseline, 2026-11-17, main @ c23e017b): `gitunia --version` (22.7 MB AOT) median 35.6 ms (min 25.4, p90 38.4); a byte-copy of it under another name 33.8 ms (no visible difference; a fresh copy is also a new file to Defender, so this says little about scan caching); `git.exe --version` 35.1 ms (min 26.5); `whoami.exe /?` (a small native executable) 22.9 ms (min 16.1). A 22.7 MB AOT binary therefore starts like `git.exe`, which every git read already pays; the small executable is ~12 ms faster, the upper bound of what image size, the NativeAOT runtime start and the `--version` path of `Main` cost together. The earlier ~25 ms for a plain start was its best case: the median is ~36 ms, so the 30-43 ms in a pane is about the plain start and any ConPTY or psmux share is inside the noise (no pane run was repeated here). Gitunia does not control the parent's `CreateProcess` work, which the process start time includes. Defender's real-time scan of a new image is part of every number and its exclusions need admin rights, so that share was not isolated. Binary size is the only lever found (`OptimizationPreference` is already `Speed`, `UseSystemResourceKeys` on); a `Size` build was not tried, and any gain is a guess below this measurement's ~13 ms spread (min to p90). No fix applies and nothing changes in the repository; the controllable startup cost is the serial steps after `Main`, measured next (#1439).

Serial steps after `Main` (#1439), measured with deterministic timestamps instead of timing rounds: a throwaway build (not committed) wrote UTC timestamps from `Main`, discovery, shell build, the open dispatch and the graph loader (first commit parsed, branch tips ready, first batch yielded) to a file, next to `GIT_TRACE2_EVENT` in directory mode (one file per git process, with its own start time and run time). 5k repository (`scripts/gen-big-repo.sh`), the real app in a private psmux pane, 12 runs after the build was warm, medians in ms from `Main` (same machine as the baseline, 2026-11-17, main @ e1a354d5; min to max in the spread column):

| Event | Median | Spread |
|---|---|---|
| First process start requested (version check, then log and tip) | 3.7 | 2.6-5.2 |
| `git --version` / graph `log` / `rev-parse` / tip read: git's first trace2 event | 34 / 37 / 43 / 42 | 27-55 |
| First commit parsed from the log | 51 | 42-66 |
| `rev-parse` run time (its start to its exit) | 18 | 12-20 |
| Discovery done (`Main` resumes) | 60 | 43-70 |
| First graph batch ready (tips read, first yield) | 60 | 49-284 (one outlier) |
| Shell built (`ShellComposition`: Terminal.Gui init, config, session), 10.6 after discovery | 68.5 | 55-83 |
| `OpenRepositoryCommand` dispatched (1.4 after the shell) | 69.9 | 56-85 |
| First metadata git process (`config --list`) running, 34.7 after the dispatch | 101 | 89-145 |

Figures in the reading are medians of per-run differences, so they can differ by 1-2 ms from the difference of two medians above (shell built minus discovery done is 8.5 from the table, 10.6 per run; metadata start minus dispatch 31 against 34.7). The timestamps do not reach the first rows appended: that endpoint (98.1 ms after #1378) and the ~28 ms between the dispatch and it (claim, first batch applied, first draw) were not broken down here, and the statements about the first rows below hold up to the dispatch. Reading: (1) The overlap of #1392 works: the log and the tip read run at the same time as `rev-parse` (their first events are within ~5 ms of each other), and the first batch is ready at the same moment discovery returns. (2) The remaining serial chain to the first rows is `rev-parse` (18 ms run) then the shell build (10.6 ms) then the dispatch; the first batch waits ~9.5 ms (median) for the UI to claim it. That is why #1392's timing rounds could not show a gain: the data was already ready, and what is left is ~10 ms inside harness noise of 25-100 ms. (3) The ~30 ms from asking .NET to start a git process (3.7 ms) to git's first trace2 event (34-43 ms) is of the order of the platform process start of #1393 (that one measures a whole `git --version` run); it is paid once per step on the chain (the log, then after the dispatch the metadata reads) and in-process work in front of it is negligible (3.7 ms from `Main` to the first request, of which ~1 ms is parsing, console detection and update leftovers). (4) .NET does not start the four early processes strictly one after another: their first events are 5-10 ms apart, not 34. The metadata reads after the dispatch need no overlap with the first rows (they start after the data is ready); the log runs on to ~134 ms (single observation of its exit time in the same runs) and is not the critical path either.

Decision (#1439): starting all tab reads at once or a cheaper discovery would not help, since the reads already overlap and discovery is a single ~18 ms process whose start is the platform cost. The one remaining overlap is the shell build with discovery, ~8-10 ms of the ~70 ms to the dispatch; it moves `Application.Init` in front of the discovery result, so the failure path (message and exit code on the normal screen) needs care. Done in #1450: `Main` starts discovery (and the version check) as a task, `TuiApplication.Run(Task<RepositoryLocation?>)` builds the shell and awaits the task just before `Start`; a discovery failure disposes the shell first, then `Main` prints the unchanged message and returns 1 (the frame-print path awaits it in `Main`). Throwaway timestamps (7 runs of the managed Release dll, not AOT, where the shell build takes about 300 ms): discovery had finished before the shell build ended in every run, so the dispatch no longer waits on discovery plus the shell build in series; not measured on AOT, where the gain is expected to be ~8-10 ms. Not tried: moving the version check behind discovery (its first event was ~9 ms ahead of `rev-parse` but is not on the chain).

Note: a Native AOT publish on Windows needs `vswhere.exe` on `PATH` (`C:\Program Files (x86)\Microsoft Visual Studio\Installer`), else the link step fails.

Discovery overlap (#1392): when a path is given on the command line (or `openCurrentDirectory` takes the current directory), `Main` starts the graph read (the capped log and its tip read, `GraphPrefetch` in `Gitunia.App/Loading/Graph/`) from that path before discovery runs, so the log's process start overlaps the `rev-parse` start. The read is safe to start early because `git -C <path> log` resolves the repository from the same path the discovery does and prints the same log as from the discovered working tree or git directory (subdirectory, linked worktree, bare repository, inside a git directory). Only the location discovery confirms can claim the running read, once; a failed discovery (or a failed version check) cancels it and kills git, an unclaimed read expires after 10 s, and a tab closed meanwhile cancels it through the claim. A restored session's own load of the same repository may claim it first, with the same rows. The `--print-frame` path starts none. A smoke run under `GIT_TRACE2_EVENT` shows the log process starting before the `rev-parse`. Measured with `measure.ps1 -OnlyStart` (10 runs, medians, base then branch, two rounds, same machine as the baseline above): 5k 248.8 / 234.5 ms against 226.7 / 237.6 ms, 100k 277.9 / 277.7 ms against 247.9 / 321.2 ms. The harness noise (p95 250-345 ms) is larger than the effect: round one showed ~22-30 ms, round two none, so a gain of one process start is not demonstrated (.NET serializes process starts on Windows, and the tip read and `rev-parse` start next to the log). The overlap is kept because it cannot cost a process and the ordering is verified, not because the number moved (the per-step breakdown is under "Serial steps after `Main`" below, #1439).

## Blame and file history (#1125)

Measured on Linux (Release build of the git readers and view code, JIT, one machine) with two throwaway repos: `scripts/gen-big-file-repo.sh` (`big.txt`, 50,000 lines, 501 commits) and `scripts/gen-big-repo.sh` (100,000 commits). No blame or file-history budget existed; the bar used was the graph's: the lines visible at once, the first blamed rows within a frame or two, a frame build far under 16 ms, everything off the UI thread. These numbers are the baseline for later changes.

Repeat: `scripts/gen-big-file-repo.sh` and `scripts/gen-big-repo.sh`, then by hand `time git -C <bigfile repo> blame --incremental big.txt >/dev/null` (once with `GIT_CONFIG_GLOBAL=/dev/null`) and `time git -C <big-100000> log --follow -n 1000 --name-status -- src/file5.txt >/dev/null`. The in-process numbers come from a throwaway xunit test (not committed): 4 runs of `BlameReader.ReadContentAsync` plus `BlameAsync` (timing the first chunk and the end), 3 runs of `FileHistoryReader.ReadAsync(.., "HEAD", "src/file5.txt", 1000)`, 3 x 1000 `BlameFrameBuilder.Build` calls (120x40, cursor moving) and 3 `BlameSearch.Find` calls over a synthetic 50k-line `BlameData` with 501 commits; values are single runs or ranges over those runs, not medians. File history of 903 entries is the whole history of that file (below the 1000 limit).

| Case | Result |
|---|---|
| Blame, 50k-line file: read the lines (working tree) | 1-6 ms, so the lines show at once |
| Blame: first blamed chunk | ~10 ms (20 ms cold) |
| Blame: all 50,000 lines blamed (git plus streaming parser, 6.5 MB of output) | ~190 ms; git alone ~200 ms, so the parser adds nothing visible; 0-27 MB allocated per run (noisy, one thread's counter) |
| Blame view: one frame build while scrolling (120x40, 50k lines) | ~0.1 ms (visible rows only) |
| Blame view: data held (50k lines of text, commit per line, original line numbers) | ~7 MB |
| Blame search `/` over 50k lines (text, author, subject; whole file scanned, off the UI thread) | 9-12 ms |
| File history, 100k-commit repository, file with 903 commits (`log --follow`, limit 1000) | ~0.5 s, off the UI thread |
| File history, 100k commits, path without history | ~0.17 s |

No hot spot was found, so no code changed. Caveat: with `diff.algorithm = histogram` in the owner's global git config, `git blame --incremental` of the same 50k-line file took ~7.9 s against ~0.2 s with the config ignored. Gitunia respects the user's config and the view stays usable meanwhile (lines first, commits as git finds them). Decision (#1136, owner): keep the default, no `diff.algorithm` override; the footer shows `blaming N%` while git runs (tested) and the user guide names the effect. Registered: the end-to-end AOT measurement as #1137. Not measured there: Windows, macOS, the AOT binary end to end. The AOT run is below.

### Blame view, AOT binary under tmux (#1137)

Linux, Native AOT Release build (17.7 MB), tmux 120x40, `scripts/gen-big-file-repo.sh` repo (`big.txt`, 50,000 lines, 501 commits), the blame arguments of #1125 (before #1136 changes them; this is the baseline). Repeat: `scripts/measure.sh <binary> <bigfile repo> --blame` (focuses the details pane, opens the blame of `big.txt` with `<space>gb`, then times `j` x20, `Ctrl-d` x20 and `G` until the frame changes; RSS of the process at the end). Three runs (one with a 5-run cold start, two with 3); same harness caveats as the other cases (tmux poll adds ~1-3 ms per sample).

| Case | Result |
|---|---|
| `<space>gb` until the first blamed rows (hash column filled) | 228-304 ms |
| `j` in the blame view | median 39-40 ms, p95 55-62 ms in two runs; 15-22 ms median in the first run (same binary and repo; repeat after #1136) |
| `Ctrl-d` (page) | median 29-44 ms, p95 40-56 ms |
| `G` (jump to line 50,000) | 24-71 ms |
| RSS with the view open | 70-73 MB (50 MB for the same repo in the graph view) |
| Cold start of the same repo (for scale) | median 76-98 ms |

Reading: the view is usable at once (first rows ~0.25-0.3 s, of which git's blame of the whole file is ~0.2 s, see above) and keys land within about two frames. Key latency is higher than the graph's `j` (~20 ms) (the poll itself adds a full-frame capture per sample, the cause in the view was not investigated); the numbers vary between runs by 2x, so treat them as order of magnitude. The view holds ~20 MB more RSS than the graph (not broken down; the 50 MB figure is from an earlier run of this same case on the same repo with the blame view not yet open). Not measured: macOS. Windows: "Windows baseline" above (`measure.ps1 -Blame`, #1321).

## Idle CPU (#909)

Cause: Terminal.Gui 2.5.0 runs its main loop unconditionally, `Application.MaximumIterationsPerSecond` times a second, each ending in `Task.Delay(..).Wait()` (a wakeup of the timer thread, a pool worker and the main thread, plus a size query and a draw check), and its input thread polls every 20 ms. The poller, the 2 s fingerprint and the UI timers are small next to this. Idle CPU is about proportional to the rate (measured at 100/s to 10/s; Linux, AOT, 5000-commit repository, 8 refs, 45 s windows, whole process, threads summed from `/proc/<pid>/task/*/stat`): 100/s 2.56%, 50/s 1.44%, 25/s 1.04%, 10/s 0.91%; 230-390 voluntary context switches per second on each of five threads at 100/s. The rate stays 100/s while working for key latency (the default 25/s gave ~34 ms, `docs/internal/history/decisions.md`).

Fix: `IterationRateGovernor` keeps 100/s while the user is working and for 2 s after the last key, mouse event or paste, and drops to 25/s on an untouched screen on Linux and macOS, 8/s on Windows (50/s until #1209, 5/s until #1218, see "Idle output"); the first input after an idle spell is handled by one slower iteration, then the rate is back at 100/s.

| Case (AOT, 5000-commit repository, 60 s idle after a 15 s settle, whole process, `git status` children excluded) | Before | After |
|---|---|---|
| Idle CPU, 3 runs before / 2 after | 2.25, 2.35, 2.58% (median 2.35%) | 1.45, 1.63% |
| RSS | ~46 MB | ~46-47 MB |
| `j` after a 3 s pause (20 samples per round, two rounds, tmux poll included) | median 17.6 / 23.1 ms | median 26.8 / 32.4 ms (about +9 ms) |
| `j` 0.3 s after the previous key (same harness) | median 22.3 / 24.1 ms | median 22.9 / 19.3 ms (unchanged) |

With the `git status` children (~1%) the whole app idles at about 2.5%, so the ~2% bar is met for the Gitunia process alone, not for the total. Not measured: the latency of an automatic refresh or reload that finishes while the screen is idle (its redraw waits for the next iteration: at most ~20 ms at 50/s, up to ~40 ms at the 25/s idle rate since #1218, ~125 ms at Windows' 8/s), and macOS (Windows: "Windows baseline" above). Going lower costs first-key latency in proportion (25/s idle: ~1.0% but about +30 ms); a loop without idle wakeups needs a change inside Terminal.Gui (blocking wait on input and timers). Reproduce: sum fields 14+15 of every `/proc/<pid>/task/*/stat` twice, 60 s apart, in a private tmux.

## Idle output (#1207)

Check for the sibling project's pattern (Geeratya issue #744) (full-frame repaints at idle). Method: AOT build, 120x36 pty via `script`, private `XDG_STATE_HOME`/`XDG_CONFIG_HOME`, throwaway 3-commit repo, 14 s run, the 4 s startup capture subtracted. Counts of `ESC[1;1H` (cursor home) and `ESC[?25l` (cursor hide).

| Idle 10 s | Result |
|---|---|
| Frames with cell content | 0 |
| `ESC[1;1H ESC[?25l` pairs | 473 (~47/s, one per main-loop iteration at the 50/s idle rate) |
| Bytes | 5676 (28352 minus 22676 of the 4 s run; ~570 B/s, exactly 473 pairs of 12 bytes) |
| Mouse modes | `?1003h` (any-event) and `?1006h` once at start; no `?1002h` |

So it only partly reproduces: no full-frame repaint, but the 1 frame/s bar is not met. Cause: Terminal.Gui 2.5.0 writes cursor-home plus cursor-hide on every iteration even when nothing is dirty. `Console.SetOut` with a filter that drops repeated pairs had no effect (the pairs kept arriving: the driver does not write through `Console.Out`, see the spy-writer result below), so the fix needs a hook Terminal.Gui does not currently offer; see the next paragraph. `?1003h` is set by Terminal.Gui for mouse support; Gitunia has no hover feature, but the mode cannot be changed without the same hook. Not measured: the terminal CPU comparison (Ghostty vs Foot, needs a graphical session) and whether mouse moves cause repaints. The `docs/architecture.md` pitfall note and the `?1002h` switch stay with #1209, which remains open (needs-owner) because the cause cannot be fixed from Gitunia.

#1209 tried the hooks Terminal.Gui 2.5.0 offers and found none that reaches the output (AOT build, same capture method; a plain `Window` with no Gitunia code shows the same: 94 cursor-homes in 4 s at the default 25 iterations/s). The writes come from the per-iteration cursor update (`ApplicationNavigation.UpdateCursor`, documented as "called once per main loop iteration"), which ends in the driver's `IOutput`.

- `Console.SetOut` before `Init` is bypassed (a spy writer got no calls while the pty received the sequences), so the driver writes to its own stream.
- `IComponentFactory`/`IOutput` are public, but `Application.Init(name)` does not consult `DriverRegistry`: `Init("custom")` throws "Unknown driver name", and re-registering `ansi`/`dotnet` with a subclassed `AnsiComponentFactory`/`NetComponentFactory` whose `CreateOutput` wraps the outputis never called.
- `ApplicationImpl`, the only type that takes an `IComponentFactory`, is internal; `Application.Create` accepts only an `ITimeProvider`; `IApplication.Driver` has no setter.

So a decorating `IOutput` cannot be installed without reflection (not AOT-safe) or replacing the process's stdout at file-descriptor level (platform-specific, and the driver queries the terminal size on it). Options left: a Terminal.Gui change (idle cursor update skipped when the cursor is unchanged, or a public factory hook), or a lower idle iteration rate, which costs first-key latency (see "Idle CPU").

#1209 (owner decision: lower the idle rate as a stopgap). `IdleIterationsPerSecond` (`TerminalHost`) went from 50 to 5. Same method as above (AOT, 120x36 `script`, 10 s window, 3-commit throwaway repo), plus first key after idle: `j`/`k` alternating every 3.3 s of idle (past the 2 s `IdleAfter`), 25 samples, private tmux, time until the captured pane changes (tmux poll included):

| Idle rate | Cursor-home+hide pairs / 10 s | Bytes / 10 s | First key after idle (median / p95 / max) |
|---|---|---|---|
| 50/s (before) | 513 | 6156 | 31 / 47 / 51 ms |
| 10/s | 100 | 1200 | 94 / 106 / 119 ms |
| 5/s (chosen) | 51 | 612 | 102 / 127 / 138 ms |
| 2/s | 51 | 678 | 204 / 219 / 233 ms |

Idle writes drop about 10x (513 to 51 pairs, ~61 B/s). Below 5/s the writes do not fall (51 pairs at 2/s too; possibly the input thread or a Terminal.Gui timer still drives the loop, not investigated) while latency doubles, so 5/s is the floor. Cost: the first key after 2 s of idle waits up to ~200 ms for the slow iteration, median +71 ms, worst sample +87 ms, inside the +100 ms budget; later keys are back at 100/s. The 31 ms at 50/s is not comparable with the +9 ms in the #909 table (different pause, repository and harness). Idle CPU at 5/s was not measured on Linux (Windows: "Windows baseline"). Background results (refresh, watcher, async operation completion) shown on an idle screen can wait up to ~200 ms for the next iteration; not measured. The bar of 1 frame/s is still not met (the fix is skipping the cursor update upstream, see the follow-up). `?1003h` against `?1002h`: at idle there is no mouse input, so the mode changes no output; it only adds reports (and wakeups) while the mouse moves over the window, which this measurement does not cover, and it still cannot be changed (same blocked hook). Windows idles at 8/s instead (#1379): at 5/s its first key after idle paid ~+120 ms, over the budget; see "Windows baseline".

#1218 (Terminal.Gui 2.6.0, "Skip UpdateCursor writes when the cursor is unchanged", tui-cs/Terminal.Gui#5773): the per-iteration cursor home + hide is gone. Same capture method with a Debug (JIT) build, because the machine has no C toolchain for the AOT publish: 14 s run, private XDG dirs, 3-commit throwaway repo, startup included (not subtracted), 120x36 `script`. At the 5/s idle rate 9 cursor-homes and 5 hides in 14 s (51 pairs per 10 s on 2.5.0); at 25/s 11 and 6 (about 1,300 pairs per 10 s would be expected on 2.5.0). The remaining few are startup and the first-input redraw. The 1 frame/s bar is met at any rate, so the output reason for 5/s is gone and `IdleRate` on Linux and macOS went 5 to 25 (assumed idle CPU ~1.0% and first key ~+30 ms from "Idle CPU": those figures are from the 2.5.0 measurement and were not repeated on 2.6.0; 25/s and not the active 100/s to keep idle wakeups low). Windows stays at 8/s (not measured at a higher rate). `?1003h` against `?1002h` is still a Terminal.Gui setting that Gitunia cannot change.

## Many tabs

Only the active tab loads (lazy restore); a visited small tab adds ~0.5-1 MB. Background tabs get their dirty/ahead/behind markers from `BackgroundStatusPoller`: `git status` only, one tab at a time, once at start and then every 30 s, with no graph, refs or watchers loaded. An idle preload would only add memory and processes, so none is done.

## Background work (#993)

Polls of hidden tabs, the worktree overview, commit and diff prefetch and issue-link reads run through `BackgroundWork`: at most 8 at once (`DefaultLimit`, `Gitunia.App/Background/`), the rest wait. Each job runs its reads one after the other, so this also caps the processes background work can start at 8. User effects and the load of the shown tab bypass it. Measured on the 5000-commit repository (`scripts/measure.sh`, AOT, 120x40, two alternating rounds of main and the #993 branch): cold start 59-62 ms vs 60-68 ms, `j` key latency median 15-24 ms vs 17 ms, page scroll 17-23 ms vs 17 ms, RSS 52-53 MB both; the differences are inside the run-to-run noise of the harness. The queue only waits when more than 8 jobs overlap, which a single user's navigation does not reach.

## Shell state (#970)

Key mode, status messages, the confirm dialog and the output box are `AppState.Shell`, so a mode switch or a status message is now a dispatched command and raises `Dispatcher.Changed` (before, a mode switch only redrew the bar). Measured on the 5000-commit repository (`scripts/measure.sh`, AOT, 120x40, two alternating rounds of main and the #970 branch): cold start 71 and 58 ms vs 56 and 58 ms, `j` key latency median 16.5 and 15.7 ms vs 16.5 and 16.6 ms, page scroll 16.8 and 16.6 ms vs 16.4 and 16.7 ms, RSS 51-53 MB both; inside the run-to-run noise of the harness.

## Bounded memory

`EffectRunner` keeps the 5 most recently used loaded tabs (`DefaultWarmTabLimit`, the active one included). A tab beyond that, not running an operation, drops its session and goes back to pending; cursor, scroll and selected commit live in the workspace state and are restored by the background reload (graph search and diff position are lost). With 12 tabs of 20,000 commits, RSS after visiting all fell from ~125 MB to ~98 MB; going back to an evicted tab costs a reload (~100 ms), a recent tab stays instant. Memory is about 5 tabs x size, not the sum.

## Processes per action (#1310)

A process start costs about 1 ms on Linux and tens of ms on Windows (Defender scans each one), so the number of git processes per action is what to keep low. Counted with `GitRunner.StartedCount` in tests (the "after" column is asserted; the "before" column is the call list of the previous code, not a timed run):

| Action | Before | After |
|---|---|---|
| Status-only refresh (5 s tick, own stage) | 1 (+ operation-file reads, no process) | 1 |
| Refresh with HEAD or refs changed, or a manual one | 5 (`symbolic-ref`, `rev-parse`, `for-each-ref`, `worktree list`, `status`) | 3 |
| Diff prefetch of one neighbour | 2 (`rev-list --parents`, diff) | 1 (`show --first-parent`) |
| Graph rows copied per status-only refresh | all rows (a 100k graph is ~800 KB on the large object heap) | none |

Second part (#1341), asserted in tests the same way:

| Action | Before | After |
|---|---|---|
| Fetch, pull or push with `GIT_SSH_COMMAND` unset | 2 (`config --get core.sshCommand`, the command) | 1 while the configuration is unchanged |
| Repository open | 2 (`rev-parse`, `rev-parse --show-toplevel`) | 1 (`--show-toplevel` is the last argument; in a bare repository or a git directory rev-parse prints the rest, then fails, and the failure carries that stdout) |
| Commit details of one commit (prefetch of one neighbour) | 2 (`log -1`, `diff-tree`) | 1 (`show --first-parent --raw -z`) |

The `core.sshCommand` value is cached per git directory (`SshConfigCache`) together with the text of the repository, worktree and user-level config files; any difference, an include directive, a `GIT_CONFIG_*` variable or 30 seconds (the system-level file is not read) ends the entry, so a config edit between two calls is never missed.

## Polling and watching

Cadence and the opt-in watching budget are specified in `docs/git-layer.md`, "Refresh". Cost: one `git status` read (~54 ms on a 1276-file checkout) per 5 s, about 1% of a core while the tab is active, nothing for a hidden tab; a repository whose status takes 2 s polls every 10 s (~20%, the back-off caps growth). Measured on Linux (#894, AOT build, 60 s idle after a 15 s settle, private tmux, CPU ticks from `/proc/<pid>/stat`, the Gitunia process only; the `git status` children add ~1% on top; reproduce with a clone of `scripts/gen-big-repo.sh 5000` plus `git update-ref --stdin` creating the refs, a published binary in a private tmux, and two reads of fields 14+15 of `/proc/<pid>/stat` 60 s apart): the fingerprint on a throwaway clone of the 5000-commit repository with 8,000 loose refs (5,000 branches, 3,000 tags) takes ~13 ms median (8-50 ms) against 0.1 ms with 8 refs (warm file cache; packed refs are one file and cheaper). Idle CPU of the whole app with the poller running is ~2.8% of a core with 8 refs and ~3.4% with 8,000 loose refs, so the fingerprint adds ~0.6% (the 50 ms maximum is a single spike in 30 timed runs after one warm-up, not a cold start); RSS 49 vs 64 MB. That ~2.4-2.8% baseline was above the ~2% bar set in #894; #909 found the cause and fixed it, see "Idle CPU" below. Per-group hashing (#1308) enumerates the same files per tick, minus other worktrees' index and logs, so the tick costs no more; Gitunia's own refreshes (stage, commit, manual) add one such read each, not measured separately. Ignore-aware watching starts in ~2 ms against ~48 ms recursive and registers ~900 of ~9,900 directories off-thread in ~333 ms; the per-tab cap is 2048 directories or a quarter of `fs.inotify.max_user_watches`, whichever is less (one inotify instance for all tabs since #1572), then the watcher falls back to polling.

## Soft row limit (#515)

A tab loads its newest 100,000 commits (`GraphLoader.DefaultSoftRowLimit`); the rest loads on demand (`docs/git-layer.md`, "Refresh"). On a 1,000,000-commit log: newest rows on screen ~620 ms either way, RSS ~76 MB instead of ~390 MB, ~394 MB after `G` loads the rest (~10 s). `git log --topo-order` of the whole log alone takes ~1.9 s. The "continues below" row holds no commit; `GraphListSource.CommitIndexOf` gives `graph.Count` for it and consumers bounds-check.

## Files tab (commit tree)

Measured on Linux with the AOT binary (`--print-frame 120x36 --tab files`, one commit with 100 000 files in 20 x 50 x 100 directories): `ls-tree -r -z --long` alone 0.21 s, the whole frame (process start, read, parse, model, rows, render) 0.60 s. The tree is shown as "Loading..." meanwhile and the UI never waits. A filter walks every file once per keystroke: the worst case (a one-letter filter that matches all 100 000 files and their directories, 201 020 rows) took 72 ms in `Rows` plus 16 ms to build the pane rows in a Debug build (JIT), so a keystroke stays near 0.1 s; rows are not built lazily. Lazy per-directory loading was not needed at this size; revisit it if a 1M-file monorepo shows up.

## Conflict editor (#742)

The full-screen conflict editor (#742) works on the whole file. Measured with a throwaway xunit test (not committed; Release build of the Tui tests, JIT, this machine) on a 4,600-line file with 100 conflicts: opening it (alignment rows, result buffer, formats) 4 ms once; a frame of a 160 x 50 terminal 0.7 ms (only the visible rows are built and compared; mean of 500); a key typed into the result 0.05 ms (the line diff that keeps the conflict regions in step is linear in the file, 4,600 string comparisons plus a copy of the line list); a pick (with its undo snapshot, a copy of the line list too) 0.04 ms. The undo stack keeps at most 100 snapshots of the line list (references to shared strings), so about 4 MB at that size.

## Memory and allocations (#1318)

Not benchmarked (run-time rules forbid A/B rounds per issue); the figures below are counted from the code, not timed. The Files-tab tree cache keeps at most 4 trees and at most `CommitTreeStore.CacheFileBudget` (250,000) files across them, the tree just loaded always stays: four 100k-file trees were up to 400k nodes per tab, now 2 trees (test: three 100k-file trees leave the oldest evicted). Hash search (`ObjectId.StartsWith`) compares nibbles in place: no 40-char string (about 100 bytes) per row, so ~10 MB less garbage per search over 100k commits. The log parser's `Intern` decodes into a stack buffer and looks up through `GetAlternateLookup<ReadOnlySpan<char>>`, so a name or email seen before allocates nothing (before: one string per record for each of the two fields). Done in #1347 (counted from the code, not timed): decoration parts are walked as spans instead of `Split` (no `string[]` and no per-part copy that is cut down to a name), and `GraphEntry` reads its id from `GraphRow` instead of storing it twice (an `ObjectId` is 20 bytes plus padding, about 4 MB per 100k commits). Counted in #1359 (allocated bytes, 100k items, not timed): `PathTree.Rows` over 100k five-level paths allocated 33.1 MB with a substring per component and 19.1 MB with span lookups (done, test `GivenHundredThousandPaths_WhenBuilt_ThenNoSubstringIsMadePerKnownFolder`). Not done, no gain: a shared intern table saves 17 KB of 36 MB per 100k-commit parse (50 distinct authors); `WorkingTreeState.SameContent` allocates 40 bytes, `SelectedEntry` about 24 KB per call (a linear scan, not memory), `Reconcile` 3-4 MB for 100k entries, mostly the lists themselves.
