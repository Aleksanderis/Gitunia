#!/usr/bin/env bash
# Builds the keyboard navigation image cards from the stills scripts/cards.tape records (see docs/testing.md, "Recording clips for
# posts"): scripts/demo.sh --tape cards.tape --out <raw-dir>, then scripts/make-cards.sh <raw-dir> <out-dir>.
# Writes <out-dir>/card-counts.png, card-quick.png, card-jump.png, card-tabs.png and card-diff.png (1600 px wide).
# The spotlight regions are pixels of the 1800x1000 screenshots and follow the layout at that size.
set -euo pipefail

[ $# -eq 2 ] || { echo "usage: $0 <raw-dir> <out-dir>" >&2; exit 2; }
raw=$1 out=$2
dir="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$out"

# Counts: only the keys, no outline (the move itself is the graph's cursor, not a place to point at).
"$dir/card.sh" "$raw/raw-counts.png" "$out/card-counts.png" \
  --caption "Move like vim, counts work" --keys "10j|5k|Ctrl-d|G|gg" --hints "10 rows down|5 rows up|half a page|bottom|top" --active 1 \
  --at 340,340
# Quick jump: the one-letter labels on the rows that match.
"$dir/card.sh" "$raw/raw-quick.png" "$out/card-quick.png" \
  --caption "Jump to any visible row" --keys "<space>j|Merge|a" --hints "quick jump|type some text|pick a label" --active 2 \
  --spot 440,70,400,213 --label "One letter per match" --label-at 900,160 --at 520,400
# Jump: the prompt in the status line (it sits at y 965-984).
"$dir/card.sh" "$raw/raw-jump.png" "$out/card-jump.png" \
  --caption "Jump to a branch or hash" --keys "<space>J|multiply|Enter" --hints "jump to a ref|type a name or hash|go" --active 2 \
  --spot 24,964,470,22 --label "Type part of a name or a hash" --label-at 520,964
# Tabs: the tab bar.
"$dir/card.sh" "$raw/raw-tabs.png" "$out/card-tabs.png" \
  --caption "Switch tabs" --keys "L|H|1gt" --hints "next tab|previous tab|tab 1" --active 1 \
  --spot 34,13,474,24 --label "Tabs" --label-at 530,14
# Diff: the file row; the diff is visibly scrolled.
"$dir/card.sh" "$raw/raw-diff.png" "$out/card-diff.png" \
  --caption "Scroll the diff, stay on the file" --keys "D|U" --hints "half a page down|half a page up" --active 1 \
  --spot 35,72,500,19 --label "The file cursor stays here" --label-at 60,150 --at 40,560
