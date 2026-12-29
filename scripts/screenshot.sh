#!/usr/bin/env bash
# Screenshots of the real UI for pull requests (Linux/macOS; bash, tmux, rsvg-convert, dotnet, git; `gh` for publish/clean).
# Pipeline: the real binary runs in a private tmux server on a throwaway repo, `tmux capture-pane -p -e`
# gives the ANSI frame, tools/AnsiToSvg turns it into an SVG and rsvg-convert into a PNG. Headless, no network.
# Windows is unsupported here (no tmux): the script says so and exits 2; use scripts/screenshot.ps1 (psmux, resvg). See the screenshots skill (.claude/skills/screenshots/SKILL.md).
#
# Usage:
#   scripts/screenshot.sh render  --binary <gitunia> [--out <dir>] [--keep-ans] [--size COLSxROWS] [--scenarios default,opener,diff,split,showcase-diff,narrow,light,files,files-filter,files-whichkey,file-content,palette,help,help-more,help-lists,help-all,help-filter,whichkey,level-toggle,menu,menu-sidebar,sidebar-ref,prompt,prompt-narrow,picker,picker-narrow,jump,jump-narrow,jump-diff,jump-working,working,working-narrow,working-diff,working-diff-narrow,working-zoom,zoom-both,repeat,repeat-resize,view-menu,working-view-menu,list-view-menu,files-view-menu,working-list-menu,working-stage,working-hunk,working-lines,working-selection,working-commit,working-hook,working-discard,working-resolve,working-empty-staged,status-fresh,status-settled,settings,settings-choice,settings-narrow,settings-keys,settings-keys-entry,theme-preview,theme-kept,theme-tokyo,theme-latte,rebase-editor,rebase-reword,rebase-confirm,rebase-narrow,conflict-editor,conflict-editor-two,conflict-editor-narrow,conflict-editor-visual,conflict-editor-lines,conflict-editor-result,conflict-editor-edit,conflict-editor-click,conflict-editor-double-click,conflict-editor-untake,conflict-editor-hscroll,conflict-entry,conflict-entry-keys,conflict-add-add-entry,conflict-add-add,conflict-add-add-save,conflict-delete-modify-entry,conflict-delete-modify,stash,reflog,worktrees,whitespace,file-history,file-history-narrow,line-history,blame-lines,blame-chars,diff-chars,diff-chars-drag,diff-chars-word,diff-chars-wrap,diff-chars-split,details-chars] [--repo <dir>]
#   scripts/screenshot.sh publish --pr <number> [--out <dir>]     push the PNGs of `render` to the screenshots repository,
#                                                                  print markdown for a PR comment
#   scripts/screenshot.sh clean                                    remove images of merged/closed PRs from the screenshots repository
# render options: --size COLSxROWS overrides every scenario's terminal size; GITUNIA_SCREENSHOT_CONFIG=<config.json> and
# GITUNIA_SCREENSHOT_SESSION=<session.json> seed the private config and state (a session restores its tabs; see showcase-repos.sh).
# Without a config of your own the private one sets "theme" to dark (light for the light scenario); one you give names its
# theme itself, or auto renders the 16 named colours (tmux has no colours to answer with).
# Images live in a separate repository, <owner>/<repo>-screenshots (override: GITUNIA_SCREENSHOTS_REPO=owner/name), branch main,
# so the code repository never carries them. It is private: links are github.com/<screenshots repo>/raw/<commit>/... (render for
# logged-in viewers; raw.githubusercontent.com needs a token). They are pinned to the screenshots commit, so later pushes never break
# them; `clean` deletes the files of merged PRs from the branch tip, but history keeps them (the owner may reset that repository).
# Scenarios: theme-preview (the theme list with the light theme previewed) and theme-kept (the same after Enter: the theme is saved and stays), theme-tokyo and theme-latte (the same with the built-in tokyo-night and catppuccin-latte previewed); settings, settings-choice (an open choice) and settings-narrow (64x24, collapsed layout) show the settings screen (<space>,); settings-keys (the Key mapping category: the key reference) and settings-keys-entry (Enter on a key: its config entry in the status bar); default (120x36), diff (diff pane open), split (170 columns, side-by-side diff), showcase-diff (150x46, Enter j j j Enter <space>vs, then Ctrl-w + to make the diff taller: the landing page Diffs shot on the showcase of scripts/showcase-repos.sh, see docs/testing.md), narrow (64x30), light (light terminal background), files (gf Enter Enter: the Files tab with the first directory opened), files-filter (gf Enter / then mul: the tree filter) and file-content (gf Enter Enter j Enter: the content of the first file of the first directory in the diff pane's place),
# blame-lines (the blame view after <space>gb, v and two j: a range of whole lines, status line VISUAL) and blame-chars (a real mouse drag across the code of two blame lines: characters), diff-chars (Enter Enter, five j, Alt-v then l and w motions: a character-wise selection inside one diff line, not the whole row), diff-chars-drag (a real mouse drag across diff text, sent as SGR reports: press, two moves with the button held, release), diff-chars-word (a real double-click on a word), diff-chars-wrap (the same drag with word wrap on, 76 columns), diff-chars-split (a drag over the old half of the side-by-side diff) and details-chars (gd, then a drag over the commit Details tab), line-history (Enter Enter, four j, v j j <space>L: the history of the Visual range of the diff), file-history and file-history-narrow (Enter j <space>H: the history of the first file of the selected commit with its diff), opener (130 columns, <space>oo: the repository opener with the tab row and its keyed chips), picker and picker-narrow (sidebar focus, <space>bs: the branch checkout filter picker with its candidate list), prompt and prompt-narrow (<space>bc then feat: the new-branch prompt popup), jump and jump-narrow (<space>j then c: the quick jump labels in the graph), jump-diff (the same in the file diff, typing e) and jump-working (the same in the Unstaged list of the Changes view), working, working-narrow, working-stage (after <space>a twice), working-hunk (the hunk of a file staged in its diff) and working-lines (a Visual range selected in the diff), working-zoom (the diff zoomed with <space>z), zoom-both (the history diff zoomed with <space>z: Changes and diff side by side), repeat (+ in the diff: the repeat mode with its [repeat] title marker and hint line) and repeat-resize (Ctrl-w h, Ctrl-w > then > on the sidebar: the resize repeat mode), view-menu and working-view-menu (<space>vv: the view ▾ dropdown of the history and the Changes view diff title), list-view-menu, files-view-menu and working-list-menu (<space>vv in the Changes list, the Files tree and the Unstaged list: their view ▾ dropdowns), working-diff and working-diff-narrow (<space>s, then the diff of a file with Enter: the Changes view of a copy of the throwaway repository with a conflict, staged and unstaged changes and untracked files; not for --repo).
# working-selection (<space>c, a message typed, then Shift-Left x4: the last word selected in the message box; not for --repo).
# working-commit (staged files, a message typed in the box with SignOff on) and working-hook (the same, committed against a failing pre-commit hook: the output overlay); not for --repo.
# working-discard (<space>d on README.md, the second file of the Unstaged list; the first is a conflict, which is refused: the Confirm dialog); not for --repo.
# rebase-editor (G k <space>bri, then squash, drop and so on: the interactive rebase todo editor on a linear branch of a copy of the throwaway repository), rebase-reword (r: the message editor of a reword), rebase-confirm (Enter: the Confirm over the editor) and rebase-narrow (64x24); not for --repo.
# reflog (<space>l: the HEAD reflog popup), worktrees (C-w h: the sidebar with its Worktrees section; a copy of the throwaway repository with two linked worktrees; not for --repo),
# stash (C-w h G Enter: a stash shown in the detail pane, with a tracked and an untracked file; a copy of the throwaway repository with a stash; not for --repo).
# whitespace (Enter Enter <space>vc: the diff of the latest commit with whitespace marks; meant for --repo with tabs and trailing spaces in it).
# conflict-editor (<space>s, Enter on a merge conflict with five conflicts over a 72-line file, then o and n: the full-screen conflict editor, base, ours and theirs on top and the whole result below, one conflict taken and the next one current), conflict-editor-two (80 columns, o n: two version panes) and conflict-editor-narrow (64 columns: one version pane); a copy of the throwaway repository stopped on a merge; not for --repo.
# conflict-editor-visual (n v j: two lines selected in ours), conflict-editor-lines (n v j <space>a: only those lines taken into the result), conflict-editor-result (o n C-j: the cursor in the result pane, Normal mode) and conflict-editor-edit (o e then typed text: the result in Insert mode); not for --repo.
# conflict-editor-hscroll (n z l z l: the version panes scrolled 16 columns), conflict-editor-click (a mouse click on a row of the theirs pane: the cursor and focus move there, nothing is taken), conflict-editor-double-click (a double-click there: theirs is taken, the margins show check marks and dots, the title says taken from theirs) and conflict-editor-untake (o n t, then <space>u: the second conflict untaken again); not for --repo.
# conflict-entry (100x24, <space>s: the Unstaged list on a conflicted file, its status hints leading with the conflict editor, the banner whole) and conflict-entry-keys (the same after <space>t: the which-key popup lists o and sits above the banner); a copy of the throwaway repository stopped on a merge; not for --repo.
# conflict-add-add-entry (100x30, <space>s: a rebase stopped on a file both branches added; the hints and banner name the conflict editor), conflict-add-add (Enter, o, n: the editor with an empty base pane, one pick), conflict-add-add-save (Ctrl-s after O: the file saved and staged, the banner says no conflicts left) and conflict-delete-modify-entry (a file one side deleted and the other changed: the hints name resolve, the diff shows the change of the side that kept it) and conflict-delete-modify (gg Enter on the conflicts row of the graph: the dialog that asks to keep or delete it); not for --repo.
# working-resolve (<space>a on the conflicted first file: the mark-resolved Confirm dialog); not for --repo.
# working-empty-staged (<space>s: an Unstaged list with one modified file, the empty Staged list hidden; a copy of the throwaway repository; not for --repo).
# Every scenario checks a marker text (scenario_marker) in the captured frame and the run fails, listing them, when a scenario did not reach its screen; --keep-ans keeps the ANSI frame (<scenario>.ans) and the plain text (<scenario>.txt) next to the PNGs. Each scenario starts with an empty session file, so tabs of earlier scenarios never show.
# Without --repo a deterministic throwaway repo is generated under a temp dir (never a real repo).
# Fonts differ from the owner's terminal, so glyph widths stay a manual check (#196).
set -euo pipefail

