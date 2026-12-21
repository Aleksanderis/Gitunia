# "Mark and compare" clip for social posts (VHS). Run it through scripts/demo.sh --tape compare.tape, which sets DEMO_BIN and DEMO_REPO.
# Same theme, font and size as demo.tape.
Output compare.gif
Output compare.mp4
Set Shell "bash"
Set FontSize 16
Set Width 1800
Set Height 1000
Set Padding 8
Set Framerate 20
Set TypingSpeed 70ms
Set Theme "Catppuccin Mocha"

Hide
Type 'clear; exec "$DEMO_BIN" "$DEMO_REPO"'
Enter
Sleep 2s
# The cursor starts on the top row (uncommitted changes); one down is main.
Type "ggj"
Sleep 500ms
Show

# On main: mark it (the row gets [mark]).
Sleep 1000ms
Type " ="
Sleep 1500ms

# Jump back down to the tip of feature/multiply, which is ahead of main's merge base: the Changes tab lists what differs.
Type@120ms "16j"
Sleep 1800ms

# Into the file list: the diff of each file shows beside it.
Ctrl+l
Sleep 1000ms
Type "j"
Sleep 1500ms
Type "j"
Sleep 1500ms

# Back to the graph and end the comparison.
Ctrl+h
Sleep 500ms
Escape
Sleep 1200ms
