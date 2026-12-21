# UX: look, colours and config file

*Internal design note for maintainers and agents. Not needed to use or contribute to Gitunia.*

Part of the UX spec; start at [ux.md](ux.md).

## Look and colours

Colours are decided in one place: `PaletteTable` (`Gitunia.Tui.Views`) holds the colours of a scheme and `Palette` says which role uses which colour, so a theme swaps the table and nothing else. The config file's `theme` setting picks the scheme: `auto` (the terminal's own colours, "Following the terminal" below) or the name of a theme file ("Theme files" below). `dark` and `light` are still accepted as the built-in dark and light tables, close to but not identical with the `catppuccin-mocha` and `catppuccin-latte` files; the settings screen shows them as those two themes and keeping the option rewrites the value to the file name.

**Frame.** Every pane is a box and neighbouring boxes share their edges, so the whole screen is one frame split into panes (`FrameGrid`, drawn the same way by the UI and by `--print-frame`):

```
 1 gitunia                                                   <- tab row
╭─ gitunia ────────────┬─ History ──────────────────────────────╮
│  ▾ Branches 2        │ ○─╮  main Merge feature x      Ada ... │
│     feature/x        │ ●  │  Fix parser                       │
├─ Details ─ Changes ─ Files ─ 64d72f2 ─ 3 files ┬─ Diff ... ──┤
│ commit  64d72f2...                             │ @@ -1 +1 @@  │
╰────────────────────────────────────────────────┴─────────────╯
 NORMAL  1/4  j/k gg G Ctrl-d Ctrl-u ? : q                          <- status bar
```

