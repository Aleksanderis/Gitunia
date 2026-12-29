# Gitunia user guide

## Install

Needs `git` 2.43 or newer on your `PATH`. Any terminal works. Truecolor looks best.

One line, installs the latest release and updates it when run again. Downloads are retried a few times if one fails.

**Linux (x64, arm64):**

```sh
curl -fsSL https://raw.githubusercontent.com/Aleksanderis/Gitunia/main/scripts/install.sh | sh
```

It puts the binary in `~/.local/bin` (no root), so `gitunia update` can replace it itself; add that folder to your `PATH` if it is not there (the script tells you). The native package (apt or dnf, needs root or sudo) is opt-in with `GITUNIA_METHOD=package`; on a pacman system that changes nothing and names the AUR packages. If another `gitunia` (for example the package) is already on your `PATH`, the script names it and how to remove it, so you do not end up with two copies by surprise. Every download is checked against its `.sha256`. Options are environment variables on the `sh` side of the pipe: `curl -fsSL <url> | GITUNIA_METHOD=package sh` installs the release package instead, `GITUNIA_INSTALL_DIR` sets its folder, `GITUNIA_FORCE=1` reinstalls. The checksum comes from the same release, so it catches a damaged download, not a compromised release. The Linux builds need glibc (not Alpine); releases up to v0.22.0 may fail on x64 CPUs without AVX2 with `CPU ISA level is lower than required` (#1559); such a copy cannot run `gitunia update`, so re-run the install command above (or install the newer package). Read the script first if you prefer: `scripts/install.sh`.

**Windows (PowerShell):**

```powershell
irm https://raw.githubusercontent.com/Aleksanderis/Gitunia/main/scripts/install.ps1 | iex
```

It installs the x64 or arm64 `gitunia.exe`, matching your Windows (`GITUNIA_ARCH` overrides), to `%LOCALAPPDATA%\Gitunia`, adds it to your user `PATH` (no admin rights) and updates when run again. Set options first, in the same PowerShell session: `$env:GITUNIA_FORCE = '1'; irm <url> | iex` (also `GITUNIA_INSTALL_DIR` and `GITUNIA_NO_PATH`).

Other ways:

- **Package (linux-x64, linux-arm64):** `sudo apt install ./gitunia_<version>_amd64.deb` (`_arm64.deb` on arm64) or `sudo dnf install ./gitunia-<version>-1.x86_64.rpm` (`.aarch64.rpm` on arm64). Installs `/usr/bin/gitunia`.
- **Windows (winget):** `winget install Gitunia.Gitunia` puts `gitunia` on your `PATH`. The binary is unsigned, so SmartScreen may warn at first. Available once its winget-pkgs submission is approved.
- **Archive (linux-x64, linux-arm64, win-x64, win-arm64):** unpack and put `gitunia` on your `PATH`. Check the download with the `.sha256` file.
- **Homebrew (macOS Apple silicon, Linux x64 and arm64):** `brew install aleksanderis/tap/gitunia` (or `brew tap aleksanderis/tap` once, then `brew install gitunia`). The macOS binary is not signed or notarised: if macOS blocks it, run `xattr -d com.apple.quarantine "$(which gitunia)"`. Available once the first release is published and the tap exists.
- **macOS archive (osx-arm64, Apple silicon):** unpack and put `gitunia` on your `PATH`. It should work but is not fully tested yet, and it is unsigned, so Gatekeeper asks you to allow it (System Settings, Privacy & Security).
- **Arch Linux / Omarchy (AUR, maintained by the community):** `yay -S gitunia-bin` (release binary) or `yay -S gitunia` (built from source); `paru` works the same way. Update with your AUR helper (`yay -Syu`). If you have the old `gitunia` package from our release page, which is no longer published, remove it first (`sudo pacman -R gitunia`). The archive above also works: put `gitunia` in `~/.local/bin`.
- **Source:**
  - Prerequisites: the .NET SDK from `global.json` and the Native AOT prerequisites.
    - Linux (Debian/Ubuntu): `clang` and `zlib1g-dev`.
    - Arch: `sudo pacman -S --needed git clang zlib dotnet-sdk`.
    - Windows: "Desktop development with C++".
  - Build: `dotnet publish src/Gitunia.Tui -c Release -o publish`.
  - Run: `publish/gitunia`.

## Update

`gitunia update` compares your version with the latest release and updates it, whichever way you installed:

- **Installed by the install script** (`~/.local/bin`, `%LOCALAPPDATA%\Gitunia`): it downloads the release archive for your system, checks it against the release's `.sha256` file, runs the new binary with `--version`, and only then replaces the old one. If any step fails, nothing is changed and the command prints the archive address and the manual steps. On Windows it needs no PowerShell: the binary downloads the archive itself and renames the running `gitunia.exe` aside (the leftover `gitunia.exe.old` is removed the next time Gitunia starts). It follows your system proxy settings.
- **Installed by a package manager** (Homebrew, winget, `.deb`, `.rpm`, pacman): it prints the command to run (`brew upgrade gitunia`, `winget upgrade Gitunia.Gitunia`, the install script with `GITUNIA_METHOD=package` for `.deb` and `.rpm`, or your AUR helper such as `yay -Syu` for pacman) and changes nothing, so root-owned files are never touched. For `.deb` and `.rpm` it also shows how to switch to the self-updating install: remove the package (`sudo apt remove gitunia` or `sudo dnf remove gitunia`), then run the install script. Our old Arch package (up to 0.28.1) still names the install script with `GITUNIA_METHOD=package`; on a pacman system that names the AUR packages and, when a `gitunia` package is installed, how to remove it (`sudo pacman -R gitunia`). If a self-updating copy already exists in `~/.local/bin` (marker `script`) while a package copy runs, `gitunia update` names that copy first and gives the remove command (`gitunia` or `gitunia-bin` for pacman) and `hash -r` (or a new terminal) instead of the switch steps.
- **Anything else** (a development build, an archive you unpacked yourself): it prints where to download the release and does not replace the binary.

`gitunia update --check` only reports: exit code 0 when you are up to date, 10 when a newer release exists, 1 when the check failed (no network, no release, or a pacman copy built from source without a version). The check reads GitHub's latest-release page; no token, account or machine id is sent, only the `User-Agent` (`gitunia/<version>`). Behind a corporate proxy that asks for Windows or Kerberos sign-in, your signed-in user's credentials go to the proxy, as for any program that follows the system proxy. `GITUNIA_RELEASE_URL` points `update` at another release JSON (tests, mirrors); the archive and its checksum then come from the same place, so it is no authenticity check.

The install scripts write a one-line marker file `gitunia.install-source` next to the binary; it is how `update` knows a script installed that copy. A copy without the marker is still recognised in the script's default folder (`~/.local/bin`, `%LOCALAPPDATA%\Gitunia`) and, for the package managers, by its path (for example `/usr/bin` or Homebrew's prefix); a script install in another folder needs the install script run once more (`GITUNIA_FORCE=1` for a current version) to get the marker.