command_name="${1:-}"
[ $# -gt 0 ] && shift

case "$(uname -s)" in
  Linux*|Darwin*) ;;
  *) echo "screenshot.sh is unsupported on this OS (needs tmux); use the snapshot tests or --print-frame instead" >&2; exit 2 ;;
esac

usage() { sed -n '2,13p' "$0" >&2; exit 2; }
need() { # need TOOL HINT
  command -v "$1" >/dev/null 2>&1 || { echo "missing tool '$1': $2" >&2; exit 3; }
}

script_dir="$(cd "$(dirname "$0")" && pwd)"
repo_root="$(cd "$script_dir/.." && pwd)"
cache_dir="${XDG_CACHE_HOME:-$HOME/.cache}/gitunia/screenshot"
out_dir="$cache_dir/out"
binary="" scenarios="default,diff,narrow,light" source_repo="" pull_request="" keep_ans=0 size=""
while [ $# -gt 0 ]; do
  case "$1" in
    --keep-ans) keep_ans=1; shift ;;
    --binary|--out|--scenarios|--repo|--pr|--size)
      [ $# -ge 2 ] || { echo "$1 needs a value" >&2; usage; }
      case "$1" in
        --binary) binary="$2" ;;
        --out) out_dir="$2" ;;
        --scenarios) scenarios="$2" ;;
        --repo) source_repo="$2" ;;
        --pr) pull_request="$2" ;;
        --size) size="$2" ;;
      esac
      shift 2 ;;
    *) echo "unknown option $1" >&2; usage ;;
  esac
done

[ -z "$size" ] || [[ "$size" =~ ^[1-9][0-9]*x[1-9][0-9]*$ ]] || { echo "--size must be COLSxROWS, e.g. 150x46 (the landing page shots)" >&2; exit 2; }

branch_name="main"
work="" socket=""

