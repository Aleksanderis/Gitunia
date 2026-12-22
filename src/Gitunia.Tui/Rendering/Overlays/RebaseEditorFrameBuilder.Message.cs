using Gitunia.Core.Lists;
using Gitunia.Core.Rebase;
using Gitunia.Tui.Rendering.Panes;

namespace Gitunia.Tui.Rendering.Overlays;

// Where the text of the reword box is on the screen, for its caret and its mouse.
public static partial class RebaseEditorFrameBuilder
{
    // The text starts under the title, after the border and one blank.
    private const int MessageStartLine = 1;
    private const int MessageStartColumn = 2;

    /// <summary>The caret's place in the frame while a message is typed; null otherwise.</summary>
    public static RebaseTextPlace? MessageCaret(RebaseEditorState state, int screenWidth, int screenHeight)
    {
        if (state.Edit is not { } edit || MessageRows(screenHeight) is not (> 0 and var rows))
        {
            return null;
        }

        var row = edit.Editor.CursorRow - ShownTop(edit, rows);
        var column = MessageEditorRenderer.CaretColumn(edit.Editor, MessageTextWidth(FrameWidth(screenWidth)));

        return new RebaseTextPlace(MessageStartLine + row, MessageStartColumn + column, ShownTop(edit, rows));
    }

    /// <summary>
    /// The line and display column of the message under a frame cell. A cell past the box gives the line just past it,
    /// so a drag scrolls there. Null when no message is being typed.
    /// </summary>
    public static RebaseTextPlace? MessageAt(
        RebaseEditorState state,
        int frameLine,
        int frameColumn,
        int screenWidth,
        int screenHeight)
    {
        if (state.Edit is not { } edit || MessageRows(screenHeight) is not (> 0 and var rows))
        {
            return null;
        }

        var top = ShownTop(edit, rows);
        var row = Math.Clamp(frameLine - MessageStartLine, -1, rows);
        var line = Math.Clamp(top + row, 0, edit.Editor.Lines.Count - 1);
        var offset = line == edit.Editor.CursorRow
            ? MessageEditorRenderer.ScrollOffset(edit.Editor, MessageTextWidth(FrameWidth(screenWidth)))
            : 0;

        return new RebaseTextPlace(line, Math.Max(0, frameColumn - MessageStartColumn) + offset, top);
    }

    /// <summary>True for a frame line of the message's text.</summary>
    public static bool IsMessageLine(int frameLine, int screenHeight) =>
        frameLine >= MessageStartLine && frameLine < MessageStartLine + MessageRows(screenHeight);

    private static int MessageRows(int screenHeight) =>
        Math.Min(MaximumMessageRows, screenHeight - ScreenMargin - MessageChromeRows);

    private static int MessageTextWidth(int width) => OverlayBox.InnerWidth(width) - 1;

    private static int ShownTop(RebaseMessageEdit edit, int rows) =>
        ListViewport.EdgeTopFor(edit.Editor.CursorRow, edit.Top, rows);
}