`gitunia update` is always the update command, so a repository folder named `update` is opened with `gitunia ./update`.

### Update hint

Gitunia looks for a newer release in the background, at most once a day (the answer is kept in `update-check.json` in the state directory, the only file the check writes), and then the status bar says, after the position, `Gitunia 0.9.0 available: gitunia update` (`brew upgrade gitunia` or `winget upgrade Gitunia.Gitunia` for those installs; the shorter `Gitunia 0.9.0 available` when there is less room, on a narrow terminal or beside a message, and nothing when even that does not fit whole). It starts about a second after the first frame, so it never slows startup, and a failed check (offline, no answer) shows nothing and is not tried again before the next day. Only the `User-Agent` is sent, as for `gitunia update`; development builds never check. Turn it off with `Check for updates` in Settings (`<space>,`, Updates), `"updateCheck": false` in `config.json`, or by setting the `GITUNIA_NO_UPDATE_CHECK` environment variable to any value (`GITUNIA_RELEASE_URL` applies here too).

## Start and open a repository

- `gitunia` restores your last session, or shows the repository picker.
- `gitunia <path>` opens a repository in a tab. A subfolder resolves to its root.
- `gitunia --single` opens only the repository you are in (the picker outside one); `gitunia --single <path>` or `gitunia <path> --single` only that one. The saved session is neither loaded nor overwritten, so your tabs, recents and pins stay as they were and are not shown in this run. Commit drafts of this run are not kept (`q` warns once).
- One repository per start: in Settings (`<space>,`, Repositories) turn `Reload last session on startup` off and `Open the current working directory on startup` on (`"reloadSession": false`, `"openCurrentDirectory": true` in `config.json`). `gitunia` then opens the repository you are in, or the picker outside one. Recent and pinned repositories stay; the tabs and commit drafts of the last run are not brought back. Both apply at the next start. Each setting also works alone.
- `Ctrl-t` opens the picker: type to filter or type a path, `Enter` opens, `Esc` closes.
- Picker keys: `Alt-c` clone, `Alt-i` init, `Alt-p` pin, `Alt-d` forget.
- Tabs: `L` / `H` (Shift-l / Shift-h, or `gt` / `gT`), `Alt-1`..`Alt-9`, `Ctrl-w c` closes. `<space>o <` / `<space>o>` move the active tab one place left or right (`2<space>o>` moves two); with the mouse, press a tab and drag it along the row (`Esc` or releasing outside the row cancels). A plain click still switches. The order is kept in the session.
- Arrow keys work like the vim keys everywhere: `↓` `↑` like `j` `k`, `←` `→` like `h` `l` (fold, expand, sideways scroll), `Ctrl` + arrow like `Ctrl-h/j/k/l` (move between panes; hints write the eight as `Ctrl-hjkl/←↓↑→`) and `Ctrl-w` + arrow like `Ctrl-w h/j/k/l`. Hints show both, as in `j/k/↓/↑` (`v`/`^`/`<`/`>` on an ASCII terminal).
- The status bar is one row: the mode, position and messages on the left, key hints on the right, ending in `q quit`, `: commands`, `? help`. A wider terminal shows more hints; one that does not fit is left out whole.
- Lost? `?` shows the basic keys to start with (`m` there opens every key of the current view), `:` opens the command palette, `q` quits.

