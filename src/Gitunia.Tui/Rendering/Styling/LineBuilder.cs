using Gitunia.Core.Editing;

namespace Gitunia.Tui.Rendering.Styling;

/// <summary>Builds one line of an exact width: appended text is cut at the right edge and the rest is padded with spaces.</summary>
public sealed class LineBuilder(int width, string ellipsis)
{
    private readonly List<StyledSegment> _segments = [];
    private int _used;

    /// <summary>Columns taken so far.</summary>
    public int Used => _used;

    /// <summary>Columns still free.</summary>
    public int Remaining => Math.Max(0, width - _used);

    /// <summary>Adds text, shortened to the remaining columns.</summary>
    public LineBuilder Append(string text, SegmentRole role, int colorIndex = 0)
    {
        if (Remaining == 0 || text.Length == 0)
        {
            return this;
        }

        var fitted = TextWidth.Fit(text, Remaining, ellipsis);
        if (fitted.Length > 0)
        {
            _segments.Add(new StyledSegment(fitted, role, colorIndex));
            _used += TextWidth.Of(fitted);
        }

        return this;
    }

    /// <summary>Adds the text of a filter that is not being typed; a click on it starts typing.</summary>
    /// <param name="text">The filter text.</param>
    /// <param name="role">What it is drawn as.</param>
    /// <param name="idle">Which filter.</param>
    /// <param name="prefixWidth">Columns just before that belong to it for a click.</param>
    public LineBuilder AppendIdle(string text, SegmentRole role, IdleField idle, int prefixWidth = 0)
    {
        var fitted = TextWidth.Fit(text, Remaining, ellipsis);
        if (fitted.Length == 0)
        {
            return this;
        }

        var slice = new FieldSlice(text, 0, fitted, 0, prefixWidth, idle);
        _segments.Add(new StyledSegment(fitted, role, Field: slice));
        _used += TextWidth.Of(fitted);

        return this;
    }

    /// <summary>Appends a segment with its marks, if it fits.</summary>
    public LineBuilder Append(StyledSegment segment)
    {
        var segmentWidth = TextWidth.Of(segment.Text);
        if (segmentWidth > 0 && segmentWidth <= Remaining)
        {
            _segments.Add(segment);
            _used += segmentWidth;
        }

        return this;
    }

    /// <summary>Adds a finished line (one column of a table row) as it is; it must not be wider than the remaining columns.</summary>
    public LineBuilder Append(StyledLine line)
    {
        foreach (var segment in line.Segments)
        {
            _segments.Add(segment);
            _used += TextWidth.Of(segment.Text);
        }

        return this;
    }

    /// <summary>Fills the rest of the line with <paramref name="fill"/> (a one-column character) as a <see cref="SegmentRole.Rule"/> stretch of the frame's edge and returns it.</summary>
    public StyledLine BuildRule(char fill)
    {
        if (Remaining > 0)
        {
            _segments.Add(new StyledSegment(new string(fill, Remaining), SegmentRole.Rule));
            _used = width;
        }

        return new StyledLine(_segments);
    }

    /// <summary>Returns the line as far as it was built, without padding it to the width.</summary>
    public StyledLine BuildUnfilled() => new(_segments);

    /// <summary>Pads the rest of the line with spaces of <paramref name="fillRole"/> and returns it.</summary>
    public StyledLine Build(SegmentRole fillRole = SegmentRole.Plain, bool isSelected = false)
    {
        if (Remaining > 0)
        {
            _segments.Add(new StyledSegment(new string(' ', Remaining), fillRole));
            _used = width;
        }

        return new StyledLine(_segments, isSelected);
    }
}
