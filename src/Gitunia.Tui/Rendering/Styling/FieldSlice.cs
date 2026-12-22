using Gitunia.Core.Editing;

namespace Gitunia.Tui.Rendering.Styling;

/// <summary>
/// The part of a one-line field that is drawn, kept on one of its segments (the caret cell, or the text of a filter
/// that is not being typed), so the mouse can tell which character a column is.
/// </summary>
/// <param name="Text">The whole text.</param>
/// <param name="Start">Index in <paramref name="Text"/> of the first drawn character.</param>
/// <param name="Shown">What is drawn from there, caret cell included.</param>
/// <param name="Lead">Columns of <paramref name="Shown"/> before the segment that carries this.</param>
/// <param name="PrefixWidth">Columns of fixed text before the field that belong to it for a click.</param>
/// <param name="Idle">Set when the field is not being typed.</param>
public sealed record FieldSlice(
    string Text,
    int Start,
    string Shown,
    int Lead,
    int PrefixWidth,
    IdleField? Idle = null)
{
    /// <summary>The index into the text under a column.</summary>
    /// <param name="column">
    /// The column, counted from the first drawn character; outside it for a drag past the field.
    /// </param>
    /// <param name="isDrag">A drag past an end goes one character further, so a long text scrolls.</param>
    public int IndexAt(int column, bool isDrag)
    {
        if (column < 0)
        {
            return isDrag ? PromptCaret.Previous(Text, Start) : Start;
        }

        var used = 0;
        for (var at = 0; at < Shown.Length; at = PromptCaret.Next(Shown, at))
        {
            used += TextWidth.Of(Shown[at..PromptCaret.Next(Shown, at)]);
            if (column < used)
            {
                return Math.Min(Text.Length, Start + at);
            }
        }

        var end = Math.Min(Text.Length, Start + Shown.Length);

        return isDrag ? PromptCaret.Next(Text, end) : end;
    }
}

/// <summary>A field drawn in a line or a view.</summary>
/// <param name="Column">Column of its first drawn character.</param>
/// <param name="Slice">What is drawn.</param>
/// <param name="Room">
/// Columns from <paramref name="Column"/> that are the field's: up to whatever follows it on the row.
/// </param>
public readonly record struct FieldPlace(int Column, FieldSlice Slice, int Room)
{
    /// <summary>Whether a column of the view counts as a click on the field.</summary>
    /// <param name="column">The column.</param>
    public bool Holds(int column) => column >= Column - Slice.PrefixWidth && column < Column + Room;
}