## The screen

- Sidebar (branches, remotes, tags, stashes, worktrees), commit graph, detail pane (Details, Changes, Files).
- `Tab` or `Ctrl-w h/j/k/l` (or `Ctrl-w` + arrow) moves between panes. `<space>z` zooms one.
- `<space>s` toggles the Changes view. While the worktree has changes, the history also has an `Uncommitted changes` row above the commits with the staged and unstaged counts: `Enter` or a double-click on it opens the Changes view, and `Esc` there returns to it. To hide the row, turn `Uncommitted changes row` off in Settings (`<space>,`, Appearance; `"showUncommittedRow": false` in `config.json`).
- In the Changes view `<space>i` on an untracked file or folder offers the lines to add to `.gitignore` (this path, its extension, its folder) and shows each before you pick one with a key; the file leaves the list at once.

| Key | Does |
|---|---|
| `?` | Basic keys; `m` there: all keys of the focused view |
| `:` or `Ctrl-p` | Command palette |
| `<space>,` | Settings and full key reference |
| `<space>*` | Cycle command level (hides rarer commands) |
| `q` | Close overlay or quit |

Full table: [keymap.md](keymap.md). To rebind: [customising-keys.md](customising-keys.md).

## Everyday tasks

- **Browse:** `Enter` focuses details, `]` / `[` cycle tabs, `<space>h` jumps to HEAD, `/` searches.
- **Read a diff:** `Enter` on a file, `]c` / `[c` jump hunks. `<space>vs` side-by-side.
- **Commit:** `<space>s`, stage with `<space>a` (file, hunk or selected lines), message `<space>c`, commit `Ctrl-g`, `Alt-a` amend.
- **Conflicts:** while files are conflicted the history's top row reads `Conflicts in N files`: `Enter` or a click on it opens the conflict editor. From anywhere else `<space>gr` does (the yellow row above the status bar names it), and so does `Enter` on a `!` file in the Changes view. In the editor the status bar shows the main keys (click one to run it), `<space>.` lists every action and `?` all its keys; `<space>R` puts the conflict markers back.
- **Deleted files in conflict:** when one side deleted a file and the other changed it, the same keys ask what to do: `k` keeps the file, `d` deletes it. The diff shows what the other side changed. No merge tool is started.
- **Conflicts from your own changes:** a stash pop, or a rebase or pull with autostash, can leave conflicts with no operation to abort. `<space>d` on a conflicted file in the Changes view then offers `Enter` to resolve it or `d` to discard your changes to that one file (the committed version comes back, or what you had staged before; the dialog says which, and whether a stash still holds your changes; the stash is never dropped).
- **Writing text:** the commit box, the reword box and the conflict result are the same editor: click and drag to select, `Ctrl-c`, `Ctrl-x` and `Ctrl-v` for the clipboard, `u` in Normal mode takes back a whole typing session. One-line fields (prompts, filters, searches) select with `Shift` or with the mouse (click, drag, double-click a word) and take the same clipboard keys; a click on a filter that is shown but not being typed starts typing there.
- **Copy from the graph:** `y` copies the commit hash, `<space>by` the name of the branch on the commit (with several branches you pick one; with none nothing is copied). In the sidebar, `y` copies the row's name (the path for a worktree).
- **Branches, tags, worktrees, stashes:** select in the sidebar, then `<space>b`, `t`, `w`, `k`, or `<space>.` for a menu.
- **Interactive rebase:** `<space>bri` opens the todo editor.
- **Line history:** in a diff (or the blame view, on the highlighted line), select lines with `v` (or stay on one line) and press `<space>L` to see the commits that changed exactly those lines, with each commit's hunk of the range; lines that shift position and renames are followed (a block cut and pasted elsewhere shows as added by the commit that moved it). In the Changes view the lines are numbered as `HEAD` has them, and uncommitted lines have no history. Keys as in the file history.
- **Select and copy text:** in a diff, `v` (or a drag) selects whole lines and `Alt-v` selects by character: move with `h` `l` (or `←` `→`), `w` `b` `0` `$` (and `j` `k` or `↓` `↑` across lines), `iw` / `il` select the word or the line's text, and `y` copies exactly the selected characters through the terminal clipboard (OSC 52), without line numbers or `+`/`-` markers. With the mouse, drag across the text, double-click a word, or triple-click a line in the history diff (the Changes view diff has the double-click only; staging there is `<space>a` / `<space>u` or the chips). It works with word wrap and side-by-side on (a side-by-side selection stays on the side you started on and copies only that side's text), and on the text of the commit's Details tab (a triple-click selects a row there; a double-click opens an issue link). The blame view selects by character too (see Blame below); the lists do not yet. If your terminal keeps mouse reporting, its own selection needs its bypass modifier (usually Shift).
- **File history:** `<space>H` on a file in the commit's Changes or Files list, or in the Changes view, opens the commits that touched it, renames followed, with that commit's details (author, hash, whole message) and diff of the file beside the list. Each row names the author when the terminal is wide enough. `j`/`k` pick a commit, `J`/`K` scroll the details of a long message and then the diff, `h`/`l` scroll it sideways (`0` returns), `Enter` selects the commit in the graph, `Esc` returns.
- **Merge or rebase in progress:** `<space>gc` continue, `ga` abort, `gs` skip.
- **Blame:** `<space>gb` on a file in the details pane (the file is read at the shown commit) or in the Changes view lists (the working tree file). Each line shows the short id (`^` marks a boundary commit), author and age; `Enter` closes the view and selects the line's commit in the graph, `/` searches, `Alt-p` blames the file at the parent of the line's commit (`Esc` steps back), `<space>H` opens the history of the file at the blamed revision (the view closes), `<space>L` opens the history of the highlighted line, starting at the commit that wrote it (an uncommitted line has none), `<space>vi` ignores whitespace (as in diffs), `<space>vm` follows moved lines and `<space>vo` copied lines, also from the `view ▾` menu in the title row (`<space>vv`), which shows what is on; `blame.ignoreRevsFile` from your git config is honored and announced, `v` or a drag from the gutter selects whole lines, `Alt-v` or a drag from the code selects characters (`h` `l` `w` `b` `0` `$`, `iw` and `il`, or a double or triple click, select a word or a line), `y` copies the code without the gutter and `<space>L` takes the selected lines for the line history, `h` / `l` scroll long lines sideways (`0` returns), `Esc` closes. The lines show at once and the commit columns fill in while git runs (`blaming 40%` in the footer). If your git config sets `diff.algorithm = histogram`, blame of a large file can take many seconds, because git's blame uses that algorithm; Gitunia keeps your config, so the view stays usable meanwhile.
- **Undo:** destructive actions ask first and say in plain words whether and how they can be undone. The exact restore command of the last actions is in the message history (`<space>m`); the reflog (`<space>l`) restores earlier states.

