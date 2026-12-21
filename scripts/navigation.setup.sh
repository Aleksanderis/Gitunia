#!/usr/bin/env bash
# Setup for scripts/navigation.tape, run by scripts/demo.sh (it passes DEMO_WORK and DEMO_REPO): two more small repositories, a
# session with the three of them as tabs (restored when the binary starts without a path), and a few longer uncommitted edits
# in the demo repository so the Changes view has diffs worth scrolling.
set -euo pipefail
: "${DEMO_WORK:?}" "${DEMO_REPO:?}"

# Two small repositories with a believable history, so switching tabs shows something real.
commit_all() { # commit_all <dir> <date> <subject>: one commit of whatever changed, at a fixed time
  GIT_AUTHOR_DATE="$2" GIT_COMMITTER_DATE="$2" git -C "$1" add -A
  GIT_AUTHOR_DATE="$2" GIT_COMMITTER_DATE="$2" git -C "$1" commit -q -m "$3"
}
make_history() { # history <name> <file> <subject>...: a linear history on main plus one feature branch
  local name=$1 file=$2 dir i=0 day
  shift 2
  dir="$DEMO_WORK/$name"
  git init -q -b main "$dir"
  mkdir -p "$(dirname "$dir/$file")"
  for subject in "$@"; do
    i=$((i + 1)) day=$(printf '2026-11-%02d' $((i * 2)))
    printf '%s: %s\n' "$name" "$subject" >>"$dir/$file"
    commit_all "$dir" "${day}T10:00:00Z" "$subject"
  done
  git -C "$dir" checkout -q -b "feature/$name-polish"
  printf 'polish\n' >>"$dir/$file"
  commit_all "$dir" "2026-12-01T10:00:00Z" "Polish the $name layout"
  git -C "$dir" checkout -q main
}
make_history lumen-ui src/Button.tsx "Add the Button component" "Theme tokens for light and dark" "Focus ring for keyboard users" \
  "Add the Tabs component" "Fix the Tabs arrow-key order" "Document the colour tokens" "Add the Dialog component" "Trap focus inside Dialog"
make_history tidepool src/lib.rs "Bounded connection pool" "Health checks every 30 s" "Retry with jittered backoff" \
  "Expose pool metrics" "Close idle connections" "Fix a leak on cancelled checkout" "Document the pool settings" "Add a benchmark harness"

# Longer edits: each file grows from one line to about 90 plausible lines; README.md already has a small edit from demo.sh.
verbs=(Render Cache Parse Fold Trim Wrap Align Merge Sort Hash)
nouns=("the gutter" "hunk headers" "lane colours" "ref labels" "the author column" "the date column" "tab titles" "status hints" "the which-key popup" "the commit message")
tails=("on resize" "once per frame" "without blocking" "when the pane is narrow")
for area in graph diff staging; do
  {
    printf 'revision 0 of %s\n' "$area"
    for ((i = 1; i <= 90; i++)); do
      printf '%s %s %s\n' "${verbs[i % 10]}" "${nouns[(i * 7) % 10]}" "${tails[(i * 3) % 4]}"
    done
  } >"$DEMO_REPO/src/$area.txt"
done

state="$XDG_STATE_HOME/gitunia"
mkdir -p "$state"
entries=""
for dir in "$DEMO_REPO" "$DEMO_WORK/lumen-ui" "$DEMO_WORK/tidepool"; do
  entries+="{\"workingTreePath\":\"$dir\",\"gitDirectory\":\"$dir/.git\",\"commonDirectory\":\"$dir/.git\",\"focusedPane\":\"Graph\"},"
done
printf '{"version":1,"activeTabIndex":0,"tabs":[%s],"recents":[],"pins":[]}\n' "${entries%,}" >"$state/session.json"
