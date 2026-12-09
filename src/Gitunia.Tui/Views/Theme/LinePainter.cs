using Gitunia.Tui.Rendering.Styling;
using Terminal.Gui.ViewBase;

namespace Gitunia.Tui.Views.Theme;

/// <summary>Draws a <see cref="StyledLine"/> into a view at a position.</summary>
public static class LinePainter
{
    public static void Paint(View view, StyledLine line, int column, int row, bool isFocused, bool isRange = false, bool isRangeCursor = false)
    {
        view.Move(column, row);
        foreach (var segment in line.Segments)
        {
            var highlight = HighlightOf(segment, line, isFocused, isRange, isRangeCursor);
            view.SetAttribute(Palette.For(segment, highlight));
            view.AddStr(segment.Text);
        }

        PaintFocusEdge(view, line, column, row, isFocused && !isRange);
    }

    // The focused row's blank padding cell, left side or else right side (the graph starts at the frame), in the accent (#1519).
    private static void PaintFocusEdge(View view, StyledLine line, int column, int row, bool isFocusedRow)
    {
        if (!isFocusedRow || !line.IsSelected || line.Segments.Count == 0 || Palette.FocusEdge() is not { } edge)
        {
            return;
        }

        var text = line.Text;
        var width = TextWidth.Of(text);
        if (text.StartsWith(' '))
        {
            view.Move(column, row);
        }
        else if (text.EndsWith(' ') && width > 1)
        {
            view.Move(column + width - 1, row);
        }
        else
        {
            return;
        }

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
