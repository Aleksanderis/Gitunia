# Stills for the navigation image cards (VHS "Screenshot"), recorded by scripts/demo.sh --tape cards.tape --out <dir> on the same
# throwaway repository and tabs as navigation.tape; scripts/make-cards.sh turns them into cards. The cards.gif it also writes is not used.
Output cards.gif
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
Sleep 1s

# Counts: ten rows down.
Type "10j"
Sleep 800ms
Screenshot raw-counts.png

# Quick jump: type some text and every matching row in view gets a one-letter label.
Type " j"
Sleep 300ms
Type@80ms "Merge"
Sleep 800ms
Screenshot raw-quick.png
Escape
Sleep 500ms

# Jump to a ref: the prompt with a name typed.
Type " J"
Sleep 300ms
Type@80ms "multiply"
Sleep 800ms
Screenshot raw-jump.png
Enter
Sleep 800ms

# Tabs: L goes to tab 2.
Type "L"
Sleep 800ms
Screenshot raw-tabs.png
Type "1gt"
Sleep 800ms

# The diff from the file list: j onto the long diff, D three times.
Type " s"
Sleep 900ms
Type "j"
Sleep 600ms
Type@300ms "DDD"
Sleep 800ms
Screenshot raw-diff.png
