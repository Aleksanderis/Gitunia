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
                    return new FieldPlace(column - slice.Lead, slice);
                }

                column += TextWidth.Of(segment.Text);
            }

            return null;
        }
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