## Diff view defaults

Word wrap, side by side, ignoring whitespace changes, whitespace marks and the context lines of a diff start from the Diff settings (`<space>,`, Diff; the `diff` object of `config.json`: `wrap`, `split`, `ignoreWhitespace`, `showWhitespace`, `context`). Change any of them in a diff (`<space>vw`, `<space>vs`, `<space>vi`, `<space>vc`, `+`/`-`) and Gitunia remembers it for that repository, also after a restart, in `repo-view.json` in the state directory (never in the repository or `config.json`). `<space>vr` forgets the repository's choices so it follows the defaults again (in the diff you pressed it in; others pick it up when their tab loads again).

## Fetch and refresh

Fetch starts when you ask: `<space>f` (or the fetch chip) fetches the remote of the current branch, `remote.fetch-all` in the command palette or the Remotes header menu in the sidebar fetches all remotes, and pull fetches as part of its work; `<space>rc` cancels a running one. Pull and push only ever run when you ask.

**Background fetch.** On by default, the tab you are looking at also fetches the remote of its current branch by itself, every 5 minutes (`autoFetchMinutes`, 1 to 120; `"autoFetch": false` turns it off; both are in Settings under Git and apply at once). It is quiet and careful:

- It never asks for a password or key passphrase (the same no-prompt setup as every fetch). A remote that needs credentials stops the background fetch of that tab until you fetch by hand, which shows the real error and can open the terminal for the answer.
- Other failures (offline, a locked ref) show nothing: the wait doubles up to 30 minutes and starts over after a success.
- Only the active tab fetches, never the others; a tab you switch to after a long time fetches at the next check. Nothing runs while the terminal is unfocused (on terminals that report focus); when it gets focus back an overdue fetch runs at once. A round is skipped while anything else runs in the tab or a dialog is open.
- Nothing shows in the status bar. When the fetch brings new commits the commit list scrolls to the top and the selected commit stays selected; a manual fetch that brings commits does the same.

