#!/usr/bin/env bash
# Adds a key strip, captions and highlights to a clip recorded from a VHS tape (scripts/demo.sh --tape <name>.tape), for social
# posts. The recording stays the untouched real UI; ffmpeg draws the overlays afterwards. Timing comes from the tape itself: the
# script walks it (Sleep, Type, key lines; t = 0 at the line "Show") and reads cue comments, each in effect from the moment the
# walk reaches it:
#   # @section <caption>                 the caption under the key strip, until the next section (put it 0.5 s before the first key)
#   # @key <keys>                        a key was pressed: it joins the strip (last five keys, newest black on white, older grey)
#   # @at <centre-x>                     where the strip and caption are centred, in pixels of the 1800x1000 frame (default 900)
#   # @box <x> <y> <w> <h> | <label> | <label-x> <label-y>    a thin outline with a label chip; replaces any earlier box
#   # @box off                           removes the box
# Keys are shown as typed: 10j, <space>J, Ctrl-l. See docs/testing.md, "Recording clips for posts".
# Usage: scripts/tape-annotate.sh <tape> <recorded.mp4> <name> <out-dir>
#   writes <out-dir>/<name>.mp4 (H.264 yuv420p +faststart, 1800x1000, no audio) and <out-dir>/<name>.gif (1280 px wide, 15 fps)
#   TAPE_TIMELINE=1 scripts/tape-annotate.sh <tape> x y z   only prints the cue times (to find stills and check the length)
# Needs ffmpeg with drawtext and a monospace font: $GITUNIA_ANNOTATE_FONT, else JetBrains Mono (Nerd Font) via fc-match.
set -euo pipefail

[ $# -eq 4 ] || { echo "usage: $0 <tape> <recorded.mp4> <name> <out-dir>" >&2; exit 2; }
tape=$1 in=$2 name=$3 out=$4
[ -f "$tape" ] || { echo "tape '$tape' not found" >&2; exit 2; }

# Walks the tape and prints "<seconds> <cue>" per cue, then "<seconds> end". A key command costs a few milliseconds of its own.
timeline() {
  awk '
    function secs(v) { if (v ~ /ms$/) { sub(/ms$/, "", v); return v / 1000 } sub(/s$/, "", v); return v + 0 }
    /^Set TypingSpeed / { speed = secs($3); next }
    /^Show$/ { on = 1; next }
    !on { next }
    /^# @/ { sub(/^# /, ""); printf "%.2f %s\n", t, $0; next }
    /^#/ || /^$/ { next }
    /^Sleep / { t += secs($2); next }
    /^Type/ {
      s = speed; if ($1 ~ /@/) { s = $1; sub(/^Type@/, "", s); s = secs(s) }
      q = $0; sub(/^[^"]*"/, "", q); sub(/"[^"]*$/, "", q); t += length(q) * s + 0.008; next
    }
    { t += 0.008 }
    END { printf "%.2f end\n", t }
  ' "$tape"
}
if [ "${TAPE_TIMELINE:-}" = 1 ]; then timeline; exit 0; fi

[ -f "$in" ] || { echo "recording '$in' not found" >&2; exit 2; }
command -v ffmpeg >/dev/null 2>&1 || { echo "missing tool 'ffmpeg'" >&2; exit 3; }
font=${GITUNIA_ANNOTATE_FONT:-$(fc-match -f '%{file}' 'JetBrainsMono Nerd Font:bold' 2>/dev/null || true)}
[ -f "$font" ] || { echo "no font found: set GITUNIA_ANNOTATE_FONT to a .ttf file" >&2; exit 3; }
mkdir -p "$out"

white=ffffff black=000000 gray=808080 red=ff3b3b
strip_size=40 strip_pad=10 strip_y=850 cap_size=26 label_size=22
filter=""
add() { filter+="${filter:+,}$1"; }
# A drawtext option cannot contain a bare colon; text_shaping=0 keeps the font from joining ">=" into one glyph.
esc() { printf '%s' "${1//:/\\:}"; }
# Width of a monospace string: 0.6 em per character, in tenths of a pixel to keep the rounding error small.
width() { echo $(((${#1} * $2 * 6 + 5) / 10)); }

cues=()
mapfile -t cues < <(timeline)
keys=() caption="" cx=900 box="" from=0
for ((c = 0; c < ${#cues[@]}; c++)); do
  read -r t cue <<<"${cues[c]}"
  case $cue in
    "@section "*) caption=${cue#@section } ;;
    "@key "*) keys+=("${cue#@key }") ;;
    "@at "*) cx=${cue#@at } ;;
    "@box off") box="" ;;
    "@box "*) box=${cue#@box } ;;
  esac
  # The state after this cue holds until the next cue's time.
  [ $((c + 1)) -lt ${#cues[@]} ] || break
  read -r to _ <<<"${cues[c + 1]}"
  [ "$to" != "$t" ] || continue
  en="enable='gte(t,$t)*lt(t,$to)'"

  if [ ${#keys[@]} -gt 0 ]; then
    n=${#keys[@]} first=$((n > 5 ? n - 5 : 0)) pre="" key=${keys[n - 1]}
    for ((i = first; i < n - 1; i++)); do pre+="${keys[i]}, "; done
    pw=$(width "$pre" $strip_size) kw=$(width "$key" $strip_size)
    w=$((pw + kw + 2 * strip_pad)) x=$((cx - w / 2))
    add "drawbox=x=$x:y=$strip_y:w=$w:h=$((strip_size + 2 * strip_pad)):color=0x$white@1:t=fill:$en"
    [ -z "$pre" ] || add "drawtext=fontfile=$font:text_shaping=0:text='$(esc "$pre")':x=$((x + strip_pad)):y=$((strip_y + strip_pad)):fontsize=$strip_size:fontcolor=0x$gray:$en"
    add "drawtext=fontfile=$font:text_shaping=0:text='$(esc "$key")':x=$((x + strip_pad + pw)):y=$((strip_y + strip_pad)):fontsize=$strip_size:fontcolor=0x$black:$en"
  fi
  if [ -n "$caption" ]; then
    cw=$(width "$caption" $cap_size)
    add "drawtext=fontfile=$font:text_shaping=0:text='$(esc "$caption")':x=$((cx - cw / 2)):y=$((strip_y + strip_size + 2 * strip_pad + 14)):fontsize=$cap_size:fontcolor=0x$white:box=1:boxcolor=0x$black@1:boxborderw=8:$en"
  fi
  if [ -n "$box" ]; then
    IFS='|' read -r geom label lpos <<<"$box"
    read -r bx by bw bh <<<"$geom"
    read -r lx ly <<<"$lpos"
    label=${label# } label=${label% }
    add "drawbox=x=$bx:y=$by:w=$bw:h=$bh:color=0x$red@1:t=2:$en"
    add "drawtext=fontfile=$font:text_shaping=0:text='$(esc "$label")':x=$lx:y=$ly:fontsize=$label_size:fontcolor=0x$white:box=1:boxcolor=0x$black@0.9:boxborderw=6:$en"
  fi
done

script=$(mktemp)
trap 'rm -f "$script"' EXIT
printf '%s' "$filter" >"$script"
ffmpeg -v error -y -i "$in" -filter_script:v "$script" -c:v libx264 -pix_fmt yuv420p -crf 20 -preset slow -movflags +faststart -an "$out/$name.mp4"
ffmpeg -v error -y -i "$out/$name.mp4" \
  -vf "fps=15,scale=1280:-1:flags=lanczos,split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" "$out/$name.gif"
ls -l "$out/$name.mp4" "$out/$name.gif" >&2