- Rounded outer corners and plain T and cross junctions; the ASCII tier uses `+`, `-` and `|`. Where two boxes meet there is one line, not two.
- Titles sit in the top edge of each box as chips: the sidebar shows the repository name, the graph `History`, the bottom pane its tabs, the commit and the file count, the diff its title and buttons. The bottom pane's title row is the line between the graph and the bottom panes.
- From 100 columns of screen width the History list and the bottom detail and diff panes are padded by two columns (`PanePadding.SpaciousColumns`; the graph on its right side only, its first lane starts next to the frame), the sidebar and narrower screens keep one; the first and last column and the top and bottom edge row belong to the frame.
- Focus: the focused pane's whole box is drawn in the accent colour (bold), every other line in the quiet border colour, and its title chip is the filled accent chip (the others are dim chips). Focus never relies on colour alone: with `NO_COLOR` the focused box is bold.
- Status bar rows (#1588, #1590): one row (mode chip, position, message, then the key hints cut from the right) on screens under 30 rows or 190 columns wide or more; from 30 rows and under 190 columns two rows. The upper row is the hint row, right-aligned (last hint one column from the edge); when the hints do not all fit it they are split in declared order into two balanced halves (about equal width), the second half on the bottom row. The bottom row keeps the mode chip, pending prefix, position, message at the left and the update notice at the right end, with its half of the hints right-aligned between them. Both rows fill the full width in the bar's background, also when blank. Narrower, or with a long message or notice taking the bottom row, hints that fit nowhere are dropped from the end. The frame is one row shorter then (`PaneSizing.StatusRows`, `FrameHeight`), the operation banner sits above both rows and the which-key popup above the banner. Hints click on both rows. At 80x24 nothing changes.
- Layout numbers: the sidebar (clamped 20-36 columns, shown from 60 columns) and the detail/diff split are widths including the padding; drag and the `Ctrl-w` size keys move the shared line.

**Selection and focus.** The selected row is a background tint, never inverse video, so the row keeps its own colours. The focused pane's selection uses the full tint (blue), a pane without focus a quieter grey tint. At 24-bit the focused bar is a clear step from the page (#934): about 1.8:1 against the dark base (`#45475a` on `#1e1e2e`) and about 1.4:1 against the light base (`#c9ced9` on `#eff1f5`); the other dark and light built-in themes follow it (Tokyo Night Storm, Moon and Day, Catppuccin Frappe, #935: about 1.8:1 dark, 1.4:1 light), with text, accent and lane colours nudged lighter or darker where the bar would otherwise cost them their ratio; Solarized Dark stops at about 1.6:1 because a stronger bar would need its text lightened further from the canonical palette (its default text is already lightened for this, #935); the unfocused tint stays near the page. In theme files and `dark`/`light`, text, muted and subtle text keep their ratios on it (4.5 and 4.5/2.0; `auto` follows its contrast level, below), refs, lanes and other accent-coloured text need 3.5 there (a bar that visible cannot also give accents 4.5), and a test checks all of it. The Visual range tint is blended from the bar, so it stays the strongest of the three (a smaller accent share in light themes keeps text readable). The focused pane's selected row also gets one accent-coloured cell at the edge of its padding (#1519): the left padding cell, or the right one where the row starts at the frame (the graph); it is a contrast cue that does not depend on the bar's tint, and is also drawn at 16 colours (accent background), and left out without colours (the selection is reverse video there), in a Visual range and in an unfocused pane; the frameless repository picker rows get it too (`Palette.FocusEdge`, painted by `LinePainter`). The rows of a Visual range are drawn stronger than the selected row: a background one step further towards the accent at 24-bit colour, bold text in every tier, plus reverse video at 16 colours and `NO_COLOR`; the moving end (the cursor row) is also underlined, and a range looks the same whether the pane has focus or not; a changed word in the diff keeps its tint blended 75% toward the range tint, so selected characters stay apart from the word around them (#1176). The active tab, the status mode (`NORMAL`, `INSERT`...) and an overlay's title bar are the same accent chip; the tab row and the status bar sit on a slightly lighter bar; an overlay's frame is accent.

**Repository picker (#880, #1203, #1204, #1205).** A framed overlay like the palette: accent title bar (`Open repository` / `Locate repository`) with a right-aligned count (`11 repositories`, `directories` for a typed path; dropped when the box is too narrow), a query line (`›` prompt, the typed text with its cursor cell or a faint placeholder, and the hint `Tab accepts a path` right-aligned when it fits, the key in the chip key role; the key is that of `picker.complete-path` in the keymap, `Tab` by default, and the hint is left out when the action has none), a blank line, the rows, the error notice, a faint rule and the footer row of chips: left `Enter open` (`Enter locate` while locating a missing repository), `Alt-p pin`/`unpin`, `Alt-d remove` (for the highlighted row), right `Alt-c clone`, `Alt-i init`, `Esc close` (a chip that does not fit is left out, the right group from its left end). The box is at most 100 columns and 20 list lines (headers, spacers and more lines count), centred, and shrinks with the list; below 30 columns or 7 rows it is drawn without a frame (query, rows, notice; no spacers, no hint). Unfiltered lists with more than one source (or a capped one) get group headers: the name in capitals (section-title role) and a rule to the right edge (faint role), with one blank spacer line above each header except the first (a list line that is not a row). Each section is capped (open 6, pinned 6, recent 5, found 3 rows; `PickerListPlan`): a capped header carries the shown count in the faint role (`RECENT  5 of 31`) and the section ends with a selectable line under the glyph column, `▸  26 more` (faint, `>` in ASCII); an expanded section lists every row and ends with `▴  less` (`^`), without a count in its header. On a short terminal the caps shrink (found first, then pinned, open and last recent) down to two rows per section, each keeping its more line; below that the list scrolls. A query or a typed path lists the rows flat, without headers, caps or more lines. While a more or less line is highlighted the footer's first chip reads `Enter expand` or `Enter collapse` and the pin and remove chips are left out. Row: one glyph, two spaces, the name (plain, at most 24 columns, a directory that is not a repository ends in the path separator), the checked-out branch of an open repository (current-branch cyan, at most 20 columns; read from the tab's state, so no git call, and empty on recent, pinned-only, found, missing and detached rows; the whole column is dropped when keeping it would shorten the longest path) and the path right-aligned, muted, home as `~`, cut in the middle (`~/…/aa2`) when it does not fit; every row keeps the last two columns free, and a pinned row whose glyph is not `★` (open or missing) shows `★` there. The glyph is the first that applies and has its own existing role: `!` missing (warning yellow), `●` open (local-branch green), `★` pinned (current-branch cyan), `◷` recent (remote purple), `○` found or directory (muted); the ASCII set uses `!`, `*`, `+`, `~`, `o` and `>` for the prompt (`PickerGlyphs`, in `GraphGlyphSet`). The status bar shows only the mode chip and the highlight position `n/m` while the picker is open (the keys are in the box). No new palette roles.

**Prompt popup pickers (#1422).** The candidate lists of prompt popups (switch branch, push remote, upstream, remote and tag pickers, list-only deletes) share the repository picker's look: the text field starts with the same prompt glyph (`›`, `>` in ASCII) and draws its caret as a cursor cell (#1425: the character under it, a blank at the end, in the cursor chip role; the same in the repository picker query and the sidebar, reflog, blame and settings filter lines; the status-bar find bars and the settings number and folder boxes too; the help filter in the title bar draws it as `TitleCursor`, the title chip with swapped colours, so it stands out from the title)), the highlighted candidate is the selection bar across the box (no text mark), and the `n/m` position is right-aligned in the title bar, left out when the title does not fit. Rows are plain text without glyphs.

**Other filter lines (#1423).** The reflog ref picker and the settings filter line (being typed, and kept with its `N matches`) use the same prompt glyph (#1423); the find-as-you-type bars (`/` search in the reflog footer, blame) keep their `/`, like the status bar ones. The help overlay's section menu keeps its `> ` text mark on the active section: a selection bar is a whole-line style and the menu shares each line with the page beside it, so a bar would also paint the page row.

**Action chips (#1583).** The reflog, blame view and file history show what they do to the highlighted line as chips above the footer, drawn like it (bar background, bold key, then its label), wrapping onto more rows on a narrow terminal. Switches are not chips: they live in the `view ▾` dropdown with `on`/`off`, and the blame title names those in force.

**Roles to colours** (`PaletteTable` has the values): accent blue for headings (`Heading`: sidebar sections, group headers of the palette, help and menus), key labels, diff file headers and the focused frame (bold); folder names plain (`DirectoryName`, not a heading); graph lanes one of 12 colours per branch (6 at 16 colours, none with `NO_COLOR`), commit marks in the lane's colour, branch labels a bold chip filled with the branch colour (text in the theme's chip colour when it reads on it, else black or white; under `auto` always black or white, as on every other chip; inverse video without colours); local branch green, current branch cyan, remote branch purple, tag yellow (remote branches are not red: red means an error or a deletion); hash, date, line numbers, hints and counts muted; diff whitespace marks subtle (muted blended into the background; faint at 16 colours and `NO_COLOR`); changed words the line's colour on a tint of it (`addedWord` / `removedWord`, bold; at 16 colours and `NO_COLOR` bold and underlined); added / removed / modified green / red / yellow, hunk header cyan; errors red bold; a warning marker in an overlay body (the settings row `!`) yellow bold (`Warning`); text typed into a prompt popup plain (the key colour is for keys only); a Confirm shows only what cannot be undone, in red (no restore or undo note, #1480); search match dark text on yellow (black or white under `auto`); key labels (`KeyLabel`, `BarKeyLabel` on the bar's background) accent bold everywhere: status bar, footers, palette, help, which-key, menus, Confirm and title chips (decision 7 of the UI consistency audit, #1449; yellow is for tags, modified files and warnings only); a rule inside a box `Divider` (the border colour); a load in progress `Loading` (`StatusProgress` on the bar); the conflict editor's side titles follow their content (ours red, theirs green, base plain).

**Meaning to role (#1449).** One role per meaning; a role is chosen from this table, never for how it looks.

| Meaning | Role | 24-bit and 16 colours | `NO_COLOR` |
|---|---|---|---|
| Typed text | `TypedText` / `BarTypedText` | plain | plain |
| Caret | `Cursor` / `TitleCursor` | chip | reverse |
| Placeholder, empty text, hint text, count | `Faint` / `Status` | muted | faint |
| Key label | `KeyLabel` / `BarKeyLabel` | accent bold | bold |
| Heading | `Heading` | accent bold | bold |
| Folder name | `DirectoryName` | plain | plain |
| Divider (inside a box) | `Divider` | border | plain |
| Loading | `Loading` / `StatusProgress` | info | faint / italic on the bar |
| Link | `Link` | accent underline | underline |
| Error | `Error` / `StatusError` | red bold | reverse underline |
| Warning | `Warning` / `StatusWarning` | yellow bold | bold |
| Success, notice | `StatusNotice` | green bold | plain (reverse when fresh) |

At 16 colours the six meaning colours (accent, good, bad, remote, warn, info) are six different slots in every table (the light table has remote magenta and warn yellow; the classic console swaps accent and info to bright cyan and bright blue); muted text, hints and borders deliberately share bright black (they all mean "recede"), and the focused selection bar is told apart from muted text by the lighter muted-on-selection colour. Without colours each look has one use: reverse is the focused selection and chips, underline the unfocused selection, reverse underline errors, italic inactive tabs and hint chips (underline on the classic Windows console, which draws no italic), bold the selected tab of a pane without focus, so the three never share a plain underline.

**Colour depth.** The scheme follows the terminal. 24-bit (`COLORTERM=truecolor`, also used for 256-colour terminals because Terminal.Gui has no 256-colour output of its own): the terminal's own colours (`theme = auto`), a theme file or the Catppuccin `dark` and `light` tables, checked by tests for a contrast ratio of at least 4.5 on a typical dark and light terminal background (3.0 for dividers), also on selected rows (`auto` has its own ratios per contrast level, below). 16-colour (`TERM` without `256color`, or a driver that cannot do 24-bit; a terminal that sets no `COLORTERM`, for example over ssh, gets it: set `COLORTERM=truecolor` to force 24-bit): only the 16 named colours, so the terminal's own theme decides the exact look; the focused selection is bright black (bold; blue in the classic Windows console), the unfocused one underlined; inactive tabs and hint chips are italic. `NO_COLOR` or `TERM=dumb`: text styles only (reverse video for the selection, underline when unfocused, italic for tab buttons and hint chips, bold for the selected tab of an unfocused pane, error reverse underline, warning bold, progress italic, notice plain, bold underline for search matches, underline for the current branch).
**Following the terminal (#1548).** `theme = auto` (the default) builds the 24-bit table from the terminal's answers to OSC 10 (text), OSC 11 (background) and OSC 4 (the 16 palette colours), read before the UI starts (one write, ended by the DA1 reply, 50 ms timeout; skipped when not interactive, at `NO_COLOR` and for `TERM` `dumb` or `linux`; elsewhere than on Windows also for `TERM` unset; on Windows asked only in Windows Terminal (`WT_SESSION`, #1549), with virtual terminal input and output on for the query). `PaletteTable.Terminal` does it:

- The page and the body text stay the terminal's default; only if its text does not reach the ratio of the contrast level is it moved (at `readable` and `high` on the page and on tinted rows).
- A branch label of the graph is filled with its lane colour; its text is black or white, whichever reads better on that fill (#1561). Its caps (role `LaneCap`) are the fill colour on every row state.
- Text on a filled chip (mode badge, active tab, focused title, fresh notice, operation banner, search match) is black or white, whichever reads better on that fill (#1563).
- Accents, lanes and chips are the palette colours 1 to 6 (lanes also the bright ones that differ; the accents never take the bright ones, which several themes fill with greys), each moved towards white or black until it reaches the ratio of the contrast level.
- Muted text, borders, the selection, range, group, bar and tab tints and the changed-word tints are blends of the foreground, the blue or the line colour with the background.
- Contrast level (#1556, config `contrast`, Settings "Auto theme contrast", previewed live; other themes ignore it):

| Level | Text and palette | Accents on the selection bar | Muted | Whitespace marks | Dividers |
|---|---|---|---|---|---|
| `terminal` (default) | 2.0, judged on the page alone (so as the terminal reports them) | 2.0 | 2.0 | 1.5 | 1.5 |
| `readable` | 4.5 | 3.5 | 4.5 | 2.2 | 3.0 |
| `high` | 7.0 | 4.5 | 5.5 | 3.0 | 4.5 |

  At `terminal` a colour is moved only if it is under 2.0 on the page; where a selected or range row, the bar, a tab or a changed word would hide it (under 2.0 there), it is raised for that cell only. The tints are also scaled to the theme: below a 7:1 text contrast they get weaker by the same share, down to half. A ratio that white or black cannot reach gives white or black: at `high`, body text often ends up white (dark) or black (light), and on mid-grey pages several lane colours merge.
- Anything short of all 18 answers, or no answer: the 16 named colours (the terminal maps them to its own theme), light or dark by the background answer, else `COLORFGBG`, else dark.

While the UI runs, a theme change is picked up without a restart: Gitunia turns on colour scheme reports (DEC mode 2031) and focus reports, and after a report or a focus-in (debounced 100 ms) sends the queries again without stopping the UI (one query at a time: a trigger during one asks again after it); the colours are applied when all 18 replies are in and differ, an incomplete set is dropped after 1 s. The light or dark value of the report is ignored (it follows the desktop, not the background). A focus-in asks only a terminal that answered all of them before. Choosing `auto` in the settings screen asks at once. A named theme, `dark` and `light` are never changed by the terminal or by the contrast level.

Limits:

- A theme change with neither a report nor a focus change is not seen (foot or Alacritty changed by a key binding). The next focus change picks up what the terminal then answers.
- tmux over a terminal without mode 2031 keeps its old OSC 10 and 11 answers until it re-attaches, while OSC 4 is already new, and nothing Gitunia can send makes it ask again (measured with a scripted outer terminal, PR for #1550). So under tmux or screen (`TMUX`, or a `TERM` starting with `tmux` or `screen`) an answer whose foreground and background are both unchanged is not applied: the previous colours stay, and Gitunia paints the previous foreground and background itself until an answer with a new pair arrives or the previous colours return, since the terminal's own page is already the new one. Detaching and attaching tmux again gets the new ones. The same rule leaves a change of the palette alone unapplied there until a restart. A Gitunia started after the change and before the re-attach cannot tell and draws the mixed set.
- A reply that the network splits by more than 50 ms arrives as typed keys. No confirm dialog accepts a key a reply holds.
- A terminal that answers slower than the startup timeout gets the 16 named colours.
- A detached tmux answers nothing: 16 named colours until a report or a restart.
- kitty, Alacritty, WezTerm and foot were checked in their source only (#1547).
- Windows Terminal (1.25, #1549) answers all 18 queries and reports focus, but after a scheme change the owner's probe still read the old colours (cause not established); a live change may not be picked up there, and that is accepted. Only the owner's probe script ran there: Gitunia's own reading of the replies, the re-query on focus and reading the new colours after a restart are unverified. Other Windows terminals (conhost, any without `WT_SESSION`) are not asked.

The `theme` setting overrides all this (`light` or `dark`; a theme file's `variant` does the same) at every colour depth except `NO_COLOR`; it tells Gitunia what the terminal looks like, so `light` at 16 colours (where the terminal's own background is kept) is only readable on a light terminal, while at 24 bits the scheme paints its own backgrounds and works on either.

**Theme files (#61).** A theme is a JSON file (comments and trailing commas allowed), so a user adds one without a release.
Built-in themes are the same files, embedded in the binary: `catppuccin-mocha`, `catppuccin-macchiato`, `catppuccin-frappe`, `catppuccin-latte`, `tokyo-night`, `tokyo-night-storm`, `tokyo-night-moon`, `tokyo-night-day`, `gruvbox-dark-hard`, `gruvbox-dark-medium`, `gruvbox-dark-soft`, `gruvbox-light-hard`, `gruvbox-light-medium`, `gruvbox-light-soft`, `dracula`, `nord`, `solarized-dark`, `solarized-light`, `rose-pine`, `rose-pine-moon`, `rose-pine-dawn` (#610).
A user file is `themes/<name>.json` in the config directory; its lower-case file name is the value of `theme`, and it wins over a built-in theme of the same name.
`auto`, `dark` and `light` are reserved.
A file that is unreadable or invalid is not offered, and each reason is reported as a config problem at startup (a `theme` naming it falls back to `auto`).
The files are read and parsed once, at startup; edits show after a restart.

```jsonc
{
  "version": 1,                 // optional; the only format there is, so a later change cannot break old files
  "name": "My Theme",           // optional, defaults to the file name
  "variant": "dark",            // required: dark or light, the side of the terminal the theme is made for
  "colors": {                   // "#rrggbb" only
    // required
    "accent": "#89b4fa", "good": "#a6e3a1", "bad": "#f38ba8", "remote": "#cba6f7", "warn": "#f9e2af", "info": "#89dceb",
    "muted": "#9399b2", "border": "#6c7086", "barBackground": "#181825",
    "selectionFocused": "#45475a", "selectionDim": "#262637",
    "chipForeground": "#11111b", "baseForeground": "#cdd6f4", "baseBackground": "#1e1e2e",
    "lanes": ["#89b4fa", "#a6e3a1", "#f9e2af"],            // the branch colours of the graph, by slot; at least one
    // optional (the default is in parentheses)
    "mutedOnSelection": "#bac2de",    // (muted)
    "subtle": "#5e6277",              // (muted blended 55% into baseBackground: diff whitespace marks)
    "subtleOnSelection": "#8388a0",   // (mutedOnSelection blended 70% into selectionFocused)
    "groupBackground": "#222232",     // (none: the cursor group is marked by its bar only)
    "tabButtonBackground": "#313244", // (selectionFocused; also the background of the selected bottom-pane tab)
    "chipBackground": "#89b4fa",      // (accent)
    "matchForeground": "#11111b",     // (chipForeground)
    "matchBackground": "#f9e2af",     // (warn)
    "addedWord": "#323c3f",           // (good blended into baseBackground, as strongly as the text stays readable)
    "removedWord": "#3e2e40"          // (bad blended into baseBackground likewise)
  },
  // Optional 16-colour mapping, see below.
  "ansi": { "accent": "brightBlue" }
}
```

The built-in values are the published palettes (the Gruvbox, Dracula, Nord, Solarized and Rosé Pine files use the published hex values, all MIT-licensed), except that roles which must meet the contrast tests are moved the least that does it. Roles are the `PaletteTable` colours. Unknown keys are ignored; a missing required role, a malformed colour, an unknown `variant` or `version`, or a bad `ansi` entry refuses the whole file, one problem per reason. The colours are used at 24-bit and 256-colour output, and the base text and background are always painted, so the theme looks the same on any terminal background.

**The 16-colour mapping rule.** At 16 colours the terminal's own palette decides what the named colours look like, so a theme cannot carry its hex values there. The `variant` picks the built-in 16-colour table (dark: bright accents; light: normal-intensity accents), and the optional `ansi` object overrides single roles (`accent`, `good`, `bad`, `remote`, `warn`, `info`, `muted`, `mutedOnSelection`, `border`, `chipBackground`) with one of `black red green yellow blue magenta cyan gray darkGray brightRed brightGreen brightYellow brightBlue brightMagenta brightCyan white` (case-insensitive). Selection and lanes keep the variant's choice; a theme whose `variant` differs from the detected terminal background paints black or white as base. Contrast tests cover every built-in theme at 24-bit, after rounding to the xterm 256-colour palette and at 16 colours; a user theme is not checked.

**Looking at it without the UI.** `gitunia <repository> --print-frame WxH [--diff] --colors truecolor|16|none [--light]` writes the frame with ANSI colours (reads `config.json` like the app; no terminal is asked, so `auto` is Catppuccin Mocha or Latte there). Overlays and the picker are not part of it; open them with `?`, `:` and `Ctrl-t`.

## Config file

`config.json` in the config directory (`$XDG_CONFIG_HOME/gitunia` or `~/.config/gitunia`, see `architecture.md`).
JSON with comments and trailing commas, read with source-generated System.Text.Json.
Unknown properties are ignored, so later sections fit beside `keys`.
The file is read once at startup and never modified by the loader; the settings screen ([ux-settings.md](ux-settings.md)) is the only writer.

```jsonc
{
  // auto (default: the terminal's own colours) or a theme file name such as "catppuccin-mocha" or "tokyo-night".
  // The older values dark and light still work (Catppuccin Mocha and Latte).
  "theme": "auto",
  // Contrast of theme auto: terminal (default, the colours as they are), readable (4.5:1) or high (about 7:1).
  "contrast": "terminal",
  // Tab chips show the checked-out branch after the name (default false: it makes tabs long).
  "tabs": { "showBranch": false },
  // Folders the repository picker scans for repositories (default: Projects, src, code, dev, ... below the home folder).
  "scanRoots": ["~/Projects", "/srv/git"],
  // Ends of the branch labels in the graph: rounded (default) or angled Powerline caps, or none for a plain box.
  // Needs a Nerd Font or Powerline-patched font; a change in the Settings screen applies at once.
  "labelCaps": "rounded",
  // How the graph lines are drawn: light (default, rounded corners) or heavy (thick lines, square corners; box drawing
  // has no heavy arcs). Only the graph lanes change, not the frames; a change in Settings applies at once.
  "laneStyle": "light",
  // The "Uncommitted changes" row above the history while the worktree has changes (default true).
  "showUncommittedRow": true,
  // Hints that teach keys. whichKey: on (default) or off, the popup after a pending chord. statusBar: full (default),
  // minimal (only ? help, : commands, q quit) or off. The keys work either way; a change in Settings applies at once.
  "hints": { "whichKey": "on", "statusBar": "full" },
  // Copy a mouse selection (drag, double or triple click) to the clipboard when you let go (default true).
  "copyOnSelect": true,
  "updateCheck": true,
  // Fetch the remote of the active tab's current branch in the background (default true) every autoFetchMinutes
  // (default 5, 1 to 120); a change in Settings applies at once.
  "autoFetch": true,
  "autoFetchMinutes": 5,
  // Bring the tabs of the last run back (default true); false starts without them.
  "reloadSession": true,
  // A start without a path opens the current directory's repository (default false).
  "openCurrentDirectory": false,
  // Live file watching instead of polling (default false: watches are a limited system resource; read at startup).
  "watchFiles": false,
  "keys": [
    // Bind a free key (mode defaults to Normal, view to Global).
    { "view": "Graph", "key": "J", "action": "list.down" },
    // Replace what a key does.
    { "key": "q", "action": "palette.open" },
    // Unbind: the action "none".
    { "view": "Lists", "key": "gg", "action": "none" }
  ]
}
```

- A step-by-step guide with examples is [customising-keys.md](../customising-keys.md); this section is the reference.
- Entry fields: `mode` (`Normal`, `Visual`, `Insert`, `Command`, `Confirm`), `view` (`Global`, `Lists`, `Graph`, ... as in the [keymap reference](../keymap.md); a view's keys also apply to the views that inherit from it), `key` (notation of the [keymap reference](../keymap.md)), `action` (id from the palette/help, or `none`).
  One entry binds one mode and view; bind a key in Normal and Visual with two entries.
- An entry on a key that already has a binding in that mode and view replaces it; `none` removes it (and uncovers a binding of the parent view, if any). Two entries for the same mode, view and key: the first applies, the second is reported.
- Each entry is checked alone.
  A bad one (unknown mode, view or action, key that does not parse, nothing to unbind, a field of the wrong type such as `"key": 5`, an entry that is not an object) is skipped and reported; the others apply.
  A file that is not valid JSON, is unreadable or is over 1 MB is ignored as a whole.
  The app always starts: the defaults fill in whatever could not be used.
- Conflicts: the engine always waits for a longer chord (no timeout), so a key cannot be both complete and the start of a longer chord (`g` next to `gg`, `gt`).
  An entry that would create that, in its view or any view that inherits from it, is refused with a message naming both keys.
  Unbind the other key first (earlier entry) if you want the shorter one.
- Config can rebind guard rails too (a key for `confirm.yes` in Confirm mode, `Esc`, the quit key); it is the user's file and an entry is accepted as long as no conflict arises.
- Options (#453), read by `OptionsConfigurator` (Core, pure; the folder check is injected).
  `contrast` (#1556): `terminal` (default), `readable` or `high` (any case); another value is reported and `terminal` applies. See "Following the terminal". Applied at once from the settings screen (Appearance).
  `tabs.showBranch`: a boolean; a `tabs` that is not an object or a non-boolean value is reported and false applies.
  `scanRoots`: a list of absolute paths, a leading `~` stands for the home folder; it replaces the conventional folders, an empty list turns discovery off, and the picker scans these folders only (depth and count limits unchanged).
  An entry that is not a string, is relative (never resolved against the process working directory) or is not an existing folder is reported by index (`scanRoots[2]`) and skipped; if no entry of a non-empty list is usable, or the value is not a list, the conventional folders apply.
  `laneStyle`: `light` (default) or `heavy` (any case); another value is reported and `light` applies. The lane glyph table is separate from the frame glyphs (`GraphGlyphSet.ForLane`), so frames, rules and overlays stay light; the ASCII set has one weight. The diagonal lane glyphs stay light in every style.
  `showUncommittedRow` (#1574): a boolean, true by default; another value is reported and true applies. Applied at once from the settings screen (Appearance).
  `labelCaps`: `rounded` (default), `angled` or `none` (any case); another value is reported and `rounded` applies. When the file sets none, the default is `rounded` everywhere, the classic Windows console included (it was `none` there because its font has no Powerline glyphs and the caps drew as empty boxes, #574; the owner chose caps on by default, 2026-11-03, so such a console sets `labelCaps` to `none`); an explicit value always wins. In the classic console only, the 16-colour dark scheme also uses bright cyan instead of bright blue for the accent and the chips, since dark blue is hard to read on its black, plain grey for secondary (muted) text and always white base text so muted grey stays apart (its dark grey is too dim on black), and a blue selection bar instead of bright black, with white text on the focused selected row (grey and magenta on its grey were barely readable, #915). Rounded draws U+E0B6 before and U+E0B4 after each branch label box, angled U+E0B2 and U+E0B0, each one cell in the box colour (needs a Nerd Font or Powerline-patched font); with caps the box has no padding of its own. Only the Unicode tier with colours takes them; the ASCII tier, a no-colour terminal and `none` keep the plain box. A change in the settings screen redraws every tab's graph at once.
  `hints.whichKey` and `hints.statusBar` (#837): `on`/`off` and `full`/`minimal`/`off` (any case); a `hints` that is not an object or another value is reported and the default (`on`, `full`) applies. Off hides the popup only (the pending prefix still shows in the status bar); `minimal` keeps `? help  : commands  q quit`, `off` shows no hints; `?` and `:` always work. Modal hints (confirm answers, editors, the repeat mode) are not affected. With the popup off, a group hint such as `<space>v view options` still shows in `full` but opens no popup (the keys below it work); `minimal` and `off` also drop the conflict-editor hint during a stopped operation. Applied at once from the settings screen (Keys category).
  `copyOnSelect` (#1188): a boolean, true by default; another value is reported and true applies. Applied at once from the settings screen (Keys category). See "Drag to select" in `ux-mouse.md`.
  `updateCheck` (#1292): a boolean, true by default; another value is reported and true applies. Applied at once from the settings screen (Updates category): off clears a shown hint, on asks again (the daily cache decides whether a request goes out). The `GITUNIA_NO_UPDATE_CHECK` environment variable (any non-empty value) turns the check off whatever the file says. The hint itself: status bar, right end, `Gitunia <version> available: <command>` (`UpdateHintText`: the version alone when the rest of the bar would keep under 48 columns, nothing when even that does not fit; not while the repository picker is open). The hint takes its columns from the left part of the bar, so the key hints are cut earlier while it shows.
  `reloadSession` and `openCurrentDirectory` (#1546): booleans, true and false by default; another value is reported and the default applies. Read at startup only.
  `autoFetch` and `autoFetchMinutes` (#1509): a boolean, true by default, and a whole number of minutes from 1 to 120, 5 by default; another value is reported and the default applies. Applied at once from the settings screen (Git category): the scheduler takes the new values and every tab waits a full interval again. Behaviour: ux-workflows.md, workflow 5.
  `watchFiles` (#543): a boolean, false by default (tabs poll, see `git-layer.md`); another value is reported and false applies; it has no row in the settings screen and takes effect after a restart.
  Options are read at startup; the settings screen applies a change at once (and reads the file again when it opens and when the editor row returns).
- Problems appear as warnings at startup (the first in the status bar with a count of the others; `<space>m` keeps the first five).
  The text span of any value is found by `ConfigKeyLocator.Locate` (found, absent, empty, invalid with line, parent not an object; the last duplicate wins), which `ConfigTextEditor` and `ConfigWriter` (#522) use to change one key and keep comments and formatting.

