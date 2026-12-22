namespace Gitunia.Tui.Rendering.Styling;

/// <summary>One line of the screen: styled segments that together fill exactly the line width.</summary>
/// <param name="Segments">The pieces, left to right.</param>
/// <param name="IsSelected">The row is the selection of its list (the view highlights the whole row).</param>
public sealed record StyledLine(IReadOnlyList<StyledSegment> Segments, bool IsSelected = false)
{
    /// <summary>The line as plain text (what a snapshot test compares).</summary>
    public string Text => string.Concat(Segments.Select(segment => segment.Text));

    /// <summary>The one-line field the line draws, its column in the line; null without one.</summary>
    public FieldPlace? Field
    {
        get
        {
            var column = 0;
            foreach (var segment in Segments)
            {
                if (segment.Field is { } slice)
                {
                    return new FieldPlace(column - slice.Lead, slice, RoomOf(column - slice.Lead, slice));
                }

                column += TextWidth.Of(segment.Text);
            }

            return null;
        }
    }

    // A filter that is not typed is only its text (and the cell after it); a typed one also the blank room after it,
    // up to the next words of the row (a count, a key hint, the border).
    private int RoomOf(int start, FieldSlice slice)
    {
        var shown = TextWidth.Of(slice.Shown);
        if (slice.Idle is not null)
        {
            return shown + 1;
        }

        var column = 0;
        foreach (var segment in Segments)
        {
            if (column >= start + shown && !string.IsNullOrWhiteSpace(segment.Text))
            {
                break;
            }

            column += TextWidth.Of(segment.Text);
        }

        return column - start;
    }

    /// <summary>The line's text caret, where the terminal cursor goes; null without one.</summary>
    public LineCaret? BarCaret
    {
        get
        {
            var column = 0;
            foreach (var segment in Segments)
            {
                if (segment.IsBarCaret)
                {
                    return new LineCaret(column, segment.FieldSelection);
                }

                column += TextWidth.Of(segment.Text);
            }

            return null;
        }
    }
}
