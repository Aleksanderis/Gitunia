using Gitunia.Core.Conflicts;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Panes;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>
/// Lays out the conflict editor (ux-workflows.md, workflow 4, "Conflict editor"), full screen like KDiff3: the base, ours and
/// theirs versions of the whole file side by side on top (fewer panes on a narrow terminal, <c>Tab</c> switches), the
/// whole result below it, clickable key hints at the bottom of the frame. The top border carries the file and the
/// position (<c>conflict 2 of 5</c>); the status bar below the frame keeps the key hints of the keyboard.
/// </summary>
public static partial class ConflictEditorFrameBuilder
{
    /// <summary>The narrowest terminal the editor is drawn on; the keys still work below it.</summary>
    public const int MinimumWidth = 40;

    /// <summary>The shortest frame (the terminal minus the status bar) the editor is drawn on.</summary>
    public const int MinimumHeight = 11;

    /// <summary>The terminal width from which the base, ours and theirs are drawn side by side.</summary>
    public const int ThreePaneFromWidth = 100;

    /// <summary>The terminal width from which two version panes are drawn side by side (below it, one).</summary>
    public const int TwoPaneFromWidth = 66;

    private const int ChromeRows = 5;
    private const int MinimumPaneRows = 2;
    private const int VersionShareOf = 20;
    private const int VersionShare = 9;
    private const string DiscardHint = "Esc again discards your changes";

    /// <summary>
    /// Where the parts sit at a screen size, or null when the screen is too small to draw the editor.
    /// </summary>
    /// <param name="state">The editor.</param>
    /// <param name="screenWidth">Columns of the terminal.</param>
    /// <param name="frameHeight">Rows available to the frame: the terminal height minus the status bar.</param>
    public static ConflictEditorLayout? LayoutFor(ConflictEditorState state, int screenWidth, int frameHeight)
    {
        if (ViewportFor(screenWidth, frameHeight) is not { } viewport)
        {
            return null;
        }

        return new ConflictEditorLayout(
            screenWidth,
            PanesFor(state, screenWidth),
            viewport.VersionRows,
            viewport.ResultRows);
    }

    /// <summary>The rows of the panes, the same in every state: null when the screen is too small.</summary>
    public static ConflictViewport? ViewportFor(int screenWidth, int frameHeight)
    {
        if (screenWidth < MinimumWidth || frameHeight < MinimumHeight)
        {
            return null;
        }

        var available = frameHeight - ChromeRows;
        var versionRows = Math.Max(MinimumPaneRows, available * VersionShare / VersionShareOf);

        return new ConflictViewport(versionRows, available - versionRows);
    }

    /// <summary>The frame for a screen, or null when the screen is too small to show it.</summary>
    public static OverlayFrame? Build(
        ConflictEditorState state,
        int screenWidth,
        int frameHeight,
        GraphGlyphSet glyphs)
    {
        if (state.Hunks.Count == 0 || LayoutFor(state, screenWidth, frameHeight) is not { } layout)
        {
            return null;
        }

        var view = state.Follow(layout.VersionRows, layout.ResultRows);
        var widths = PaneWidths(layout);
        var lines = new List<StyledLine>
        {
            TopBorder(Title(view), layout.Width, glyphs),
            HeaderLine(view, layout, widths, glyphs),
        };
        for (var row = 0; row < layout.VersionRows; row++)
        {
            lines.Add(VersionLine(view, layout, widths, view.TopScroll + row, glyphs));
        }

        lines.Add(Rule(layout.Width, glyphs, DividerColumns(widths)));
        lines.Add(ResultHeader(view, layout.Width, glyphs));
        lines.AddRange(ResultLines(view, layout, glyphs));
        lines.Add(OverlayBox.Bottom(layout.Width, glyphs));

        return new OverlayFrame(0, 0, lines);
    }

    /// <summary>What a click at a frame line and column hit; null when nothing clickable.</summary>
    public static ConflictTarget? TargetAt(
        ConflictEditorState state,
        int frameLine,
        int frameColumn,
        int screenWidth,
        int frameHeight)
    {
        if (LayoutFor(state, screenWidth, frameHeight) is not { } layout)
        {
            return null;
        }

        var followed = state.Follow(layout.VersionRows, layout.ResultRows);
        var inner = frameColumn - 1;
        if (inner < 0 || inner >= OverlayBox.InnerWidth(layout.Width))
        {
            return null;
        }

        var resultHeader = ConflictEditorLayout.VersionStartLine + layout.VersionRows + 1;
        if (frameLine == ConflictEditorLayout.VersionStartLine - 1)
        {
            return PaneAt(layout, inner) is { } pane ? ConflictTarget.OfHeader(pane) : null;
        }

        if (frameLine >= ConflictEditorLayout.VersionStartLine
            && frameLine < ConflictEditorLayout.VersionStartLine + layout.VersionRows)
        {
            var row = followed.TopScroll + frameLine - ConflictEditorLayout.VersionStartLine;

            return PaneAt(layout, inner) is { } pane ? ConflictTarget.OfVersionRow(pane, row) : null;
        }

        if (frameLine == resultHeader)
        {
            return ConflictTarget.OfHeader(ConflictPane.Result);
        }

        if (frameLine >= layout.ResultStartLine && frameLine < layout.ResultStartLine + layout.ResultRows)
        {
            var line = followed.ResultScroll + frameLine - layout.ResultStartLine;

            return ConflictTarget.OfResultLine(line, ResultColumn(followed, layout, line, inner));
        }

        return null;
    }