make_throwaway_repo() { # make_throwaway_repo DIR: small deterministic repo with branches, a merge, tags and real diffs
  local dir="$1" day=0
  ( # a subshell keeps the GIT_* variables out of the tmux server and the app under test
  export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
  export GIT_AUTHOR_NAME="Ada Lovelace" GIT_AUTHOR_EMAIL=ada@example.com GIT_COMMITTER_NAME="Ada Lovelace" GIT_COMMITTER_EMAIL=ada@example.com
  git init -q -b main "$dir"
  commit() { # commit MESSAGE
    day=$((day + 1))
    export GIT_AUTHOR_DATE="2026-03-$(printf '%02d' "$day")T12:00:00Z" GIT_COMMITTER_DATE="2026-03-$(printf '%02d' "$day")T12:00:00Z"
    git -C "$dir" add -A
    git -C "$dir" commit -q -m "$1"
  }
  printf '# Demo\n\nA small demo project.\n' >"$dir/README.md"
  mkdir -p "$dir/src"
  printf 'int Add(int left, int right) => left + right;\n' >"$dir/src/math.txt"
  commit "Initial commit"
  printf 'int Subtract(int left, int right) => left - right;\n' >>"$dir/src/math.txt"
  commit "Add subtract"
  git -C "$dir" tag v0.1
  git -C "$dir" switch -q -c feature/multiply
  printf 'int Multiply(int left, int right) => left * right;\n' >"$dir/src/multiply.txt"
  commit "Add multiply"
  printf 'Multiply is exact for small values.\n' >"$dir/src/multiply.md"
  commit "Document multiply"
  git -C "$dir" switch -q main
  printf 'int Divide(int left, int right) => left / right;\n' >>"$dir/src/math.txt"
  printf 'Division truncates.\n' >>"$dir/README.md"
  commit "Add divide with a very long subject that has to be truncated when the terminal is narrow"
  day=$((day + 1))
  export GIT_AUTHOR_DATE="2026-03-$(printf '%02d' "$day")T12:00:00Z" GIT_COMMITTER_DATE="2026-03-$(printf '%02d' "$day")T12:00:00Z"
  git -C "$dir" merge -q --no-ff -m "Merge feature/multiply" feature/multiply
  printf 'int Modulo(int left, int right) => left %% right;\n' >>"$dir/src/math.txt"
  commit "Add modulo"
  git -C "$dir" switch -q -c fix/overflow
  git -C "$dir" switch -q main
  )
}

make_stash_repo() { # make_stash_repo SOURCE DIR: a copy of the throwaway repository with a stash holding a tracked and an untracked file
  local source="$1" dir="$2"
  cp -r "$source" "$dir"
  ( # a subshell keeps the GIT_* variables out of the tmux server and the app under test
  export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
  export GIT_AUTHOR_NAME="Ada Lovelace" GIT_AUTHOR_EMAIL=ada@example.com GIT_COMMITTER_NAME="Ada Lovelace" GIT_COMMITTER_EMAIL=ada@example.com
  export GIT_AUTHOR_DATE="2026-04-01T12:00:00Z" GIT_COMMITTER_DATE="2026-04-01T12:00:00Z"
  printf 'Division truncates toward zero.\n' >>"$dir/README.md"
  printf 'todo\n' >"$dir/notes.txt"
  git -C "$dir" stash push -q --include-untracked -m "WIP notes"
  )
}

make_worktree_repo() { # make_worktree_repo SOURCE DIR: a copy of the throwaway repository with two linked worktrees (placed next to DIR)
  local source="$1" dir="$2"
  cp -r "$source" "$dir"
  ( # a subshell keeps the GIT_* variables out of the tmux server and the app under test
  export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
  git -C "$dir" worktree add -q "$dir-overflow" fix/overflow
  git -C "$dir" worktree add -q -b review "$dir-review" v0.1
  )
}

make_dirty_repo() { # make_dirty_repo SOURCE DIR: a copy of the throwaway repository with a merge conflict and every kind of change
  local source="$1" dir="$2"
  cp -r "$source" "$dir"
  ( # a subshell keeps the GIT_* variables out of the tmux server and the app under test
  export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
  export GIT_AUTHOR_NAME="Ada Lovelace" GIT_AUTHOR_EMAIL=ada@example.com GIT_COMMITTER_NAME="Ada Lovelace" GIT_COMMITTER_EMAIL=ada@example.com
  export GIT_AUTHOR_DATE="2026-04-01T12:00:00Z" GIT_COMMITTER_DATE="2026-04-01T12:00:00Z"
  git -C "$dir" switch -q -c side fix/overflow
  printf 'int Add(long left, long right) => left + right;\n' >"$dir/src/math.txt"
  git -C "$dir" commit -q -am "Widen Add"
  git -C "$dir" switch -q main
  printf 'int Add(int left, int right) => checked(left + right);\n' >"$dir/src/math.txt"
  git -C "$dir" commit -q -am "Check Add for overflow"
  git -C "$dir" merge -q side >/dev/null 2>&1 || true
  git -C "$dir" mv src/multiply.md src/multiply-notes.md
  printf 'Division truncates toward zero.\n' >>"$dir/README.md"
  git -C "$dir" add README.md
  printf 'int Power(int value, int exponent) => 1;\n' >"$dir/src/power.txt"
  git -C "$dir" add src/power.txt
  printf 'Edited again.\n' >>"$dir/README.md"
  rm "$dir/src/multiply.txt"
  mkdir -p "$dir/notes"
  printf 'todo\n' >"$dir/notes/todo.txt"
  printf 'x\n' >"$dir/Ünïcode name.txt"
  )
}

make_unstaged_repo() { # make_unstaged_repo SOURCE DIR: a copy with one unstaged modification and nothing staged
  local source="$1" dir="$2"
  cp -r "$source" "$dir"
  printf 'Edited, not staged.\n' >>"$dir/README.md"
}

make_conflict_repo() { # make_conflict_repo SOURCE DIR: a copy of the throwaway repository stopped on a merge conflict with five hunks spread over a 72-line file
  local source="$1" dir="$2" lines
  cp -r "$source" "$dir"
  lines="$(seq -f 'line %g' 1 72)"
  ( # a subshell keeps the GIT_* variables out of the tmux server and the app under test
  export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
  export GIT_AUTHOR_NAME="Ada Lovelace" GIT_AUTHOR_EMAIL=ada@example.com GIT_COMMITTER_NAME="Ada Lovelace" GIT_COMMITTER_EMAIL=ada@example.com
  export GIT_AUTHOR_DATE="2026-04-01T12:00:00Z" GIT_COMMITTER_DATE="2026-04-01T12:00:00Z"
  printf '%s\n' "$lines" >"$dir/src/notes.txt"
  git -C "$dir" add src/notes.txt
  git -C "$dir" commit -q -m "Add notes"
  git -C "$dir" switch -q -c side
  sed -i.bak -e 's/^line 5$/line 5, as the side branch wrote it/' -e 's/^line 20$/line 20 (side)/' -e 's/^line 36$/line 36 (side)/' -e 's/^line 52$/line 52 (side)/' -e 's/^line 66$/line 66 (side)\nplus a line only the side branch has/' "$dir/src/notes.txt"
  rm -f "$dir/src/notes.txt.bak"
  git -C "$dir" commit -q -am "Reword notes on the side"
  git -C "$dir" switch -q main
  sed -i.bak -e 's/^line 5$/line 5 reworded on main/' -e 's/^line 20$/line 20 (main)\nand a new line after it/' -e 's/^line 36$/line 36 (main)/' -e 's/^line 52$/line 52 reworded on main/' -e 's/^line 66$/line 66 (main)/' "$dir/src/notes.txt"
  rm -f "$dir/src/notes.txt.bak"
  git -C "$dir" commit -q -am "Reword notes on main"
  git -C "$dir" merge -q side >/dev/null 2>&1 || true
  )
}

