using System.Globalization;
using Gitunia.Core.Hints;
using Gitunia.Core.Keymap;
using Gitunia.Core.Lists;
using Gitunia.Core.Overlays;
using Gitunia.Core.Reflog;
using Gitunia.Core.Text;
using Gitunia.Git.Reflog.Models;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>Lays out the reflog list: hash, selector, action and message left, the relative time right.</summary>
public static class ReflogFrameBuilder
{
    private const int MaximumWidth = 110;
    private const int MaximumRows = 20;
    private const int ScreenMargin = 2;

    // The title, the footer and the bottom rule; the chip rows come on top.
    private const int FixedChromeRows = 3;

    // What a key does to the highlighted entry: the hints of the reflog that have a chip label. A click on a chip runs
    // the action (the mouse view of the action says which click binding).
    private static readonly HintChip[] ActionChips = ActionRow.ChipsOf(HintSet.ForReflogList());

    /// <summary>The reflog frame for a screen, or null when the screen is too small to show it.</summary>
    public static OverlayFrame? Build(
        ReflogState state,
        int screenWidth,
        int screenHeight,
        GraphGlyphSet glyphs,
        DateTimeOffset now,
        ChipKeys? keys = null)
    {
        var width = WidthFor(screenWidth);
        var chips = Chips(width, keys);
        var maximumRows = MaximumListRows(screenHeight, chips.Count);
        if (width < OverlayBox.MinimumWidth || maximumRows < 1)
        {
            return null;
        }

        if (state.Picker is { } picker)
        {
            return BuildPicker(state, picker, screenWidth, width, maximumRows, chips.Count, glyphs);
        }

        var window = Window(state.Entries.Count, state.SelectedIndex, maximumRows);
        var lines = new List<StyledLine> { OverlayBox.Title($"Reflog: {state.Title}", width, glyphs) };
        if (state.Entries.Count == 0)
        {
            lines.Add(OverlayBox.Text("no reflog entries", width, glyphs, SegmentRole.Faint));
        }

        var selectorWidth = SelectorWidth(state, window.Top, window.RowCount);
        for (var offset = 0; offset < window.RowCount && window.Top + offset < state.Entries.Count; offset++)
        {
            var entry = state.Entries[window.Top + offset];
            var hash = ShortHash.Of(entry.Hash);
            var message = entry.Message.Length == 0 ? entry.Action : $"{entry.Action}: {entry.Message}";
            var selector = Selector(state, entry).PadRight(selectorWidth);
            lines.Add(OverlayBox.TwoColumns(
                $"{hash}  {selector}  {message}",
                ValueFormat.Relative(entry.Date, now),
                width,
                glyphs,
                SegmentRole.Plain,
                SegmentRole.Faint,
                window.Top + offset == window.Selected));
        }

        while (lines.Count < window.RowCount + 1)
        {
            lines.Add(OverlayBox.Text(string.Empty, width, glyphs));
        }

        lines.AddRange(chips.Select(row => HintChipRows.Line(row, width, glyphs)));

        var targets = new List<FrameTarget>();
        lines.Add(OverlayBox.Bar(
            ActionRow.FooterOf(HintSet.ForReflog(state)),
            targets,
            lines.Count,
            width,
            glyphs,
            FooterLead(state),
            field: FooterField(state)));
        lines.Add(OverlayBox.Bottom(width, glyphs));
        return new OverlayFrame((screenWidth - width) / 2, 1, lines, targets) { ListsKeys = true };
    }

    /// <summary>The mouse view of the chip drawn at a frame position; null when there is none.</summary>
    public static string? ActionAt(
        ReflogState state,
        int frameLine,
        int frameColumn,
        int screenWidth,
        int screenHeight,
        ChipKeys? keys = null)
    {
        if (state.Picker is not null)
        {
            return null;
        }

        var chips = Chips(WidthFor(screenWidth), keys);
        var index = frameLine - 1 - VisibleRows(state, screenWidth, screenHeight, keys);

        return index >= 0 && index < chips.Count ? HintChipRows.ViewAt(chips[index], frameColumn) : null;
    }

    /// <summary>The choice of the picker drawn on a frame line, an index into its candidates; null for none.</summary>
    public static int? PickerIndexAt(
        ReflogRefPicker picker,
        int frameLine,
        int screenWidth,
        int screenHeight,
        ChipKeys? keys = null)
    {
        var window = Window(
            picker.Candidates.Count,
            picker.Index,
            MaximumListRows(screenHeight, Chips(WidthFor(screenWidth), keys).Count));
        var offset = frameLine - 1;
        if (offset >= 0 && offset < window.RowCount && window.Top + offset < picker.Candidates.Count)
        {
            return window.Top + offset;
        }

        return null;
    }

