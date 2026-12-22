using Gitunia.Core.Editing;
using Gitunia.Core.Hints;
using Gitunia.Core.Overlays;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>Draws the frame around an overlay: a title bar, side rules and a bottom rule. Content rows are built for the inner width.</summary>
public static class OverlayBox
{
    /// <summary>Columns the side rules take.</summary>
    public const int BorderWidth = OverlayMetrics.BorderWidth;

    /// <summary>Columns of padding a text row keeps inside the side rules.</summary>
    public const int TextPadding = OverlayMetrics.TextPadding;

    /// <summary>The text between two hints of a footer row.</summary>
    public const string HintGap = "  ";

    /// <summary>The smallest outer width an overlay is drawn at.</summary>
    public const int MinimumWidth = OverlayMetrics.MinimumWidth;

    public static int InnerWidth(int width) => width - BorderWidth;

    /// <summary>
    /// The outer width for a popup whose longest line needs <paramref name="contentWidth"/> columns: at least
    /// <paramref name="floor"/>, at most <paramref name="cap"/>, and never wider than the screen minus
    /// <paramref name="margin"/>.
    /// </summary>
    public static int FitWidth(int contentWidth, int floor, int cap, int screenWidth, int margin) =>
        OverlayMetrics.FitWidth(contentWidth, floor, cap, screenWidth, margin);

    public static StyledLine Title(string text, int width, GraphGlyphSet glyphs) =>
        new LineBuilder(width, glyphs.Ellipsis).Append($" {text}", SegmentRole.OverlayTitle).Build(SegmentRole.OverlayTitle);

    /// <summary>A title that holds an editable field after <paramref name="title"/> (the help filter), its cursor cell contrasting with the title bar.</summary>
    public static StyledLine Title(string title, CaretField field, int width, GraphGlyphSet glyphs)
    {
        var builder = new LineBuilder(width, glyphs.Ellipsis).Append($" {title}", SegmentRole.OverlayTitle);
        field.AppendTo(builder, FieldRoles.Title);

        return builder.Build(SegmentRole.OverlayTitle);
    }

    /// <summary>A title that ends in a filter that is not being typed; a click on it starts typing.</summary>
    public static StyledLine Title(string title, string filter, IdleField idle, int width, GraphGlyphSet glyphs) =>
        new LineBuilder(width, glyphs.Ellipsis)
            .Append($" {title}", SegmentRole.OverlayTitle)
            .AppendIdle(filter, SegmentRole.OverlayTitle, idle, prefixWidth: 2)
            .Build(SegmentRole.OverlayTitle);

    /// <summary>
    /// A body row of a filter that is not being typed, between fixed words; a click on it starts typing.
    /// </summary>
    public static StyledLine Idle(
        string prefix,
        string filter,
        string suffix,
        IdleField idle,
        int width,
        GraphGlyphSet glyphs,
        SegmentRole role = SegmentRole.Plain)
    {
        var builder = new LineBuilder(InnerWidth(width), glyphs.Ellipsis).Append($" {prefix}", role);
        builder.AppendIdle(filter, role, idle, TextWidth.Of(prefix)).Append(suffix, role);

        return Wrap(builder.Build(), glyphs);
    }

    /// <summary>A body row of plain text; a selected row is drawn as the selection bar across the box.</summary>
    public static StyledLine Text(
        string text,
        int width,
        GraphGlyphSet glyphs,
        SegmentRole role = SegmentRole.Plain,
        bool isSelected = false) =>
        Wrap(new LineBuilder(InnerWidth(width), glyphs.Ellipsis).Append($" {text}", role).Build(), glyphs, isSelected);

    /// <summary>A body row holding an editable field: the text around a cursor cell, kept in view when it is wider than the row.</summary>
    public static StyledLine Input(CaretField field, int width, GraphGlyphSet glyphs)
    {
        var builder = new LineBuilder(InnerWidth(width), glyphs.Ellipsis).Append(" ", SegmentRole.Plain);
        field.AppendTo(builder, FieldRoles.Body);
        return Wrap(builder.Build(), glyphs);
    }

    /// <summary>
    /// A footer row of key hints, drawn like the status bar's: bold keys on the bar colours. The keys are named by
    /// the caller, nothing is guessed from the text. An item with empty keys is a plain note.
    /// <paramref name="lead"/> is plain text before the hints, such as a position; <paramref name="field"/> is a field being edited, drawn instead of it.
    /// </summary>
    public static StyledLine Hints(
        IEnumerable<HintItem> hints,
        int width,
        GraphGlyphSet glyphs,
        string lead = "",
        string gap = HintGap,
        CaretField? field = null) => HintsRow(hints, width, glyphs, lead, gap, field).Line;

    /// <summary>A footer row of declared hints with the columns of each, for a caller that adds its own click
    /// targets.</summary>
    public static HintsLine HintsWithSpans(
        IReadOnlyList<KeyHint> hints,
        int width,
        GraphGlyphSet glyphs,
        string gap) => HintsRow(HintBar.Items(hints, glyphs.IsAscii), width, glyphs, string.Empty, gap, null);