make_add_add_repo() { # make_add_add_repo SOURCE DIR: a copy of the throwaway repository with a rebase stopped on a file both branches added
  local source="$1" dir="$2"
  cp -r "$source" "$dir"
  ( # a subshell keeps the GIT_* variables out of the tmux server and the app under test
  export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
  export GIT_AUTHOR_NAME="Ada Lovelace" GIT_AUTHOR_EMAIL=ada@example.com GIT_COMMITTER_NAME="Ada Lovelace" GIT_COMMITTER_EMAIL=ada@example.com
  export GIT_AUTHOR_DATE="2026-04-01T12:00:00Z" GIT_COMMITTER_DATE="2026-04-01T12:00:00Z"
  git -C "$dir" switch -q -c topic
  printf '{\n  "name": "sample",\n  "version": "2.0.0",\n  "private": true,\n  "scripts": { "test": "run" }\n}\n' >"$dir/src/sample.json"
  git -C "$dir" add src/sample.json
  git -C "$dir" commit -q -m "feat: new changes"
  git -C "$dir" switch -q main
  printf '{\n  "name": "sample",\n  "version": "1.0.0",\n  "license": "MIT",\n  "scripts": { "test": "go" }\n}\n' >"$dir/src/sample.json"
  git -C "$dir" add src/sample.json
  git -C "$dir" commit -q -m "feat: add the sample"
  git -C "$dir" switch -q topic
  git -C "$dir" rebase main >/dev/null 2>&1 || true
  )
}

make_delete_modify_repo() { # make_delete_modify_repo SOURCE DIR: a copy with a rebase stopped on a file one branch deleted and the other changed
  local source="$1" dir="$2"
  cp -r "$source" "$dir"
  ( # a subshell keeps the GIT_* variables out of the tmux server and the app under test
  export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
  export GIT_AUTHOR_NAME="Ada Lovelace" GIT_AUTHOR_EMAIL=ada@example.com GIT_COMMITTER_NAME="Ada Lovelace" GIT_COMMITTER_EMAIL=ada@example.com
  export GIT_AUTHOR_DATE="2026-04-01T12:00:00Z" GIT_COMMITTER_DATE="2026-04-01T12:00:00Z"
  git -C "$dir" switch -q -c topic
  git -C "$dir" rm -q src/math.txt
  git -C "$dir" commit -q -m "feat: drop math"
  git -C "$dir" switch -q main
  printf 'int Add(int left, int right) => checked(left + right);\n' >"$dir/src/math.txt"
  git -C "$dir" commit -q -am "fix: check Add for overflow"
  git -C "$dir" switch -q topic
  git -C "$dir" rebase main >/dev/null 2>&1 || true
  )
}

make_commit_repo() { # make_commit_repo SOURCE DIR HOOK: a copy with staged, unstaged and untracked changes (no merge); HOOK=hook adds a failing pre-commit hook
  local source="$1" dir="$2" hook="$3"
  cp -r "$source" "$dir"
  ( # a subshell keeps the GIT_* variables out of the tmux server and the app under test
  export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
  printf 'Division truncates toward zero.\n' >>"$dir/README.md"
  printf 'int Power(int value, int exponent) => 1; // TODO\n' >"$dir/src/power.txt"
  git -C "$dir" add README.md src/power.txt
  printf 'int Modulo(int left, int right) => left %% right; // edited\n' >>"$dir/src/math.txt"
  printf 'todo\n' >"$dir/notes.txt"
  )
  if [ "$hook" = "hook" ]; then
    printf '#!/bin/sh\necho "pre-commit: found TODO in src/power.txt" >&2\necho "pre-commit: remove it or commit with No-Verify" >&2\nexit 1\n' >"$dir/.git/hooks/pre-commit"
    chmod +x "$dir/.git/hooks/pre-commit"
  fi
}

make_rebase_repo() { # make_rebase_repo SOURCE DIR: a copy of the throwaway repository with a linear branch of five commits on top of v0.1
  local source="$1" dir="$2" index=0
  cp -r "$source" "$dir"
  ( # a subshell keeps the GIT_* variables out of the tmux server and the app under test
  export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null
  export GIT_AUTHOR_NAME="Ada Lovelace" GIT_AUTHOR_EMAIL=ada@example.com GIT_COMMITTER_NAME="Ada Lovelace" GIT_COMMITTER_EMAIL=ada@example.com
  git -C "$dir" switch -q -c cleanup v0.1
  local subject
  for subject in "Rename Add to Sum" "Fix typo in README" "Add Sum tests" "Remove dead code" "Update the changelog"; do
    index=$((index + 1))
    export GIT_AUTHOR_DATE="2026-04-0${index}T12:00:00Z" GIT_COMMITTER_DATE="2026-04-0${index}T12:00:00Z"
    printf 'change %s\n' "$index" >"$dir/cleanup-$index.txt"
    git -C "$dir" add -A
    git -C "$dir" commit -q -m "$subject" -m "Longer explanation of: $subject."
  done
  )
}

type_message() { # types a subject, a blank line, a body line and turns SignOff on (Alt-s) in the open message box
  tmux_cmd send-keys -t shot -l "Drop stale cache entries on refresh"
  tmux_cmd send-keys -t shot Enter Enter
  tmux_cmd send-keys -t shot -l "Entries were never dropped when the status changed."
  tmux_cmd send-keys -t shot M-s
}

build_converter() { # prints the converter dll path
  local dll="$cache_dir/AnsiToSvg/AnsiToSvg.dll"
  if [ ! -f "$dll" ] || [ "$repo_root/tools/AnsiToSvg/Program.cs" -nt "$dll" ]; then
    echo "building tools/AnsiToSvg ..." >&2
    dotnet build "$repo_root/tools/AnsiToSvg" -c Release -o "$cache_dir/AnsiToSvg" -v quiet -nologo >&2 || { echo "converter build failed" >&2; exit 3; }
  fi
  echo "$dll"
}

cleanup() {
  [ -n "${socket:-}" ] && tmux -L "$socket" kill-server 2>/dev/null
  [ -n "${work:-}" ] && rm -rf "$work"
  return 0
}
trap cleanup EXIT

