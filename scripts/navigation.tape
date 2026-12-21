# Keyboard navigation clip for social posts (VHS). Run it through scripts/demo.sh --tape navigation.tape, which sets DEMO_BIN and
# runs scripts/navigation.setup.sh (three tabs, longer uncommitted edits). Annotate it with scripts/tape-annotate.sh; the cue
# comments below ("# @section", "# @key", "# @at", "# @box") are read by it (see docs/testing.md, "Recording clips for posts").
# Same theme, font and size as demo.tape.
Output navigation.gif
Output navigation.mp4
Set Shell "bash"
Set FontSize 16
Set Width 1800
Set Height 1000
Set Padding 8
Set Framerate 20
Set TypingSpeed 70ms
Set Theme "Catppuccin Mocha"

Hide
Type 'clear; exec "$DEMO_BIN"'
Enter
Sleep 2s
Show

# The starting screen, held before the first key.
Sleep 1500ms

# 1. Counts. The caption comes 0.5 s before the first key.
# @section Move like vim, counts work
Sleep 500ms
# @key 10j
Type "10j"
Sleep 800ms
# @key 5k
Type "5k"
Sleep 1200ms

# 2. Big jumps.
# @section Half pages, bottom and top
Sleep 500ms
# @key Ctrl-d
Ctrl+d
Sleep 800ms
# @key Ctrl-u
Ctrl+u
Sleep 800ms
# @key G
Type "G"
Sleep 800ms
# @key gg
Type "gg"
Sleep 1200ms

# 3. Jump to a ref, then to a hash.
# @section Jump to a branch or hash
Sleep 500ms
# @key <space>J
Type " J"
Sleep 300ms
# @key multiply
Type@80ms "multiply"
Sleep 300ms
# @key Enter
Enter
Sleep 800ms
# @key <space>J
Type " J"
Sleep 300ms
# @key a90fa68
Type@80ms "a90fa68"
Sleep 300ms
# @key Enter
Enter
Sleep 1200ms

# 4. Panes: Ctrl-h goes to the sidebar, Ctrl-l back to the graph, Ctrl-j down to the file list, Ctrl-k back up.
# The strip moves right so it stays clear of the file list's outline.
# @section Move between panes
# @at 1120
Sleep 500ms
# @key Ctrl-h
# @box 36 52 360 588 | Sidebar | 52 600
Ctrl+h
Sleep 800ms
# @key Ctrl-l
# @box 410 52 1356 588 | Graph | 1130 600
Ctrl+l
Sleep 800ms
# @key Ctrl-j
# @box 36 659 578 291 | File list | 52 912
Ctrl+j
Sleep 800ms
# @key Ctrl-k
# @box 410 52 1356 588 | Graph | 1130 600
Ctrl+k
Sleep 800ms
# @box off
Sleep 500ms
# @at 900

# 5. Tabs.
# @section Switch tabs
Sleep 500ms
# @key L
Type "L"
Sleep 800ms
# @key L
Type "L"
Sleep 800ms
# @key H
Type "H"
Sleep 800ms
# @key 1gt
Type "1gt"
Sleep 1200ms

# 6. The diff from the file list: the cursor stays on diff.txt while D scrolls the diff.
# @section Scroll the diff, stay on the file
Sleep 500ms
# @key <space>s
Type " s"
Sleep 800ms
# @key j
Type "j"
# @box 36 71 580 21 | File cursor stays here | 300 140
Sleep 800ms
# @key D
Type "D"
Sleep 300ms
# @key D
Type "D"
Sleep 300ms
# @key D
Type "D"
Sleep 800ms
# @key U
Type "U"
Sleep 300ms
# @key U
Type "U"
Sleep 300ms
# @key U
Type "U"
Sleep 800ms
# @box off
# The closing screen, held about 2 s.
Sleep 2000ms