    private static OverlayFrame BuildPicker(
        ReflogState state,
        ReflogRefPicker picker,
        int screenWidth,
        int width,
        int maximumRows,
        int chipRows,
        GraphGlyphSet glyphs)
    {
        var candidates = picker.Candidates;
        var window = Window(candidates.Count, picker.Index, maximumRows);
        var title = FilterListFrame.Title("Reflog: choose a ref", null, picker.List.Position, width, glyphs);
        var lines = new List<StyledLine> { title };
        if (picker.List.EmptyText is { } empty)
        {
            lines.Add(FilterListFrame.EmptyRow(empty, width, glyphs));
        }

        for (var offset = 0; offset < window.RowCount && window.Top + offset < candidates.Count; offset++)
        {
            lines.Add(OverlayBox.TwoColumns(
                candidates[window.Top + offset],
                string.Empty,
                width,
                glyphs,
                SegmentRole.Plain,
                SegmentRole.Faint,
                window.Top + offset == window.Selected));
        }

        while (lines.Count < window.RowCount + 1 + chipRows)
        {
            lines.Add(OverlayBox.Text(string.Empty, width, glyphs));
        }

        var targets = new List<FrameTarget>();
        lines.Add(OverlayBox.Bar(
            HintSet.ForReflog(state),
            targets,
            lines.Count,
            width,
            glyphs,
            field: CaretField.Of($"{glyphs.Picker.Prompt} ", picker.Field)));
        lines.Add(OverlayBox.Bottom(width, glyphs));
        return new OverlayFrame((screenWidth - width) / 2, 1, lines, targets) { ListsKeys = true };
    }

    private static string Selector(ReflogState state, ReflogEntry entry) =>
        $"{state.Title}@{{{entry.Index.ToString(CultureInfo.InvariantCulture)}}}";

    // The selector column is as wide as the widest selector shown, so the message column does not move at HEAD@{10}.
    private static int SelectorWidth(ReflogState state, int top, int rowCount)
    {
        var widest = 0;
        for (var index = top; index < top + rowCount && index < state.Entries.Count; index++)
        {
            widest = Math.Max(widest, TextWidth.Of(Selector(state, state.Entries[index])));
        }

        return widest;
    }

    private static string FooterLead(ReflogState state)
    {
        if (!state.HasSearch)
        {
            var position = state.Entries.Count == 0 ? 0 : state.MoveTo(state.SelectedIndex).SelectedIndex + 1;
            return string.Create(CultureInfo.InvariantCulture, $"{position}/{state.Entries.Count}");
        }

        return $"/{state.SearchText}  {SearchCount(state)}";
    }

    private static string SearchCount(ReflogState state)
    {
        var matches = state.MatchIndexes;
        if (matches.Count == 0)
        {
            return UiTexts.NoMatch("entry");
        }

        var current = matches.ToList().IndexOf(state.SelectedIndex) + 1;

        return string.Create(CultureInfo.InvariantCulture, $"{current}/{matches.Count} matches");
    }

    // The search being typed: drawn with a cursor cell instead of the plain lead.
    private static CaretField? FooterField(ReflogState state)
    {
        if (!state.HasSearch || !state.IsEditingSearch)
        {
            return null;
        }

        return CaretField.Of("/", state.Search, $"  {SearchCount(state)}");
    }

    /// <summary>The entry index of the row on <paramref name="frameLine"/>, or null for none.</summary>
    public static int? EntryIndexAt(
        ReflogState state,
        int frameLine,
        int screenWidth,
        int screenHeight,
        ChipKeys? keys = null)
    {
        var window = ShownWindow(state, screenWidth, screenHeight, keys);
        var offset = frameLine - 1;
        if (offset >= 0 && offset < window.RowCount && window.Top + offset < state.Entries.Count)
        {
            return window.Top + offset;
        }

        return null;
    }

    /// <summary>Rows the list shows at a screen size (the page size of the half-page motions).</summary>
    public static int VisibleRows(ReflogState state, int screenWidth, int screenHeight, ChipKeys? keys = null) =>
        ShownWindow(state, screenWidth, screenHeight, keys).RowCount;

    private static ListWindow ShownWindow(ReflogState state, int screenWidth, int screenHeight, ChipKeys? keys) =>
        Window(
            state.Entries.Count,
            state.SelectedIndex,
            MaximumListRows(screenHeight, Chips(WidthFor(screenWidth), keys).Count));

    private static int WidthFor(int screenWidth) => OverlayMetrics.WidthFor(MaximumWidth, screenWidth, ScreenMargin);

    private static int MaximumListRows(int screenHeight, int chipRows) =>
        Math.Min(MaximumRows, screenHeight - ScreenMargin - FixedChromeRows - chipRows);

    private static List<List<HintChip>> Chips(int width, ChipKeys? keys) =>
        ActionRow.Flow(ActionChips, DefaultKeymap.ReflogView, width, keys);

    private static ListWindow Window(int count, int selectedIndex, int maximumRows) =>
        ListViewport.Of(selectedIndex, count, maximumRows).Follow(ScrollPolicy.Centre).Window;
}