scenario_marker() { # scenario_marker SCENARIO: text the captured frame must hold, so a scenario whose keys
  # no longer reach their screen fails instead of capturing the wrong one
  case "$1" in
    default) echo "History" ;;
    diff) echo "─ Diff" ;;
    zoom-both) echo "─ Diff" ;;
    repeat) echo "Diff: 6 context lines" ;;
    repeat-resize) echo "[repeat]" ;;
    view-menu) echo "View" ;;
    working-view-menu) echo "View" ;;
    list-view-menu) echo "View" ;;
    files-view-menu) echo "View" ;;
    working-list-menu) echo "View" ;;
    split) echo "Side by side on" ;;
    showcase-diff) echo "[split]" ;;
    whitespace) echo "Whitespace characters shown" ;;
    narrow) echo "History" ;;
    diff-chars) echo "─ Diff" ;;
    diff-chars-drag) echo "─ Diff" ;;
    diff-chars-word) echo "─ Diff" ;;
    diff-chars-wrap) echo "─ Diff" ;;
    diff-chars-split) echo "─ Diff" ;;
    details-chars) echo "Details" ;;
    line-history) echo "Line history:" ;;
    blame-lines) echo "VISUAL 3 lines" ;;
    blame-chars) echo "Blame:" ;;
    file-history) echo "File history" ;;
    file-history-narrow) echo "File history" ;;
    light) echo "History" ;;
    files) echo "─ Files" ;;
    files-whichkey) echo "Quick jump to a visible row" ;;
    files-filter) echo "mul" ;;
    file-content) echo "─ Files" ;;
    palette) echo "Ctrl-j/k move" ;;
    whichkey) echo "Cycle the command level" ;;
    level-toggle) echo ": ref" ;;
    help) echo "Keys: the basics" ;;
    help-more) echo "Keys: Graph" ;;
    help-lists) echo "> Lists" ;;
    help-all) echo "> All Graph" ;;
    help-filter) echo "clear filter" ;;
    menu) echo "Actions" ;;
    menu-sidebar) echo "Actions" ;;
    sidebar-ref) echo "Branches" ;;
    stash) echo "Stash" ;;
    reflog) echo "Reflog: HEAD" ;;
    worktrees) echo "Worktrees" ;;
    prompt) echo "New branch" ;;
    prompt-narrow) echo "New branch" ;;
    opener) echo "Open repository" ;;
    picker) echo "Switch branch" ;;
    picker-narrow) echo "Switch branch" ;;
    jump) echo "jump c" ;;
    jump-narrow) echo "jump c" ;;
    jump-diff) echo "jump e" ;;
    jump-working) echo "jump e" ;;
    working) echo "─ Unstaged" ;;
    working-narrow) echo "─ Unstaged" ;;
    working-diff) echo "─ Diff" ;;
    working-diff-narrow) echo "─ Diff" ;;
    working-zoom) echo "─ Diff" ;;
    working-stage) echo "─ Staged" ;;
    working-hunk) echo "─ Diff" ;;
    working-lines) echo "VISUAL" ;;
    working-selection) echo "select text" ;;
    working-discard) echo "Discard changes" ;;
    working-resolve) echo "Mark conflict resolved" ;;
    working-empty-staged) echo "─ Unstaged 1" ;;
    settings) echo "Settings" ;;
    settings-choice) echo "tokyo-night" ;; # a row of the open list; "Theme" is on the closed screen too
    settings-narrow) echo "Settings" ;;
    settings-keys) echo "Key reference" ;;
    settings-keys-entry) echo "config.json keys entry" ;;
    theme-preview) echo "Settings" ;;
    theme-kept) echo "Settings" ;;
    theme-tokyo) echo "Settings" ;;
    theme-latte) echo "Settings" ;;
    status-fresh) echo "Fetched" ;;
    status-settled) echo "Fetched" ;;
    working-commit) echo "Commit" ;;
    working-hook) echo "pre-commit" ;;
    conflict-editor) echo "conflict 2 of 5  1 resolved" ;;
    conflict-editor-two) echo "conflict 2 of 5  1 resolved" ;;
    conflict-editor-narrow) echo "conflict 2 of 5  1 resolved" ;;
    conflict-editor-visual) echo "VISUAL" ;;
    conflict-editor-lines) echo "lines you picked" ;;
    conflict-editor-result) echo "conflict 2 of 5  1 resolved" ;;
    conflict-editor-edit) echo "INSERT" ;;
    conflict-editor-click) echo "conflict 1 of 5  0 resolved" ;;
    conflict-editor-double-click) echo "taken from theirs" ;;
    conflict-editor-untake) echo "conflict 2 of 5  1 resolved" ;;
    conflict-editor-hscroll) echo "conflict 2 of 5  0 resolved" ;;
    conflict-entry) echo "MERGING" ;;
    conflict-entry-keys) echo "conflict editor" ;;
    conflict-add-add-entry) echo "REBASING" ;;
    conflict-delete-modify-entry) echo "REBASING" ;;
    conflict-delete-modify) echo "keep the file" ;;
    conflict-add-add) echo "Conflict:" ;;
    conflict-add-add-save) echo "no conflicts left" ;;
    rebase-editor) echo "Interactive rebase: cleanup onto" ;;
    rebase-reword) echo "Reword" ;;
    rebase-confirm) echo "Rebase cleanup onto" ;;
    rebase-narrow) echo "Interactive rebase" ;;
    *) echo "" ;;
  esac
}

scenario_colour() { # scenario_colour SCENARIO: colour code the ANSI frame must hold (a theme preview shows in colours only)
  case "$1" in
    theme-preview | theme-kept | theme-latte) echo "48;2;239;241;245" ;; # the Catppuccin Latte background
    theme-tokyo) echo "48;2;26;27;38" ;; # the Tokyo Night background
    *) echo "" ;;
  esac
}

