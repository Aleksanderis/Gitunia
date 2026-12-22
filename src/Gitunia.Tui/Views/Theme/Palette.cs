using Gitunia.Tui.Rendering.Styling;
using Terminal.Gui.Drawing;
using Attribute = Terminal.Gui.Drawing.Attribute;
using StyledSegment = Gitunia.Tui.Rendering.Styling.StyledSegment;

namespace Gitunia.Tui.Views.Theme;

/// <summary>
/// Maps the renderer-agnostic <see cref="SegmentRole"/>s to Terminal.Gui colours and text styles. The colours themselves are in a
/// <see cref="PaletteTable"/> chosen from the terminal's capabilities, the theme and the terminal's colours (<see cref="Configure"/>); this class only
/// decides which role uses which colour. The selected row gets a background tint instead of inverse video, so the row keeps its own colours.
/// </summary>
public static class Palette
{
    private static PaletteTable table = PaletteTable.For(PaletteSettings.Default);

    /// <summary>Chooses the colour scheme: before the first frame and after a theme change (the UI is single-threaded).</summary>
    public static void Configure(PaletteSettings settings)
    {
        table = PaletteTable.For(settings);
    }

    /// <summary>
    /// The scheme of a view that paints rows: the toolkit clears everything the rows do not paint (the lines below the last row, which it also
    /// repaints with the normal colours when the cursor reaches the last row) with the normal colour of the view's scheme.
    /// </summary>
    public static Scheme BaseScheme() => BaseScheme(table);

    public static Scheme BaseScheme(PaletteTable colors) => new(new Attribute(colors.BaseForeground, colors.BaseBackground));

    /// <summary>Distinct lane colours of the configured scheme: the colour slots the graph layout may use.</summary>
    public static int LaneColorCount => table.Lanes.Length;

    // How much of the range tint replaces the changed-word tint under a selection.
    private const double ChangedWordRangeShare = 0.75;

    public static Attribute For(StyledSegment segment, bool isSelected, bool isFocused) => For(segment, isSelected, isFocused, table);

    /// <summary>
    /// The accent cell that marks the focused selected row at the edge of its padding (#1519), so the row stands out by more than
    /// a faint tint; none without colours, where the selection is reverse video already.
    /// </summary>
    public static Attribute? FocusEdge() => FocusEdge(table);

    public static Attribute? FocusEdge(PaletteTable colors) =>
        colors.Accent == Color.None ? null : new Attribute(colors.BaseForeground, colors.Accent);

    public static Attribute For(StyledSegment segment, SegmentHighlight highlight) => For(segment, highlight, table);

    public static Attribute For(StyledSegment segment, SegmentHighlight highlight, PaletteTable colors) =>
        For(segment, highlight.IsSelected, highlight.IsFocused, colors, highlight.IsRange, highlight.IsRangeCursor);

    /// <param name="segment">The text to draw.</param>
    /// <param name="isSelected">The segment is on the selected row (or in a selected range).</param>
    /// <param name="isFocused">The pane holding the row has focus: the selection is the full tint, otherwise the quieter one.</param>
    /// <param name="colors">The colours of the scheme.</param>
    /// <param name="isRange">The row is in a Visual range (#814): the stronger range tint and style instead of the selection ones.</param>
    /// <param name="isRangeCursor">The row is the moving end of the range (#823): <see cref="PaletteTable.RangeCursorStyle"/> on top.</param>
    public static Attribute For(
        StyledSegment segment,
        bool isSelected,
        bool isFocused,
        PaletteTable colors,
        bool isRange = false,
        bool isRangeCursor = false)
    {
        if (segment.Role == SegmentRole.LaneCap)
        {
            return CapAttribute(segment, new SegmentHighlight(isSelected, isFocused, isRange, isRangeCursor), colors);
        }

        var role = Role(segment, colors);
        var foreground = role.Foreground == Color.None ? colors.BaseForeground : role.Foreground;
        var background = role.Background;
        var style = role.Style;
        if (!isSelected)
        {
            var plain = BackgroundOf(segment, background, colors);
            var shown = OnTint(segment, foreground, plain, colors);
            return new Attribute(shown, plain == Color.None ? colors.BaseBackground : plain, style);
        }

        if (isRange)
        {
            var range = RangeAttribute(segment, role, foreground, background, style, colors, isRangeCursor);
            if (segment.Role == SegmentRole.LaneLabel && HasLaneColor(segment, colors))
            {
                // Reverse video would swap the fill and the text of a label, so it would no longer match its caps.
                return new Attribute(range.Foreground, range.Background, range.Style & ~TextStyle.Reverse);
            }

            return new Attribute(
                OnTint(segment, range.Foreground, range.Background, colors),
                range.Background,
                range.Style);
        }

        if (!role.KeepsBackground)
        {
            background = isFocused ? colors.SelectionFocused : colors.SelectionDim;
            if (segment.Role == SegmentRole.WhitespaceMark)
            {
                foreground = colors.SubtleOnSelection;
            }
            else if (colors.SelectionForeground != Color.None && isFocused)
            {
                foreground = colors.SelectionForeground;
            }
            else if (foreground == colors.Muted)
            {
                foreground = colors.MutedOnSelection;
            }
        }

        foreground = OnTint(segment, foreground, background, colors);

        return new Attribute(foreground, background, style | (isFocused ? colors.SelectionFocusedStyle : colors.SelectionDimStyle));
    }

