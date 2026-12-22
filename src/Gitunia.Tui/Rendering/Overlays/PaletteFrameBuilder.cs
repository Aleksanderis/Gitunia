using Gitunia.Core.Hints;
using Gitunia.Core.Overlays;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>Lays out the command palette: a query bar, the matching actions with their bindings, a footer.</summary>
public static class PaletteFrameBuilder
{
    private const int MaximumWidth = 100;
    private const int MaximumRows = 12;
    private const int ChromeRows = 3;
    private const int ScreenMargin = 2;

    /// <summary>The palette frame for a screen, or null when the screen is too small to show it.</summary>
    public static OverlayFrame? Build(PaletteState palette, int screenWidth, int screenHeight, GraphGlyphSet glyphs)
    {
        var width = OverlayMetrics.WidthFor(MaximumWidth, screenWidth, ScreenMargin);
        var maximumRows = Math.Min(MaximumRows, screenHeight - ScreenMargin - ChromeRows);
        if (width < OverlayBox.MinimumWidth || maximumRows < 1)
        {
            return null;
        }

        var visible = palette.Visible();
        var rows = GroupedRows.Of(visible, maximumRows, scrolls: true);
        var selectedEntry = visible.Count == 0 ? 0 : Math.Clamp(palette.SelectedIndex, 0, visible.Count - 1);
        var window = rows.Window(selectedEntry, maximumRows);
        var rowCount = window.RowCount;
        var top = window.Top;

        var title = FilterListFrame.Title(":", CaretField.Of(" ", palette.Field), palette.List.Position, width, glyphs);
        var lines = new List<StyledLine> { title };
        if (palette.List.EmptyText is { } empty)
        {
            lines.Add(FilterListFrame.EmptyRow(empty, width, glyphs));
        }

        for (var offset = 0; offset < rowCount && top + offset < rows.Lines.Count; offset++)
        {
            var line = rows.Lines[top + offset];
            if (line.Header is { } header)
            {
                lines.Add(OverlayBox.Text(header, width, glyphs, SegmentRole.Heading));
                continue;
            }

            if (line.Entry is null)
            {
                lines.Add(OverlayBox.Text(string.Empty, width, glyphs));
                continue;
            }

            var index = line.Entry.Value;
            var entry = visible[index];
            var role = entry.IsImplemented ? SegmentRole.Plain : SegmentRole.Faint;
            var keyRole = entry.IsImplemented ? SegmentRole.KeyLabel : SegmentRole.Faint;
            var isSelected = index == selectedEntry;
            var keys = glyphs.IsAscii ? HintBar.AsciiArrows(entry.Keys) : entry.Keys;
            lines.Add(OverlayBox.TwoColumns(entry.Title, keys, width, glyphs, role, keyRole, isSelected));
        }

        while (lines.Count < rowCount + 1)
        {
            lines.Add(OverlayBox.Text(string.Empty, width, glyphs));
        }

        var targets = new List<FrameTarget>();
        var hints = HintSet.ForPalette();
        lines.Add(OverlayBox.Hints(hints, targets, lines.Count, width, glyphs, gap: FooterGap(hints, width, glyphs)));
        lines.Add(OverlayBox.Bottom(width, glyphs));
        return new OverlayFrame((screenWidth - width) / 2, 1, lines, targets) { ListsKeys = true };
    }

    /// <summary>
    /// The index into <see cref="PaletteState.Visible"/> of the entry drawn on <paramref name="frameLine"/>, or null
    /// for the title, a subheader, the footer or an empty row.
    /// </summary>
    public static int? EntryIndexAt(PaletteState palette, int frameLine, int screenHeight)
    {
        var visible = palette.Visible();
        var maximumRows = Math.Min(MaximumRows, screenHeight - ScreenMargin - ChromeRows);
        var rows = GroupedRows.Of(visible, maximumRows, scrolls: true);
        var selectedEntry = visible.Count == 0 ? 0 : Math.Clamp(palette.SelectedIndex, 0, visible.Count - 1);
        var window = rows.Window(selectedEntry, maximumRows);
        var offset = frameLine - 1;
        return offset >= 0 && offset < window.RowCount ? rows.EntryAt(window.Top + offset) : null;
    }

    // A narrow palette closes the gaps between its footer hints so that each stays whole.
    private static string FooterGap(IReadOnlyList<KeyHint> hints, int width, GraphGlyphSet glyphs)
    {
        var items = HintBar.Items(hints, glyphs.IsAscii).ToList();
        var gaps = OverlayBox.HintGap.Length * (items.Count - 1);

        // One column of margin, then "keys label" for each hint.
        var needed = 1 + gaps + items.Sum(item => TextWidth.Of(item.Text));

        return needed > OverlayBox.InnerWidth(width) ? " " : OverlayBox.HintGap;
    }
}
