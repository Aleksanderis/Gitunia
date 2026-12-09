using Gitunia.Tui.Rendering.Styling;
using Terminal.Gui.ViewBase;

namespace Gitunia.Tui.Views.Theme;

/// <summary>Draws a <see cref="StyledLine"/> into a view at a position.</summary>
public static class LinePainter
{
    public static void Paint(View view, StyledLine line, int column, int row, bool isFocused, bool isRange = false, bool isRangeCursor = false, bool edgeOnRight = false)
    {
        view.Move(column, row);
        foreach (var segment in line.Segments)
        {
            var highlight = HighlightOf(segment, line, isFocused, isRange, isRangeCursor);
            view.SetAttribute(Palette.For(segment, highlight));
            view.AddStr(segment.Text);
        }

        PaintFocusEdge(view, line, column, row, isFocused && !isRange, edgeOnRight);
    }

    /// <summary>
    /// The column of the accent edge cell of a focused selected row (#1519): the first cell of the line, or the last one when
    /// <paramref name="onRight"/> (the graph starts at the frame), provided that cell is a blank padding space; none otherwise.
    /// </summary>
    public static int? FocusEdgeColumn(StyledLine line, int column, bool isFocusedRow, bool onRight)
    {
        if (!isFocusedRow || !line.IsSelected)
        {
            return null;
        }

        var text = line.Text;
        if (onRight)
        {
            return text.Length > 1 && text.EndsWith(' ') ? column + TextWidth.Of(text) - 1 : null;
        }

        return text.StartsWith(' ') ? column : null;
    }

    private static void PaintFocusEdge(View view, StyledLine line, int column, int row, bool isFocusedRow, bool onRight)
    {
        if (FocusEdgeColumn(line, column, isFocusedRow, onRight) is not { } edgeColumn || Palette.FocusEdge() is not { } edge)
        {
            return;
        }

        view.Move(edgeColumn, row);
        view.SetAttribute(edge);
        view.AddStr(" ");
    }

    // A segment can override its line (two columns on one line, only one of them has the selection).
    private static SegmentHighlight HighlightOf(StyledSegment segment, StyledLine line, bool isFocused, bool isRange, bool isRangeCursor) =>
        segment.Selection switch
        {
            SegmentSelection.None => new SegmentHighlight(false, isFocused),
            SegmentSelection.Focused => new SegmentHighlight(true, true),
            SegmentSelection.Dim => new SegmentHighlight(true, false),
            SegmentSelection.Range => new SegmentHighlight(true, isFocused, true),
            _ => new SegmentHighlight(line.IsSelected, isFocused, isRange && line.IsSelected, isRangeCursor && line.IsSelected),
        };
}