Gitunia also refreshes local state on its own, by reading the repository with git (no network; these checks do not pause when the terminal is unfocused):

- **Active tab:** the git directory is checked every 2 s and the working tree status every 5 s (longer in a big repository, where a read is slow), so changes from outside Gitunia (a `git fetch` in another terminal, a commit, an edit) show up within seconds. With `"watchFiles": true` in `config.json` (see Configuration) a file watcher does this instead.
- **Active tab, terminal not focused:** the same checks keep running; Gitunia does not pause when the terminal loses focus. When the terminal gets focus again (on terminals that report focus) it checks at once.
- **Other tabs:** only `git status` is read, every 30 s, for the markers on the tab bar. Branches and the graph of a tab are checked when you switch to it.

`<space>or` refreshes by hand. Details: [git-layer.md](git-layer.md#refresh).

## Configuration

- **Config:** `config.json` in `~/.config/gitunia`. Set `$XDG_CONFIG_HOME` to override.
- **Session state:** `~/.local/state/gitunia`.

Settings (`<space>,`) edits the same file. The format is in [ux-look.md](internal/ux-look.md).

**Colours.** By default (`theme` = `auto`) Gitunia uses your terminal's own background, text and 16 palette colours, and follows a theme change while it runs, when the terminal reports it or when its window gains focus. A terminal that does not say what its colours are (on Windows, any terminal other than Windows Terminal) gets the 16 named colours, which it draws in its own theme. In Windows Terminal a scheme change while Gitunia runs may not be picked up. The colours are drawn as your terminal has them, so a dim theme stays dim; only a practically invisible one is adjusted. For more contrast set "Auto theme contrast" in Settings (`<space>,`, Appearance) or `"contrast"` in the config file to `"readable"` (4.5:1) or `"high"` (about 7:1). To keep a fixed look, pick a theme in Settings (`<space>,`, Appearance) or set `"theme"`, for example `"catppuccin-mocha"`. If a theme switch is not picked up (some terminals report nothing), switch to another window and back. In tmux over a terminal that does not report theme changes, that is not enough: tmux keeps the old background, so Gitunia keeps its previous colours until you detach and attach again. If you start Gitunia in between, restart it after re-attaching.

## Git config is respected

Gitunia uses your Git configuration, hooks, credential helpers and editor, and changes a repository's config only when you ask (upstream, remotes, clone).
