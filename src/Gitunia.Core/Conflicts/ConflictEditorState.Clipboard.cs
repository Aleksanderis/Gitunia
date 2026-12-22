using Gitunia.Core.Editing;

namespace Gitunia.Core.Conflicts;

public sealed partial record ConflictEditorState
{
    /// <summary>
    /// The line under the cursor of the active pane as whole lines to copy (<c>yy</c>); null on a filler row of a
    /// version pane, which has no text.
    /// </summary>
    public ConflictYank? YankLine()
    {
        if (IsVersionPane)
        {
            return Alignment.TextAt(Row, ActivePane) is { } text ? new ConflictYank(text, true) : null;
        }

        return new ConflictYank(Result.Editor.Lines[Result.Editor.CursorRow], true);
    }

    /// <summary>
    /// The lines of the Visual selection of the active version pane (every selected row that has text, also outside
    /// the current conflict, unlike a take); null when none has.
    /// </summary>
    public ConflictYank? YankSelectedRows()
    {
        if (Anchor is null || !IsVersionPane)
        {
            return null;
        }

        var lines = new List<string>();
        for (var row = SelectionStart; row <= SelectionEnd; row++)
        {
            if (Alignment.TextAt(row, ActivePane) is { } text)
            {
                lines.Add(text);
            }
        }

        return lines.Count == 0 ? null : new ConflictYank(string.Join('\n', lines), true);
    }

    /// <summary>The text selected in the result (by mouse or Shift with a movement key); null when none.</summary>
    public ConflictYank? YankResultSelection() =>
        Result.Editor.HasSelection ? new ConflictYank(Result.Editor.SelectedText, false) : null;

    /// <summary>The far end of a mouse selection in the result follows the pointer.</summary>
    /// <param name="line">The result line.</param>
    /// <param name="column">The display column in the line.</param>
    public ConflictEditorState ExtendResultSelection(int line, int column) =>
        ApplyText(new TextDragged(line, column)).Editor;
}
