namespace Gitunia.Tui.Rendering.Styling;

/// <summary>What a piece of text means; the view maps a role to colours and text styles, tests ignore it.</summary>
public enum SegmentRole
{
    Plain,

    /// <summary>Part of the commit graph; <see cref="StyledSegment.ColorIndex"/> is the lane.</summary>
    Lane,

    /// <summary>
    /// A branch name in the graph: a chip (a box) in the colour of its branch (#849;
    /// <see cref="StyledSegment.ColorIndex"/>, as for <see cref="Lane"/>) with a readable foreground;
    /// bold and inverse video where there are no colours.
    /// </summary>
    LaneLabel,

    /// <summary>
    /// The rounded or angled end of a <see cref="LaneLabel"/>: a glyph in the fill colour of the label over the row, so it is
    /// never recoloured for contrast on a selected or range row (#1561).
    /// </summary>
    LaneCap,
    Hash,
    Punctuation,
    LocalBranch,
    CurrentBranch,
    RemoteBranch,
    Tag,
    BarButton,

    ActiveTab,

    /// <summary>The selected tab of a pane while the pane has no focus (the bottom pane's tab, or the title of a pane with a single view): a chip like the other tabs, told apart by bold text in the accent colour (bold and underlined where there are no colours).</summary>
    SelectedTab,

    /// <summary>A tab that is not the selected one, in the tab row or the bottom pane's title row: a button, a tinted chip on the bar (underlined where there are no colours, #240).</summary>
    RepositoryTab,

    /// <summary>The key text inside a <see cref="RepositoryTab"/> chip, in bold.</summary>
    RepositoryTabKey,
    StatusMode,

    /// <summary>
    /// The title of the in-progress operation banner: a chip like <see cref="StatusMode"/> in the warning colour.
    /// </summary>
    StatusOperation,

    /// <summary>A key label on the bar's own background (a status bar hint, a footer, a chip on the bar): <see cref="KeyLabel"/> with the surface of the bar.</summary>
    BarKeyLabel,
    Status,
    Faint,

    /// <summary>
    /// What a list says instead of rows: no match, loading, a failure (<see cref="Gitunia.Core.Text.UiTexts"/>). Muted like
    /// <see cref="Faint"/>, but named by meaning so a list's empty state is told apart from a dimmed value.
    /// </summary>
    EmptyText,

    /// <summary>
    /// A whitespace mark of the diff (<c>·</c>, <c>→</c>): much dimmer than <see cref="Faint"/>, still readable.
    /// </summary>
    WhitespaceMark,

    /// <summary>A whitespace mark inside the changed words of an added line.</summary>
    WhitespaceMarkAddedWord,

    /// <summary>A whitespace mark inside the changed words of a removed line.</summary>
    WhitespaceMarkRemovedWord,

    /// <summary>The file name of a name-first file row: bold, so the dimmed directory after it recedes.</summary>
    FileName,

    /// <summary>A failure notice.</summary>
    Error,

    /// <summary>A warning in a body row (not the status bar): yellow bold, the warning colour of the bar's notices.</summary>
    Warning,

    /// <summary>A failure notice in the status bar (the bar's own background).</summary>
    StatusError,

    /// <summary>A success or info notice in the status bar.</summary>
    StatusNotice,

    /// <summary>A running operation's progress or a load in progress on the status bar (<see cref="Loading"/> on the bar's background).</summary>
    StatusProgress,

    /// <summary>A warning notice in the status bar.</summary>
    StatusWarning,

    /// <summary>A success or info notice when new: a filled chip, then <see cref="StatusNotice"/>.</summary>
    StatusNoticeFresh,

    /// <summary>A warning in its first moments, settling to <see cref="StatusWarning"/>.</summary>
    StatusWarningFresh,

    /// <summary>A failure in its first moments, settling to <see cref="StatusError"/>.</summary>
    StatusErrorFresh,

    /// <summary>A heading: a sidebar section, a group header of the palette, help or a menu, a pane title that is not a chip.</summary>
    Heading,

    /// <summary>
    /// A group header inside the help (<c>Move and open</c>): bold and in the second accent (underlined only without colour), so it does not
    /// read as one of the keys under it (#1588).
    /// </summary>
    GroupHeading,

    /// <summary>The name of a folder in a file tree: plain text, so it never reads as a <see cref="Heading"/>.</summary>
    DirectoryName,

    /// <summary>A rule inside a box that splits it into parts (the conflict editor's panes, the settings columns, the file history split); the box's own frame is <see cref="Border"/>.</summary>
    Divider,

    /// <summary>Something that is still loading or being worked out, in a body row; the bar's own is <see cref="StatusProgress"/>.</summary>
    Loading,

    /// <summary>The line between panes while neither side has focus.</summary>
    Border,

    /// <summary>The line between panes while the pane beside it has focus.</summary>
    FocusedBorder,

    /// <summary>A stretch of a pane's top edge inside a title row; <see cref="FrameGrid.ResolveRules"/> replaces it by the frame's own cells.</summary>
    Rule,

    /// <summary>A reference in a commit message that the repository's tracker file turns into a link.</summary>
    Link,

    /// <summary>A file the commit added.</summary>
    FileAdded,

    /// <summary>A file the commit deleted.</summary>
    FileDeleted,

    /// <summary>A file the commit modified, renamed, copied or changed the type of.</summary>
    FileChanged,

    /// <summary>The title bar of an overlay (palette, help, which-key).</summary>
    OverlayTitle,

    /// <summary>
    /// A key label: the keys of a hint, a menu row, the help or the palette, in the accent colour and bold everywhere (#1449).
    /// Only the key text, never the description.
    /// </summary>
    KeyLabel,

    /// <summary>Text that matches the active graph search.</summary>
    SearchMatch,

    /// <summary>An added line of a diff.</summary>
    DiffAdded,

    /// <summary>A removed line of a diff.</summary>
    DiffRemoved,

    /// <summary>The words that changed inside an added line: the line's colour on a tinted background.</summary>
    DiffAddedWord,

    /// <summary>The words that changed inside a removed line: the line's colour on a tinted background.</summary>
    DiffRemovedWord,

    /// <summary>The <c>@@</c> line of a hunk.</summary>
    DiffHunk,

    /// <summary>The bar in the left margin beside the change group under the cursor of the Changes view diff.</summary>
    DiffGroupBar,

    /// <summary>The line that starts a file in a diff.</summary>
    DiffFile,

    /// <summary>Text the user types into a field (see <see cref="FieldRoles"/>): the default text colour, the same in every field.</summary>
    TypedText,

    /// <summary>Typed text on the status bar or a footer bar (the find bars): the typed-text look on the bar's own background.</summary>
    BarTypedText,

    /// <summary>The text cursor of the message editor: a chip like the mode label, so it shows without colour too.</summary>
    Cursor,

    /// <summary>
    /// The text cursor inside a title bar (the help filter): the title chip with its colours swapped, so it stands out
    /// from the chip it sits in; without colour the title is inverse video and the cursor is not.
    /// </summary>
    TitleCursor,

    /// <summary>The key of a quick-jump target, drawn over the character after the match: a chip like the cursor, so it shows without colour too.</summary>
    JumpLabel,
}