render() {
  need tmux "install tmux"
  need rsvg-convert "install librsvg (rsvg-convert)"
  need dotnet "install the .NET SDK"
  need git "install git"
  [ -n "$binary" ] || { echo "--binary <path to gitunia> is required (build: dotnet build src/Gitunia.Tui -c Release -o <dir>)" >&2; exit 2; }
  [ -x "$binary" ] || { echo "binary not found or not executable: $binary" >&2; exit 2; }
  binary="$(cd "$(dirname "$binary")" && pwd)/$(basename "$binary")"
  work="$(mktemp -d)"
  socket="gtshot-$$"
  mkdir -p "$out_dir" "$cache_dir"
  rm -f "$out_dir"/*.png # stale images of earlier runs must never be published
  if [ "$keep_ans" = 1 ]; then rm -f "$out_dir"/*.ans "$out_dir"/*.txt; fi
  local converter repo
  build_converter >/dev/null
  converter="$cache_dir/AnsiToSvg/AnsiToSvg.dll"
  repo="$source_repo"
  tmux_cmd() { tmux -L "$socket" -f /dev/null "$@"; }
  if [ -z "$repo" ]; then repo="$work/repo"; make_throwaway_repo "$repo"; fi
  mkdir -p "$work/state" "$work/config"
  tmux_cmd start-server \; set -g exit-empty off \; set -g remain-on-exit on \; set -g escape-time 0 \; set -ga terminal-features ',*:RGB' \; set -ga terminal-overrides ',*:Tc'

  local scenario stale=""
  for scenario in ${scenarios//,/ }; do
    local columns=120 rows=36 theme=dark keys="" keys_after="" mouse_after=""
    case "$scenario" in
      default) ;;
      diff) keys="Enter Enter" ;;
      zoom-both) keys="Enter Enter Space z" ;;
      repeat) keys="Enter Enter +" ;;
      repeat-resize) keys="C-w h C-w > >" ;;
      view-menu) keys="Enter Enter Space v v" ;;
      working-view-menu) keys="Space s j Enter j Space v v" ;;
      list-view-menu) keys="Enter Space v v" ;;
      files-view-menu) keys="g f Enter Space v v" ;;
      working-list-menu) keys="Space s Space v v" ;;
      split) columns=170 keys="Enter Enter Space v s" ;;
      showcase-diff) columns=150 rows=46 keys="Enter j j j Enter Space v s" keys_after="C-w + + + + + + + + + + Escape" ;;
      whitespace) keys="Enter Enter Space v c" ;;
      narrow) columns=64 rows=30 ;;
      diff-chars) keys="Enter Enter j j j j j M-v l l l l w" ;;
      diff-chars-drag) keys="Enter Enter" mouse_after="drag:62,27:48,29" ;;
      diff-chars-word) keys="Enter Enter" mouse_after="64,27 64,27" ;;
      diff-chars-wrap) columns=76 keys="Enter Enter Space v w" mouse_after="drag:62,27:48,29" ;;
      diff-chars-split) columns=170 keys="Enter Enter" keys_after="Space v s" mouse_after="drag:70,26:84,28" ;;
      details-chars) keys="g d" mouse_after="drag:5,25:30,28" ;;
      line-history) keys="Enter Enter j j j j v j j Space L" ;;
      blame-lines) keys="Enter Space g b" keys_after="j v j j" ;;
      blame-chars) keys="Enter Space g b" mouse_after="drag:46,3:58,4" ;;
      file-history) keys="Enter j Space H" ;;
      file-history-narrow) columns=64 rows=30 keys="Enter j Space H" ;;
      light) theme=light ;;
      files) keys="g f Enter Enter" ;;
      files-whichkey) keys="g f Enter Space" ;;
      files-filter) keys="g f Enter / m u l" ;;
      file-content) keys="g f Enter Enter j Enter" ;;
      palette) rows=20 keys=": C-j C-j" ;;
      whichkey) keys="Space" ;;
      level-toggle) keys="Space * : r e f" ;;
      help) rows=30 keys="?" ;;
      help-more) rows=30 keys="? m" ;;
      help-lists) rows=30 keys="? m Tab" ;;
      help-all) rows=30 keys="? m Tab Tab Tab Tab Tab Tab" ;;
      help-filter) rows=30 keys="? / < s p a c e > g c" ;;
      menu) keys="j j Space ." ;;
      menu-sidebar) keys="C-w h j j j Space ." ;;
      sidebar-ref) keys="C-w h j j j" ;;
      stash) keys="C-w h G Enter" ;;
      reflog) keys="Space l" ;;
      worktrees) keys="C-w h" ;;
      prompt) keys="Space b c f e a t" ;;
      prompt-narrow) columns=64 rows=30 keys="Space b c f e a t" ;;
      opener) columns=130 keys="Space o o" ;;
      picker) keys="C-w h Space b s" ;;
      picker-narrow) columns=64 rows=30 keys="C-w h Space b s" ;;
      jump) keys="Space j c" ;;
      jump-narrow) columns=64 rows=30 keys="Space j c" ;;
      jump-diff) keys="Enter Enter Space j e" ;;
      jump-working) keys="Space s Space j e" ;;
      working) keys="Space s" ;;
      working-narrow) columns=64 rows=30 keys="Space s" ;;
      working-diff) keys="Space s j Enter j" ;;
      working-diff-narrow) columns=64 rows=30 keys="Space s j Enter" ;;
      working-zoom) keys="Space s j Enter Space z" ;;
      working-stage) keys="Space s Space a Space a" ;;
      working-hunk) keys="Space s j Enter" keys_after="Space a" ;;
      working-lines) keys="Space s j Enter" keys_after="j j j j j v" ;;
      working-selection) keys="Space s Space c" keys_after="f i x : Space s e l e c t Space t e x t S-Left S-Left S-Left S-Left" ;;
      working-discard) keys="Space s j" keys_after="Space d" ;;
      working-resolve) keys="Space s" keys_after="Space a" ;;
      working-empty-staged) keys="Space s" ;;
      settings) keys="Space ," ;;
      settings-choice) keys="Space ," keys_after="Enter Enter j" ;;
      settings-narrow) columns=64 rows=24 keys="Space ," ;;
      settings-keys) keys="Space ," keys_after="j j" ;;
      settings-keys-entry) keys="Space ," keys_after="j j Enter j Enter" ;;
      theme-preview) keys="Space ," keys_after="Enter Enter j j j" ;;
      theme-kept) keys="Space ," keys_after="Enter Enter j j j Enter" ;;
      theme-tokyo) keys="Space ," keys_after="Enter Enter j j j j" ;;
      theme-latte) keys="Space ," keys_after="Enter Enter j j j" ;;
      status-fresh) keys="Space f" ;;
      status-settled) keys="Space f" keys_after="Space f" ;;
      working-commit | working-hook) keys="Space s Space a Space a Space c" ;;
      conflict-editor) keys="Space s Enter" keys_after="o n" ;;
      conflict-editor-two) columns=80 rows=30 keys="Space s Enter" keys_after="o n" ;;
      conflict-editor-narrow) columns=64 rows=30 keys="Space s Enter" keys_after="o n" ;;
      conflict-editor-visual) keys="Space s Enter" keys_after="n v j" ;;
      conflict-editor-lines) keys="Space s Enter" keys_after="n v j Space a" ;;
      conflict-editor-result) keys="Space s Enter" keys_after="o n C-j" ;;
      conflict-editor-edit) keys="Space s Enter" keys_after="o e t y p e d" ;;
      conflict-editor-click) keys="Space s Enter" mouse_after="90,6" ;;
      conflict-editor-double-click) keys="Space s Enter" mouse_after="90,6 90,6" ;;
      conflict-editor-untake) keys="Space s Enter" keys_after="o n t Space u" ;;
      conflict-editor-hscroll) keys="Space s Enter" keys_after="n z l z l" ;;
      conflict-entry) columns=100 rows=24 keys="Space s" ;;
      conflict-entry-keys) columns=100 rows=24 keys="Space s Space t" ;;
      conflict-add-add-entry | conflict-delete-modify-entry) columns=100 rows=30 keys="Space s" ;;
      conflict-delete-modify) columns=100 rows=30 keys="g g Enter" ;;
      conflict-add-add) columns=100 rows=30 keys="Space s Enter" keys_after="o n" ;;
      conflict-add-add-save) columns=100 rows=30 keys="Space s Enter" keys_after="O C-s" ;;
      rebase-editor) keys="G k Space b r i" keys_after="j s j j d" ;;
      rebase-reword) keys="G k Space b r i" keys_after="j r" ;;
      rebase-confirm) keys="G k Space b r i" keys_after="j s j j d Enter" ;;
      rebase-narrow) columns=64 rows=24 keys="G k Space b r i" keys_after="j s j j d" ;;
      *) echo "unknown scenario '$scenario'" >&2; exit 2 ;;
    esac
    if [ -n "$size" ]; then columns="${size%x*}" rows="${size#*x}"; fi # --size overrides the scenario's terminal size
    local settle=0.5 # the which-key popup shows 0.5 s after its key, so those scenarios wait longer
    case "$scenario" in whichkey | files-whichkey | conflict-entry-keys) settle=1.2 ;; esac
    local scenario_repo="$repo"
    if [[ "$scenario" == working-commit && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-commit"
      [ -d "$scenario_repo" ] || make_commit_repo "$repo" "$scenario_repo" plain
    elif [[ "$scenario" == working-hook && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-hook"
      [ -d "$scenario_repo" ] || make_commit_repo "$repo" "$scenario_repo" hook
    elif [[ "$scenario" == conflict-add-add* && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-add-add"
      [ -d "$scenario_repo" ] || make_add_add_repo "$repo" "$scenario_repo"
    elif [[ "$scenario" == conflict-delete-modify* && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-delete-modify"
      [ -d "$scenario_repo" ] || make_delete_modify_repo "$repo" "$scenario_repo"
    elif [[ "$scenario" == conflict-* && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-conflict"
      [ -d "$scenario_repo" ] || make_conflict_repo "$repo" "$scenario_repo"
    elif [[ "$scenario" == rebase-* && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-rebase"
      [ -d "$scenario_repo" ] || make_rebase_repo "$repo" "$scenario_repo"
    elif [[ "$scenario" == stash && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-stash"
      [ -d "$scenario_repo" ] || make_stash_repo "$repo" "$scenario_repo"
    elif [[ "$scenario" == worktrees && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-worktrees"
      [ -d "$scenario_repo" ] || make_worktree_repo "$repo" "$scenario_repo"
    elif [[ "$scenario" == working-empty-staged && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-unstaged"
      [ -d "$scenario_repo" ] || make_unstaged_repo "$repo" "$scenario_repo"
    elif [[ "$scenario" == working* && -z "$source_repo" ]]; then
      scenario_repo="$work/repo-dirty"
      [ -d "$scenario_repo" ] || make_dirty_repo "$repo" "$scenario_repo"
    fi
    rm -rf "$work/config" && mkdir -p "$work/config" # a scenario that saves a setting (theme-kept) must not change the next one
    if [[ -n "${GITUNIA_SCREENSHOT_CONFIG:-}" ]]; then
      # Optional config.json for the private config directory (options such as frameStyle).
      mkdir -p "$work/config/gitunia"
      cp "$GITUNIA_SCREENSHOT_CONFIG" "$work/config/gitunia/config.json"
    else
      # theme = auto takes the colours of the terminal, and tmux here has none to give: the shots would be in the 16
      # named colours. "$theme" is dark or light (the Catppuccin tables).
      mkdir -p "$work/config/gitunia"
      printf '{ "theme": "%s" }\n' "$theme" >"$work/config/gitunia/config.json"
    fi
    tmux_cmd kill-session -t shot 2>/dev/null || true
    rm -rf "$work/state" && mkdir -p "$work/state" # the saved session of the last scenario would add its tab to this one
    if [[ -n "${GITUNIA_SCREENSHOT_SESSION:-}" ]]; then
      # Optional session.json (the showcase of scripts/showcase-repos.sh): its tabs are restored, the scenario repo is focused.
      mkdir -p "$work/state/gitunia"
      cp "$GITUNIA_SCREENSHOT_SESSION" "$work/state/gitunia/session.json"
    fi
    # A fixed identity, so a commit made by a scenario (working-hook) gets as far as its hook.
    tmux_cmd new-session -d -s shot -x "$columns" -y "$rows" "exec env ${SHOT_ENV:-COLORTERM=truecolor} XDG_STATE_HOME=$(printf '%q' "$work/state") XDG_CONFIG_HOME=$(printf '%q' "$work/config") GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_SYSTEM=/dev/null GIT_AUTHOR_NAME=\"Ada Lovelace\" GIT_AUTHOR_EMAIL=ada@example.com GIT_COMMITTER_NAME=\"Ada Lovelace\" GIT_COMMITTER_EMAIL=ada@example.com $(printf '%q %q' "$binary" "$scenario_repo")"
    wait_stable "$socket"
    if [ -n "$keys" ]; then
      # shellcheck disable=SC2086
      tmux_cmd send-keys -t shot $keys
      sleep "$settle"
      wait_stable "$socket"
    fi
    if [[ "$scenario" == working-commit || "$scenario" == working-hook ]]; then
      type_message
      if [ "$scenario" = "working-hook" ]; then sleep 0.5; tmux_cmd send-keys -t shot C-g; fi
      sleep 1
      wait_stable "$socket"
    fi
    if [ -n "$keys_after" ]; then
      # The keys that need the loaded diff go after the first frame settled.
      # shellcheck disable=SC2086
      tmux_cmd send-keys -t shot $keys_after
      sleep 0.5
      wait_stable "$socket"
    fi
    if [ -n "$mouse_after" ]; then
      # Mouse clicks as SGR reports ("column,row" 1-based, left button press and release), sent literally.
      local click
      for click in $mouse_after; do
        if [[ "$click" == drag:* ]]; then
          # drag:FROM:TO with FROM and TO as "column,row": press, two position reports with the button held, release.
          local spec="${click#drag:}" from to
          from="${spec%%:*}" to="${spec#*:}"
          tmux_cmd send-keys -t shot -l "$(printf '\033[<0;%d;%dM' "${from%,*}" "${from#*,}")"
          sleep 0.1
          tmux_cmd send-keys -t shot -l "$(printf '\033[<32;%d;%dM' "$(( ${from%,*} + 1 ))" "${from#*,}")"
          sleep 0.1
          tmux_cmd send-keys -t shot -l "$(printf '\033[<32;%d;%dM' "${to%,*}" "${to#*,}")"
          sleep 0.1
          tmux_cmd send-keys -t shot -l "$(printf '\033[<0;%d;%dm' "${to%,*}" "${to#*,}")"
        else
          tmux_cmd send-keys -t shot -l "$(printf '\033[<0;%d;%dM\033[<0;%d;%dm' "${click%,*}" "${click#*,}" "${click%,*}" "${click#*,}")"
        fi
        sleep 0.05
      done
      sleep 0.5
      wait_stable "$socket"
    fi
    if [ "$(tmux_cmd display-message -p -t shot '#{pane_dead}')" = "1" ]; then
      echo "the binary exited during scenario '$scenario'; no screenshot taken" >&2
      exit 1
    fi
    # -N keeps trailing spaces, or a painted bar (the status bar) ends at its last character in the picture
    tmux_cmd capture-pane -t shot -p -e -N >"$work/$scenario.ansi"
    tmux_cmd capture-pane -t shot -p >"$work/$scenario.txt"
    local marker
    marker="$(scenario_marker "$scenario")"
    if [ -n "$marker" ] && ! grep -qF -- "$marker" "$work/$scenario.txt"; then
      echo "scenario '$scenario' did not reach its screen: the frame has no '$marker'. The frame:" >&2
      cat "$work/$scenario.txt" >&2
      stale="$stale $scenario"
    fi
    local colour
    colour="$(scenario_colour "$scenario")"
    if [ -n "$colour" ] && ! grep -qF -- "$colour" "$work/$scenario.ansi"; then
      echo "scenario '$scenario' did not reach its screen: the frame has no colour $colour" >&2
      stale="$stale $scenario"
    fi
    if [ "$keep_ans" = 1 ]; then cp "$work/$scenario.ansi" "$out_dir/$scenario.ans"; cp "$work/$scenario.txt" "$out_dir/$scenario.txt"; fi
    case " $stale " in *" $scenario "*) continue ;; esac # no image of a frame that is not the scenario's screen
    dotnet "$converter" --theme "$theme" --columns "$columns" --rows "$rows" <"$work/$scenario.ansi" >"$work/$scenario.svg"
    rsvg-convert "$work/$scenario.svg" -o "$out_dir/$scenario.png"
    echo "wrote $out_dir/$scenario.png" >&2
  done
  if [ -n "$stale" ]; then
    echo "scenarios that did not reach their screen (fix their keys or marker):$stale" >&2
    exit 1
  fi
}

wait_stable() { # wait_stable SOCKET: until three identical captures in a row (about 10 s at most)
  local socket="$1" previous="" current same=0 attempt
  for attempt in $(seq 100); do
    sleep 0.1
    current="$(tmux -L "$socket" capture-pane -t shot -p -e 2>/dev/null || true)"
    if [ -n "$current" ] && [ "$current" = "$previous" ]; then same=$((same + 1)); else same=0; fi
    previous="$current"
    [ "$same" -ge 3 ] && return 0
  done
  echo "frame did not settle within 10 s; capturing anyway" >&2
}

with_branch() { # with_branch DIR: clones the screenshots repository into DIR (a temporary clone, never touches this worktree)
  need gh "install the GitHub CLI"
  local dir="$1"
  gh repo clone "$(screenshots_slug)" "$dir" -- -q --branch "$branch_name" --single-branch --depth 1 \
    || { echo "cannot clone $(screenshots_slug); create it first (private, with a $branch_name branch)" >&2; exit 4; }
  git -C "$dir" config user.name "Claude (${GITUNIA_AGENT_ROLE:-implementer})"
  git -C "$dir" config user.email "$(git -C "$repo_root" config user.email)"
}

repository_slug() { # owner/name of origin, independent of the process working directory
  git -C "$repo_root" remote get-url origin | sed -E 's#^.*[:/]([^/:]+/[^/]+)$#\1#; s#\.git$##'
}

screenshots_slug() { # owner/name of the screenshots repository
  echo "${GITUNIA_SCREENSHOTS_REPO:-$(repository_slug)-screenshots}"
}

push_with_retry() { # push_with_retry DIR: plain push, rebased once on a concurrent publish or clean (never forced)
  git -C "$1" push -q origin "$branch_name" 2>/dev/null && return 0
  git -C "$1" pull -q --rebase origin "$branch_name"
  git -C "$1" push -q origin "$branch_name"
}

publish() {
  [ -n "$pull_request" ] || { echo "--pr <number> is required" >&2; exit 2; }
  ls "$out_dir"/*.png >/dev/null 2>&1 || { echo "no PNGs in $out_dir; run render first" >&2; exit 2; }
  local slug stamp target file pinned
  work="$(mktemp -d)"
  with_branch "$work/clone"
  slug="$(screenshots_slug)"
  stamp="$(git -C "$repo_root" rev-parse --short HEAD)"
  target="pr-$pull_request/$stamp"
  mkdir -p "$work/clone/$target"
  cp "$out_dir"/*.png "$work/clone/$target/"
  git -C "$work/clone" add -A
  if ! git -C "$work/clone" diff --cached --quiet; then
    git -C "$work/clone" commit -q -m "chore: screenshots for PR #$pull_request @ $stamp" -m "Agent: ${GITUNIA_AGENT_ROLE:-implementer}"
    push_with_retry "$work/clone"
  fi
  pinned="$(git -C "$work/clone" rev-parse HEAD)"
  echo "pushed to $slug ($target @ ${pinned:0:7})" >&2
  for file in "$out_dir"/*.png; do
    local name; name="$(basename "$file" .png)"
    echo "**$name**"
    echo
    echo "![$name](https://github.com/$slug/raw/$pinned/$target/$name.png)"
    echo
  done
}

clean() {
  local directory number state removed=0
  work="$(mktemp -d)"
  with_branch "$work/clone"
  for directory in "$work"/clone/pr-*; do
    [ -d "$directory" ] || continue
    number="${directory##*/pr-}"
    state="$(gh pr view "$number" -R "$(repository_slug)" --json state -q .state 2>/dev/null || echo UNKNOWN)"
    if [ "$state" = "MERGED" ] || [ "$state" = "CLOSED" ]; then
      git -C "$work/clone" rm -rq "pr-$number"
      removed=$((removed + 1))
      echo "removed pr-$number ($state)" >&2
    fi
  done
  if [ "$removed" -gt 0 ]; then
    git -C "$work/clone" commit -q -m "chore: remove screenshots of merged or closed PRs" -m "Agent: ${GITUNIA_AGENT_ROLE:-implementer}"
    push_with_retry "$work/clone"
  else
    echo "nothing to clean" >&2
  fi
}

case "$command_name" in
  render) render ;;
  publish) publish ;;
  clean) clean ;;
  *) usage ;;
esac