    // A label's cap is the label's fill colour drawn as text, so no contrast rule of the row may move it (#1561).
    private static Attribute CapAttribute(StyledSegment segment, SegmentHighlight highlight, PaletteTable colors)
    {
        var fill = colors.Lanes[segment.ColorIndex % colors.Lanes.Length];
        var background = BackgroundOf(segment, Color.None, colors);
        var style = TextStyle.None;
        if (highlight.IsRange)
        {
            background = colors.RangeBackground;
            style = colors.RangeStyle | (highlight.IsRangeCursor ? colors.RangeCursorStyle : TextStyle.None);
        }
        else if (highlight.IsSelected)
        {
            background = highlight.IsFocused ? colors.SelectionFocused : colors.SelectionDim;
            style = highlight.IsFocused ? colors.SelectionFocusedStyle : colors.SelectionDimStyle;
        }

        // A selection without a tint of its own leaves the row's cells unpainted, so the cap does too.
        if (background == Color.None && !highlight.IsSelected)
        {
            background = colors.BaseBackground;
        }

        // Under reverse video the two are given swapped, so the glyph still comes out in the fill colour.
        return style.HasFlag(TextStyle.Reverse) && HasLaneColor(segment, colors)
            ? new Attribute(colors.BaseForeground, fill, style)
            : new Attribute(fill == Color.None ? colors.BaseForeground : fill, background, style);
    }

    private static bool HasLaneColor(StyledSegment segment, PaletteTable colors) =>
        colors.Lanes[segment.ColorIndex % colors.Lanes.Length] != Color.None;

    // The terminal level judges its colours on the page, so a tint or fill that would hide one raises it here. Default
    // text stays the terminal's own unless it has to move.
    private static Color OnTint(StyledSegment segment, Color foreground, Color background, PaletteTable colors)
    {
        if (colors.TintContrast <= 0 || IsDecoration(segment.Role))
        {
            return foreground;
        }

        var judged = foreground == Color.None ? colors.TerminalText : foreground;
        var raised = PaletteTable.EnsureReadable(judged, background, colors.TintContrast);

        return raised == judged ? foreground : raised;
    }

    // Whitespace marks and lines keep their own, lower floor.
    private static bool IsDecoration(SegmentRole role) =>
        role is SegmentRole.WhitespaceMark or SegmentRole.WhitespaceMarkAddedWord
            or SegmentRole.WhitespaceMarkRemovedWord or SegmentRole.Border or SegmentRole.Divider;

    // A row of a Visual range: the range tint (or the style alone where the scheme has none) and the range style, whatever the focus.
    private static Attribute RangeAttribute(
        StyledSegment segment,
        RoleAppearance role,
        Color foreground,
        Color background,
        TextStyle style,
        PaletteTable colors,
        bool isCursor)
    {
        if (!role.KeepsBackground)
        {
            background = colors.RangeBackground;
            var minimum = segment.Role == SegmentRole.WhitespaceMark ? colors.MarkContrast : colors.TextContrast;
            foreground = PaletteTable.EnsureReadable(foreground, background, minimum);
        }
        else if (IsChangedWord(segment.Role) && background != Color.None && colors.RangeBackground != Color.None)
        {
            // A changed word keeps its own tint, so the range tint is mixed in (#1176):
            // a selected character stays apart from the word around it.
            background = PaletteTable.Blend(background, colors.RangeBackground, ChangedWordRangeShare);
            var minimum = segment.Role is SegmentRole.WhitespaceMarkAddedWord or SegmentRole.WhitespaceMarkRemovedWord
                ? colors.MarkContrast
                : colors.TextContrast;
            foreground = PaletteTable.EnsureReadable(foreground, background, minimum);
        }

        return new Attribute(foreground, background, style | colors.RangeStyle | (isCursor ? colors.RangeCursorStyle : TextStyle.None));
    }

