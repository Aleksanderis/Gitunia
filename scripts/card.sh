#!/usr/bin/env bash
# Turns a screenshot of the real UI (scripts/cards.tape, VHS "Screenshot") into an image card for a social post: the keys that were
# pressed as keycaps with a short hint under each, one caption line, and optionally a spotlight (everything but one region dimmed,
# a thin red outline and a label on it). See docs/testing.md, "Recording clips for posts"; scripts/make-cards.sh has the cards.
# Usage: scripts/card.sh <in.png> <out.png> --caption <text> --keys "a|b|c" [options]
#   --hints "x|y|z"        a hint under each key (same count as --keys)
#   --active <n>           the 1-based key that was just pressed: white, the others grey (default 0: all white)
#   --frame x,y,w,h,name,lx,ly   a thin pale outline around a region (a pane, the tabs) with its name at lx,ly; repeatable
#   --spot x,y,w,h         the region to emphasise: a red outline, in pixels of the 1800x1000 screenshot
#   --dim <0-1>            darken everything except the spot (default 0: no dimming)
#   --label <text> --label-at x,y   a label chip next to the spot
#   --at x,y               top-left of the keycap panel (default: centred horizontally, y 230)
# The output is 1600 px wide. Needs ffmpeg with drawtext and a monospace font ($GITUNIA_ANNOTATE_FONT, else JetBrains Mono via fc-match).
set -euo pipefail

[ $# -ge 2 ] || { sed -n '2,15p' "$0" >&2; exit 2; }
in=$1 out=$2
shift 2
caption="" keys="" hints="" active=0 spot="" dim=0 label="" label_at="" at="" frames=()
while [ $# -gt 0 ]; do
  [ $# -ge 2 ] || { echo "$1 needs a value" >&2; exit 2; }
  case $1 in
    --caption) caption=$2 ;; --keys) keys=$2 ;; --hints) hints=$2 ;; --active) active=$2 ;; --spot) spot=$2 ;;
    --dim) dim=$2 ;; --label) label=$2 ;; --label-at) label_at=$2 ;; --at) at=$2 ;; --frame) frames+=("$2") ;;
    *) echo "unknown option $1" >&2; exit 2 ;;
  esac
  shift 2
done
[ -f "$in" ] || { echo "input '$in' not found" >&2; exit 2; }
[ -n "$caption" ] && [ -n "$keys" ] || { echo "--caption and --keys are required" >&2; exit 2; }
command -v ffmpeg >/dev/null 2>&1 || { echo "missing tool 'ffmpeg'" >&2; exit 3; }
font=${GITUNIA_ANNOTATE_FONT:-$(fc-match -f '%{file}' 'JetBrainsMono Nerd Font:bold' 2>/dev/null || true)}
[ -f "$font" ] || { echo "no font found: set GITUNIA_ANNOTATE_FONT to a .ttf file" >&2; exit 3; }

white=ffffff black=000000 gray=3b3b4d graytext=a6adc8 hint=7f849c red=ff3b3b
f=""
add() { f+="${f:+,}$1"; }
# Monospace width: 0.6 em per character. drawtext needs a colon escaped; text_shaping=0 stops ">=" joining into one glyph.
tw() { echo $(((${#1} * $2 * 6 + 5) / 10)); }
text() { add "drawtext=fontfile=$font:text_shaping=0:text='${1//:/\\:}':x=$2:y=$3:fontsize=$4:fontcolor=0x$5${6:+:box=1:boxcolor=0x$black@0.9:boxborderw=8}"; }

for fr in "${frames[@]}"; do
  IFS=, read -r fx fy fw fh fname flx fly <<<"$fr"
  add "drawbox=x=$fx:y=$fy:w=$fw:h=$fh:color=0xcdd6f4@0.85:t=2"
  text "$fname" "$flx" "$fly" 20 "$white" box
done
if [ -n "$spot" ]; then
  IFS=, read -r sx sy sw sh <<<"$spot"
  if [ "$dim" != 0 ]; then
    d="color=black@$dim:t=fill"
    add "drawbox=x=0:y=0:w=1800:h=$sy:$d"
    add "drawbox=x=0:y=$sy:w=$sx:h=$sh:$d"
    add "drawbox=x=$((sx + sw)):y=$sy:w=$((1800 - sx - sw)):h=$sh:$d"
    add "drawbox=x=0:y=$((sy + sh)):w=1800:h=$((1000 - sy - sh)):$d"
  fi
  add "drawbox=x=$((sx - 2)):y=$((sy - 2)):w=$((sw + 4)):h=$((sh + 4)):color=0x$red@1:t=3"
  if [ -n "$label" ]; then IFS=, read -r lx ly <<<"$label_at"; text "$label" "$lx" "$ly" 26 "$white" box; fi
fi

IFS='|' read -r -a key <<<"$keys"
IFS='|' read -r -a hnt <<<"$hints"
n=${#key[@]} total=0 slot=()
for ((i = 0; i < n; i++)); do
  kw=$(($(tw "${key[i]}" 56) + 50))
  [ $kw -ge 150 ] || kw=150
  hw=$(tw "${hnt[i]:-}" 28)
  slot[i]=$((kw > hw ? kw : hw)) total=$((total + slot[i] + 30))
done
total=$((total - 30))
capw=$(tw "$caption" 44)
pw=$((total + 80))
[ $pw -ge $((capw + 80)) ] || pw=$((capw + 80))
if [ -n "$hints" ]; then cap_y=190; else cap_y=160; fi
ph=$((cap_y + 44 + 30))
if [ -n "$at" ]; then IFS=, read -r px py <<<"$at"; else px=$(((1800 - pw) / 2)) py=230; fi

add "drawbox=x=$px:y=$py:w=$pw:h=$ph:color=0x0b0b14@0.96:t=fill"
add "drawbox=x=$px:y=$py:w=$pw:h=$ph:color=0x45475a@1:t=2"
x=$((px + (pw - total) / 2))
for ((i = 0; i < n; i++)); do
  k=${key[i]} kw=$(($(tw "$k" 56) + 50))
  [ $kw -ge 150 ] || kw=150
  cx=$((x + slot[i] / 2))
  if [ $((i + 1)) -eq "$active" ] || [ "$active" -eq 0 ]; then bg=$white fg=$black hc=$white; else bg=$gray fg=$graytext hc=$hint; fi
  add "drawbox=x=$((cx - kw / 2)):y=$((py + 30)):w=$kw:h=96:color=0x$bg@1:t=fill"
  text "$k" "$((cx - $(tw "$k" 56) / 2))" "$((py + 51))" 56 "$fg"
  [ -z "${hnt[i]:-}" ] || text "${hnt[i]}" "$((cx - $(tw "${hnt[i]}" 28) / 2))" "$((py + 138))" 28 "$hc"
  x=$((x + slot[i] + 30))
done
text "$caption" "$((px + (pw - capw) / 2))" "$((py + cap_y))" 44 "$white"

ffmpeg -v error -y -i "$in" -vf "$f,scale=1600:-1:flags=lanczos" "$out"
echo "$out" >&2