    /// <summary>
    /// A footer row of declared hints (<see cref="HintSet"/>): drawn like <see cref="Hints(IEnumerable{HintItem}, int, GraphGlyphSet, string, string, CaretField?)"/>
    /// and its clickable stretches added to <paramref name="targets"/>, so a click on a hint runs its action.
    /// </summary>
    /// <param name="hints">The hints, left to right.</param>
    /// <param name="targets">Collects the click targets of the frame being built.</param>
    /// <param name="line">The frame line the row will have.</param>
    /// <param name="width">The frame width.</param>
    /// <param name="glyphs">The characters to draw with.</param>
    /// <param name="lead">Plain text before the hints, such as a position.</param>
    /// <param name="gap">The text between two hints.</param>
    /// <param name="field">A field being edited, drawn instead of the lead.</param>
    public static StyledLine Hints(
        IReadOnlyList<KeyHint> hints,
        List<FrameTarget> targets,
        int line,
        int width,
        GraphGlyphSet glyphs,
        string lead = "",
        string gap = HintGap,
        CaretField? field = null)
    {
        var row = HintsRow(HintBar.Items(hints, glyphs.IsAscii), width, glyphs, lead, gap, field);
        targets.AddRange(HintTargets.Of(hints, row.Spans, line, BorderWidth / 2));

        return row.Line;
    }

    /// <summary>
    /// The key line of a special screen (settings, reflog, blame, file history, rebase message): a bar row
    /// (<see cref="BarRow"/>) inside the frame, the position or the edited field on the left and the hints at the right,
    /// with their click targets added to <paramref name="targets"/>. Popups use <c>Hints</c> instead.
    /// </summary>
    /// <param name="hints">The hints, the most useful first.</param>
    /// <param name="targets">Collects the click targets of the frame being built.</param>
    /// <param name="line">The frame line the row will have.</param>
    /// <param name="width">The frame width.</param>
    /// <param name="glyphs">The characters to draw with.</param>
    /// <param name="lead">Plain text on the left, such as a position.</param>
    /// <param name="field">A field being edited, drawn instead of the lead.</param>
    public static StyledLine Bar(
        IReadOnlyList<KeyHint> hints,
        List<FrameTarget> targets,
        int line,
        int width,
        GraphGlyphSet glyphs,
        string lead = "",
        CaretField? field = null)
    {
        var inner = InnerWidth(width);
        var row = BarRow.Build(Lead(inner, glyphs, lead, field).BuildUnfilled(), hints, inner, glyphs);
        targets.AddRange(HintTargets.Of(row.Hints, row.Spans, line, BorderWidth / 2));

        return Wrap(row.Line, glyphs);
    }

    private static LineBuilder Lead(int width, GraphGlyphSet glyphs, string lead, CaretField? field)
    {
        var builder = new LineBuilder(width, glyphs.Ellipsis);
        if (field is not null)
        {
            // The field being edited replaces the lead; its text is cut so the suffix (a count) still fits.
            builder.Append(" ", SegmentRole.Status);
            field.AppendTo(builder, FieldRoles.Bar);
            builder.Append(" ", SegmentRole.Status);
        }
        else if (lead.Length > 0)
        {
            builder.Append($" {lead} ", SegmentRole.Status);
        }

        return builder;
    }

    private static HintsLine HintsRow(
        IEnumerable<HintItem> hints,
        int width,
        GraphGlyphSet glyphs,
        string lead,
        string gap,
        CaretField? field)
    {
        var builder = Lead(InnerWidth(width), glyphs, lead, field);
        var spans = HintBar.Append(builder, hints, gap);

        return new HintsLine(Wrap(builder.Build(SegmentRole.Status), glyphs), spans);
    }

    /// <summary>A body row with a left part and a right part pushed to the right edge.</summary>
    public static StyledLine TwoColumns(
        string left,
        string right,
        int width,
        GraphGlyphSet glyphs,
        SegmentRole leftRole,
        SegmentRole rightRole,
        bool isSelected = false)
    {
        var inner = InnerWidth(width);
        var rightFitted = TextWidth.Fit(right, Math.Max(0, inner / 2), glyphs.Ellipsis);
        var rightWidth = TextWidth.Of(rightFitted);
        var leftFitted = TextWidth.Fit(left, Math.Max(0, inner - rightWidth - 4), glyphs.Ellipsis);
        var gap = Math.Max(1, inner - 2 - TextWidth.Of(leftFitted) - rightWidth);
        var builder = new LineBuilder(inner, glyphs.Ellipsis)
            .Append($" {leftFitted}", leftRole)
            .Append(new string(' ', gap), leftRole)
            .Append(rightFitted, rightRole)
            .Append(" ", rightRole);
        return Wrap(builder.Build(), glyphs, isSelected);
    }

    public static StyledLine Bottom(int width, GraphGlyphSet glyphs)
    {
        var rule = glyphs.Horizontal;
        var ascii = glyphs.IsAscii;
        var text = (ascii ? '+' : glyphs.For(LineDirections.Up | LineDirections.Right))
            + new string(rule, Math.Max(0, width - BorderWidth))
            + (ascii ? '+' : glyphs.For(LineDirections.Up | LineDirections.Left));
        return new LineBuilder(width, glyphs.Ellipsis).Append(text, SegmentRole.FocusedBorder).Build();
    }

    public static StyledLine Wrap(StyledLine inner, GraphGlyphSet glyphs, bool isSelected = false)
    {
        var side = new StyledSegment(glyphs.For(LineDirections.Up | LineDirections.Down).ToString(), SegmentRole.FocusedBorder);
        return new StyledLine([side, .. inner.Segments, side], isSelected);
    }
}