    private static bool IsChangedWord(SegmentRole role) =>
        role is SegmentRole.DiffAddedWord or SegmentRole.DiffRemovedWord
            or SegmentRole.WhitespaceMarkAddedWord or SegmentRole.WhitespaceMarkRemovedWord;

    // A branch label of the graph: a chip in the colour of its branch (inverse video where there are no colours).
    private static RoleAppearance LaneLabel(int colorIndex, PaletteTable colors)
    {
        var index = colorIndex % colors.Lanes.Length;
        var foreground = colors.LaneLabelForegrounds?[index] ?? colors.ChipForeground;

        return new RoleAppearance(foreground, colors.Lanes[index], colors.ChipStyle, true);
    }

    private static Color BackgroundOf(StyledSegment segment, Color background, PaletteTable colors)
    {
        if (background != Color.None)
        {
            return background;
        }

        if (segment.InGroup)
        {
            return colors.GroupBackground;
        }

        return background;
    }

    // Foreground, background, style, and whether the background stays when the row is selected (chips, search matches).
    private static RoleAppearance Role(StyledSegment segment, PaletteTable colors)
    {
        var muted = colors.MutedStyle;
        return segment.Role switch
        {
            SegmentRole.Lane => new RoleAppearance(colors.Lanes[segment.ColorIndex % colors.Lanes.Length], Color.None, TextStyle.None, false),
            SegmentRole.LaneLabel => LaneLabel(segment.ColorIndex, colors),
            SegmentRole.Hash or SegmentRole.Faint or SegmentRole.EmptyText => new RoleAppearance(colors.Muted, Color.None, muted, false),
            SegmentRole.WhitespaceMark => new RoleAppearance(colors.Subtle, Color.None, colors.SubtleStyle, false),
            SegmentRole.WhitespaceMarkAddedWord =>
                new RoleAppearance(
                    colors.SubtleOnSelection, colors.AddedWord, colors.SubtleStyle | colors.WordStyle, true),
            SegmentRole.WhitespaceMarkRemovedWord =>
                new RoleAppearance(
                    colors.SubtleOnSelection, colors.RemovedWord, colors.SubtleStyle | colors.WordStyle, true),
            SegmentRole.Punctuation => new RoleAppearance(colors.Muted, Color.None, muted, false),
            SegmentRole.LocalBranch => new RoleAppearance(colors.Good, Color.None, TextStyle.Bold, false),
            SegmentRole.CurrentBranch => new RoleAppearance(colors.Info, Color.None, TextStyle.Bold | colors.CurrentStyle, false),
            SegmentRole.RemoteBranch => new RoleAppearance(colors.Remote, Color.None, TextStyle.Bold, false),
            SegmentRole.Tag => new RoleAppearance(colors.Warn, Color.None, TextStyle.Bold, false),
            SegmentRole.BarButton => new RoleAppearance(colors.Accent, colors.BarBackground, TextStyle.Bold, true),
            SegmentRole.Status => new RoleAppearance(colors.Muted, colors.BarBackground, muted, true),
            SegmentRole.BarTypedText => new RoleAppearance(Color.None, colors.BarBackground, TextStyle.None, true),
            SegmentRole.BarKeyLabel => new RoleAppearance(colors.Accent, colors.BarBackground, TextStyle.Bold, true),
            SegmentRole.StatusError => new RoleAppearance(colors.Bad, colors.BarBackground, colors.ErrorStyle, true),
            SegmentRole.StatusNotice => new RoleAppearance(colors.Good, colors.BarBackground, colors.NoticeStyle, true),
            SegmentRole.StatusProgress => new RoleAppearance(colors.Info, colors.BarBackground, colors.ProgressStyle, true),
            SegmentRole.StatusWarning => new RoleAppearance(colors.Warn, colors.BarBackground, colors.WarnStyle, true),
            SegmentRole.StatusNoticeFresh =>
                new RoleAppearance(
                    colors.GoodChipForeground ?? colors.ChipForeground,
                    colors.Good,
                    colors.NoticeFreshStyle ?? colors.ChipStyle,
                    true),
            SegmentRole.StatusWarningFresh =>
                new RoleAppearance(
                    colors.WarnChipForeground ?? colors.ChipForeground,
                    colors.Warn,
                    colors.WarnFreshStyle ?? colors.ChipStyle,
                    true),
            SegmentRole.StatusErrorFresh =>
                new RoleAppearance(
                    colors.BadChipForeground ?? colors.ChipForeground,
                    colors.Bad,
                    colors.ErrorFreshStyle ?? colors.ChipStyle,
                    true),
            SegmentRole.StatusOperation =>
                new RoleAppearance(
                    colors.WarnChipForeground ?? colors.ChipForeground,
                    colors.Warn,
                    colors.ChipStyle,
                    true),
            SegmentRole.StatusMode or SegmentRole.ActiveTab or SegmentRole.OverlayTitle or SegmentRole.Cursor or SegmentRole.JumpLabel => new RoleAppearance(colors.ChipForeground, colors.ChipBackground, colors.ChipStyle, true),
            SegmentRole.TitleCursor => new RoleAppearance(
                colors.ChipBackground,
                colors.ChipForeground,
                colors.ChipStyle & ~TextStyle.Reverse,
                true),
            SegmentRole.RepositoryTab => new RoleAppearance(Color.None, colors.TabButtonBackground, colors.ButtonStyle, true),
            SegmentRole.RepositoryTabKey =>
                new RoleAppearance(
                    PaletteTable.EnsureReadable(colors.Accent, colors.TabButtonBackground, colors.TextContrast),
                    colors.TabButtonBackground,
                    colors.ButtonStyle | TextStyle.Bold,
                    true),
            SegmentRole.SelectedTab =>
                new RoleAppearance(
                    colors.Accent,
                    colors.SelectedTabBackground == Color.None ? colors.SelectionFocused : colors.SelectedTabBackground,
                    TextStyle.Bold,
                    true),
            SegmentRole.Error => new RoleAppearance(colors.Bad, Color.None, colors.ErrorStyle, false),
            SegmentRole.Warning => new RoleAppearance(colors.Warn, Color.None, colors.WarnStyle, false),
            SegmentRole.SearchMatch => new RoleAppearance(colors.MatchForeground, colors.MatchBackground, colors.MatchStyle, true),
            SegmentRole.Heading => new RoleAppearance(colors.Accent, Color.None, TextStyle.Bold, false),
            SegmentRole.GroupHeading =>
                new RoleAppearance(colors.Remote, Color.None, TextStyle.Bold | colors.GroupHeadingStyle, false),
            SegmentRole.DirectoryName => new RoleAppearance(Color.None, Color.None, TextStyle.None, false),
            SegmentRole.Divider => new RoleAppearance(colors.Border, Color.None, TextStyle.None, false),
            SegmentRole.Loading => new RoleAppearance(colors.Info, Color.None, muted, false),
            SegmentRole.Border => new RoleAppearance(colors.Border, Color.None, TextStyle.None, false),
            SegmentRole.FocusedBorder => new RoleAppearance(colors.Accent, Color.None, TextStyle.Bold, false),
            SegmentRole.FileName => new RoleAppearance(Color.None, Color.None, TextStyle.Bold, false),
            SegmentRole.Link => new RoleAppearance(colors.Accent, Color.None, TextStyle.Underline, false),
            SegmentRole.FileAdded => new RoleAppearance(colors.Good, Color.None, TextStyle.Bold, false),
            SegmentRole.FileDeleted => new RoleAppearance(colors.Bad, Color.None, TextStyle.Bold, false),
            SegmentRole.FileChanged => new RoleAppearance(colors.Warn, Color.None, TextStyle.Bold, false),
            SegmentRole.DiffAdded => new RoleAppearance(colors.Good, Color.None, TextStyle.None, false),
            SegmentRole.DiffRemoved => new RoleAppearance(colors.Bad, Color.None, TextStyle.None, false),
            SegmentRole.DiffAddedWord =>
                new RoleAppearance(colors.Good, colors.AddedWord, colors.WordStyle, true),
            SegmentRole.DiffRemovedWord =>
                new RoleAppearance(colors.Bad, colors.RemovedWord, colors.WordStyle, true),
            SegmentRole.DiffHunk => new RoleAppearance(colors.Info, Color.None, TextStyle.None, false),
            SegmentRole.DiffGroupBar => new RoleAppearance(colors.Accent, Color.None, TextStyle.Bold, false),
            SegmentRole.DiffFile => new RoleAppearance(colors.Accent, Color.None, TextStyle.Bold, false),
            SegmentRole.KeyLabel => new RoleAppearance(colors.Accent, Color.None, TextStyle.Bold, false),
            _ => new RoleAppearance(Color.None, Color.None, TextStyle.None, false),
        };
    }
}
