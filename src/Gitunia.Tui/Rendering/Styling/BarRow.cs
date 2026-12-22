using Gitunia.Core.Hints;
using Gitunia.Tui.Rendering.Graph;

namespace Gitunia.Tui.Rendering.Styling;

/// <summary>
/// The one layout of a full-width bar row (status bar, operation banner, the key line of a special screen): status on
/// the left, hints against the right edge, the bar colours all the way. A hint that does not fit is left out whole; the
/// pinned ones (<see cref="HintSet.IsPinned"/>) are placed first and stand rightmost.
/// </summary>
public static class BarRow
{
    private const string Gap = "  ";

    // Between the left part and the first hint.
    private const int LeftGap = 1;

    // Columns left free after the last hint.
    private const int RightMargin = 1;

    /// <summary>The columns the hints take with the room kept around them; 0 without hints.</summary>
    /// <param name="hints">The hints.</param>
    /// <param name="glyphs">The characters the bar draws with.</param>
    public static int Reserved(IReadOnlyList<KeyHint> hints, GraphGlyphSet glyphs) =>
        hints.Count == 0 ? 0 : RunWidth(hints, glyphs) + LeftGap + RightMargin;

    /// <summary>The columns the left part may take so that the pinned hints stay on the row.</summary>
    /// <param name="hints">The hints of the row.</param>
    /// <param name="width">The bar width.</param>
    /// <param name="leftMinimum">What the left part always shows, such as the mode chip.</param>
    /// <param name="glyphs">The characters the bar draws with.</param>
    public static int LeftRoom(IReadOnlyList<KeyHint> hints, int width, int leftMinimum, GraphGlyphSet glyphs) =>
        Math.Max(0, width - Reserved(Pinned(hints, width - leftMinimum, glyphs), glyphs));

    /// <summary>The row: <paramref name="left"/>, then every hint that still fits, right-aligned.</summary>
    /// <param name="left">The status part, not padded to the width.</param>
    /// <param name="hints">The hints, the most useful first.</param>
    /// <param name="width">The bar width.</param>
    /// <param name="glyphs">The characters the bar draws with.</param>
    public static BarRowLine Build(StyledLine left, IReadOnlyList<KeyHint> hints, int width, GraphGlyphSet glyphs)
    {
        var used = left.Segments.Sum(segment => TextWidth.Of(segment.Text));
        var drawn = Fitting(hints, width - used, glyphs);
        if (hints.Any(HintSet.IsPinned))
        {
            drawn.Reverse();
        }

        var builder = new LineBuilder(width, glyphs.Ellipsis).Append(left);
        if (drawn.Count > 0)
        {
            var padding = width - RightMargin - RunWidth(drawn, glyphs) - builder.Used;
            builder.Append(new string(' ', Math.Max(0, padding)), SegmentRole.Status);
        }

        var spans = new List<HintSpan>();
        foreach (var item in HintBar.Items(drawn, glyphs.IsAscii))
        {
            if (spans.Count > 0)
            {
                builder.Append(Gap, SegmentRole.Status);
            }

            var start = builder.Used;
            HintBar.AppendOne(builder, item);
            spans.Add(new HintSpan(start, builder.Used - start));
        }

        return new BarRowLine(builder.Build(SegmentRole.Status), drawn, spans);
    }

    private static int RunWidth(IReadOnlyList<KeyHint> hints, GraphGlyphSet glyphs) =>
        HintBar.Items(hints, glyphs.IsAscii).Sum(item => TextWidth.Of(item.Text))
        + Math.Max(0, hints.Count - 1) * Gap.Length;

    // Only a bar too narrow for the left minimum and the pinned hints gives one up, quit first and help last.
    private static List<KeyHint> Pinned(IReadOnlyList<KeyHint> hints, int available, GraphGlyphSet glyphs)
    {
        var pinned = hints.Where(HintSet.IsPinned).ToList();
        while (pinned.Count > 0 && Reserved(pinned, glyphs) > available)
        {
            pinned.RemoveAt(pinned.Count - 1);
        }

        return pinned;
    }

    // The pinned hints plus, in the order of the list, every other one that still fits whole.
    private static List<KeyHint> Fitting(IReadOnlyList<KeyHint> hints, int available, GraphGlyphSet glyphs)
    {
        var drawn = Pinned(hints, available, glyphs);
        foreach (var hint in hints.Where(hint => !HintSet.IsPinned(hint)))
        {
            drawn.Add(hint);
            if (Reserved(drawn, glyphs) > available)
            {
                drawn.RemoveAt(drawn.Count - 1);
            }
        }

        return drawn;
    }
}