    /// <summary>
    /// The result line and column under the pointer of a drag that began in the result; a pointer above or below the
    /// shown lines gives the line just past them, so the selection scrolls there. Null when the screen shows no editor.
    /// </summary>
    public static ConflictTarget? ResultDragAt(
        ConflictEditorState state,
        int frameLine,
        int frameColumn,
        int screenWidth,
        int frameHeight)
    {
        if (LayoutFor(state, screenWidth, frameHeight) is not { } layout)
        {
            return null;
        }

        var followed = state.Follow(layout.VersionRows, layout.ResultRows);
        var row = Math.Clamp(frameLine - layout.ResultStartLine, -1, layout.ResultRows);
        var line = Math.Clamp(followed.ResultScroll + row, 0, Math.Max(0, followed.ResultLineCount - 1));

        return ConflictTarget.OfResultLine(line, ResultColumn(followed, layout, line, frameColumn - 1));
    }

    /// <summary>True for a frame line above or below the result's lines.</summary>
    public static bool IsPastResult(
        ConflictEditorState state,
        int frameLine,
        int screenWidth,
        int frameHeight) =>
        LayoutFor(state, screenWidth, frameHeight) is { } layout
        && (frameLine < layout.ResultStartLine || frameLine >= layout.ResultStartLine + layout.ResultRows);

    /// <summary>
    /// The frame cell of the typing caret in the result; null when the screen shows no editor or the cursor's line is
    /// scrolled out.
    /// </summary>
    public static System.Drawing.Point? CaretAt(
        ConflictEditorState state,
        int screenWidth,
        int frameHeight)
    {
        if (LayoutFor(state, screenWidth, frameHeight) is not { } layout)
        {
            return null;
        }

        var followed = state.Follow(layout.VersionRows, layout.ResultRows);
        var row = followed.Result.Editor.CursorRow - followed.ResultScroll;
        if (row < 0 || row >= layout.ResultRows)
        {
            return null;
        }

        var prefix = ConflictPaneRows.ResultPrefixWidth(state);
        var column = MessageEditorRenderer.CaretColumn(
            followed.Result.Editor,
            OverlayBox.InnerWidth(layout.Width) - prefix);

        // One column of border before the text.
        return new System.Drawing.Point(1 + prefix + column, layout.ResultStartLine + row);
    }

    /// <summary>
    /// The aligned row of a version pane under a frame line while a drag goes on: a line above or below the version
    /// panes gives the first or last row shown, so the selection keeps growing; null when the screen shows no editor.
    /// </summary>
    public static int? VersionRowAtLine(
        ConflictEditorState state,
        int frameLine,
        int screenWidth,
        int frameHeight)
    {
        if (LayoutFor(state, screenWidth, frameHeight) is not { } layout)
        {
            return null;
        }

        var followed = state.Follow(layout.VersionRows, layout.ResultRows);
        var shown = Math.Clamp(
            frameLine - ConflictEditorLayout.VersionStartLine,
            0,
            layout.VersionRows - 1);

        return Math.Clamp(followed.TopScroll + shown, 0, Math.Max(0, state.Alignment.RowCount - 1));
    }

    // The cursor's own line is scrolled sideways while it is drawn with the cursor (the active result pane).
    private static int ResultColumn(ConflictEditorState followed, ConflictEditorLayout layout, int line, int inner)
    {
        var prefix = ConflictPaneRows.ResultPrefixWidth(followed);
        var offset = 0;
        if (followed.ActivePane == ConflictPane.Result && line == followed.Result.Editor.CursorRow)
        {
            offset = MessageEditorRenderer.ScrollOffset(
                followed.Result.Editor,
                OverlayBox.InnerWidth(layout.Width) - prefix);
        }

        return Math.Max(0, inner - prefix) + offset;
    }

    // The version pane under a column inside the borders; the dividers between the panes belong to none.
    private static ConflictPane? PaneAt(ConflictEditorLayout layout, int innerColumn)
    {
        var widths = PaneWidths(layout);
        var start = 0;
        for (var index = 0; index < widths.Count; index++)
        {
            if (innerColumn < start)
            {
                return null;
            }

            if (innerColumn < start + widths[index])
            {
                return layout.Panes[index];
            }

            start += widths[index] + 1;
        }

        return null;
    }

    private static List<ConflictPane> PanesFor(ConflictEditorState state, int screenWidth)
    {
        var focus = state.ActivePane == ConflictPane.Result ? state.TopPane : state.ActivePane;
        if (screenWidth >= ThreePaneFromWidth)
        {
            return [ConflictPane.Base, ConflictPane.Ours, ConflictPane.Theirs];
        }

        if (screenWidth < TwoPaneFromWidth)
        {
            return [focus];
        }

        return focus == ConflictPane.Base
            ? [ConflictPane.Base, ConflictPane.Ours]
            : [ConflictPane.Ours, ConflictPane.Theirs];
    }

    // The columns of each version pane; the dividers between them take one column each.
    private static List<int> PaneWidths(ConflictEditorLayout layout)
    {
        var count = layout.Panes.Count;
        var inner = OverlayBox.InnerWidth(layout.Width);
        var each = (inner - (count - 1)) / count;
        var widths = Enumerable.Repeat(each, count).ToList();
        widths[count - 1] = inner - (count - 1) - (each * (count - 1));

        return widths;
    }

    private static List<int> DividerColumns(List<int> widths)
    {
        var columns = new List<int>();
        var position = 0;
        for (var index = 0; index < widths.Count - 1; index++)
        {
            position += widths[index];
            columns.Add(position);
            position++;
        }

        return columns;
    }
}
