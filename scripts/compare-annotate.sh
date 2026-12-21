#!/usr/bin/env bash
# Adds key badges, captions and highlight boxes to the "mark and compare" clip recorded by scripts/compare.tape
# (scripts/demo.sh --tape compare.tape), for social posts. The recording itself stays the untouched real UI; the overlays
# are drawn afterwards by ffmpeg, so their timing and positions follow compare.tape (keep the two in step when you edit it).
# Usage: scripts/compare-annotate.sh <compare.mp4> <out-dir>
#   writes <out-dir>/compare.mp4 (H.264, 1800x1000, annotated) and <out-dir>/compare.gif (1280 px wide, annotated)
# Needs ffmpeg with drawtext and a monospace font: $GITUNIA_ANNOTATE_FONT, else JetBrains Mono (Nerd Font) via fc-match.
set -euo pipefail

[ $# -eq 2 ] || { echo "usage: $0 <compare.mp4> <out-dir>" >&2; exit 2; }
in=$1 out=$2
[ -f "$in" ] || { echo "input '$in' not found" >&2; exit 2; }
command -v ffmpeg >/dev/null 2>&1 || { echo "missing tool 'ffmpeg'" >&2; exit 3; }
font=${GITUNIA_ANNOTATE_FONT:-$(fc-match -f '%{file}' 'JetBrainsMono Nerd Font:bold' 2>/dev/null || true)}
[ -f "$font" ] || { echo "no font found: set GITUNIA_ANNOTATE_FONT to a .ttf file" >&2; exit 3; }
mkdir -p "$out"

# Annotation colours: red outlines and text, white key strip, none of the app's own palette (so they do not read as part of the UI).
red=ff2d2d white=ffffff black=000000 gray=808080

filter=""
add() { filter+="${filter:+,}$1"; }
# box <from> <to> <x> <y> <w> <h>: a thin red outline around a region of the screen while t is in [from, to].
box() { add "drawbox=x=$3:y=$4:w=$5:h=$6:color=0x$red@0.95:t=2:enable='between(t,$1,$2)'"; }
# text <from> <to> <x> <y> <size> <colour> <text>: text on a faint dark backing while t is in [from, to].
text() { add "drawtext=fontfile=$font:text='$7':x=$3:y=$4:fontsize=$5:fontcolor=0x$6:box=1:boxcolor=0x$black@0.55:boxborderw=6:enable='between(t,$1,$2)'"; }
# note <from> <to> <x> <y> <text>: a small red label.
note() { text "$1" "$2" "$3" "$4" 16 "$red" "$5"; }

# keys <from> <to> <keys> <caption>: a key was pressed at <from>. The strip shows the last five key combinations, separated
# by commas, the newest in black on white and the older ones greyed; the caption says what the key does.
# A strip chip is sized from the font's advance width (0.6 em for JetBrains Mono).
keys=()
size=40 pad=10 sx=1000 sy=770
step() {
  local from=$1 to=$2 key=$3 caption=$4 n first i pre="" w cw=$((size * 6 / 10))
  if [ -n "$key" ]; then
    keys+=("$key")
    n=${#keys[@]} first=$((n > 5 ? n - 5 : 0))
    for ((i = first; i < n - 1; i++)); do pre+="${keys[i]}, "; done
    w=$(((${#pre} + ${#key}) * cw + 2 * pad))
    add "drawbox=x=$sx:y=$sy:w=$w:h=$((size + 2 * pad)):color=0x$white@1:t=fill:enable='between(t,$from,$to)'"
    [ -z "$pre" ] || add "drawtext=fontfile=$font:text='$pre':x=$((sx + pad)):y=$((sy + pad)):fontsize=$size:fontcolor=0x$gray:enable='between(t,$from,$to)'"
    add "drawtext=fontfile=$font:text='$key':x=$((sx + pad + ${#pre} * cw)):y=$((sy + pad)):fontsize=$size:fontcolor=0x$black:enable='between(t,$from,$to)'"
  fi
  text "$from" "$to" "$sx" 850 24 "$white" "$caption"
}

# Highlights (screen coordinates of the 1800x1000 recording). Times follow compare.tape, t = 0 at the first visible frame.
box 1.14 9.45 406 72 1364 21                                        # the marked row (main)
note 1.14 9.45 1010 74 "marked commit (main)"
box 3.0 9.45 406 374 1364 21                                        # the cursor row (tip of feature/multiply)
note 3.0 9.45 1070 376 "branch tip"
box 3.6 9.45 24 659 592 287                                         # the file list
note 3.6 9.45 40 905 "files that differ between the two commits"
box 3.6 9.45 622 659 1148 287                                       # the diff pane
note 3.6 9.45 640 905 "diff of the selected file"

# What is pressed, and when.
step 0.0 1.0 "" "Cursor on the newest commit, main"
# A thin space (U+2009) between > and = keeps the font from drawing the pair as a ligature (the app does the same).
step 1.0 2.64 "<space>"$'\u2009'"=" "Mark it"
step 2.64 4.8 "16j" "Jump down to the feature branch tip"
step 4.8 5.8 "Ctrl-l" "Focus the file list"
step 5.8 7.37 "j" "Next file, its diff on the right"
step 7.37 8.94 "j" "Next file"
step 8.94 9.44 "Ctrl-h" "Back to the graph"
step 9.44 11.0 "Esc" "End the comparison"

script=$(mktemp)
trap 'rm -f "$script"' EXIT
printf '%s' "$filter" >"$script"
ffmpeg -v error -y -i "$in" -filter_script:v "$script" -c:v libx264 -pix_fmt yuv420p -crf 20 -preset slow -movflags +faststart -an "$out/compare.mp4"
ffmpeg -v error -y -i "$out/compare.mp4" \
  -vf "fps=15,scale=1280:-1:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" "$out/compare.gif"
ls -l "$out/compare.mp4" "$out/compare.gif" >&2
