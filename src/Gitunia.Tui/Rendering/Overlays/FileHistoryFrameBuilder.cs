using System.Globalization;
using System.Text;
using Gitunia.Core.Diff;
using Gitunia.Core.FileHistory;
using Gitunia.Core.Hints;
using Gitunia.Core.Keymap;
using Gitunia.Core.Lists;
using Gitunia.Core.Text;
using Gitunia.Git.History.Models;
using Gitunia.Tui.Rendering.Diff;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>
/// Lays out the file history: the commits that touched the file on the left, and on the right the highlighted commit's
/// details (<see cref="CommitDetailsBlock"/>) above its diff of the file, the chip row and the hints below. Pure:
/// state and size in, styled lines out.
/// </summary>
public static class FileHistoryFrameBuilder
{
    private const int MaximumWidth = 200;
    private const int ScreenMargin = 2;

    // The screen is covered edge to edge, or the main view's side borders would show beside the frame.
    private const int HorizontalMargin = 0;

    // The title, the chip row, the hints and the bottom rule.
    private const int ChromeRows = 4;
    private const int MinimumRows = 3;
    private const int MinimumListWidth = 24;
    private const int ListShareDivisor = 5;
    private const int ListShareParts = 2;
    private const int DividerWidth = 1;
    private const int MinimumDiffWidth = 10;

    // The details take at most this share of the rows, so the diff stays on screen under a long message.
    private const int DetailsShareDivisor = 2;

    // The list row gives up the date, then the author, before the subject gets narrower than this.
    private const int ReadableSubjectWidth = 20;
    private const int MinimumAuthorWidth = 6;
    private const int DateOnlyWidth = 10;

    private const string NoHistoryText = "No history: the file is not in any commit";
    private const string NoRangeHistoryText = "No commit changed these lines";
    private const string LoadingText = UiTexts.Loading;

    // The one action with a chip of its own: select the commit in the graph.
    private static readonly HintChip[] ActionChips = ActionRow.ChipsOf(HintSet.ForFileHistory());

    /// <summary>The frame for a screen, or null when the screen is too small to show it.</summary>
    /// <param name="state">The open history.</param>
    /// <param name="screenWidth">Screen columns.</param>
    /// <param name="screenHeight">Screen rows.</param>
    /// <param name="glyphs">The characters to draw with.</param>
    /// <param name="keys">The keymap lookup for the key of the chip; null uses the default keymap.</param>
    public static OverlayFrame? Build(
        FileHistoryState state,
        int screenWidth,
        int screenHeight,
        GraphGlyphSet glyphs,
        ChipKeys? keys = null)
    {
        if (SizeOf(screenWidth, screenHeight) is not { } size)
        {
            return null;
        }

        var (width, rows, listWidth, diffWidth) = size;
        var inner = OverlayBox.InnerWidth(width);
        var window = Window(state.Entries.Count, state.SelectedIndex, rows);
        var right = RightColumn(state, rows, diffWidth, glyphs);
        var lines = new List<StyledLine> { OverlayBox.Title(TitleOf(state), width, glyphs) };
        for (var row = 0; row < rows; row++)
        {
            var list = ListCell(state, window, row, listWidth, glyphs);
            lines.Add(Body(list, right[row], inner, glyphs));
        }

        lines.Add(HintChipRows.Line(ChipRow(width, keys), width, glyphs));
        var targets = new List<FrameTarget>();
        lines.Add(OverlayBox.Bar(
            ActionRow.FooterOf(HintSet.ForFileHistory()),
            targets,
            lines.Count,
            width,
            glyphs,
            FooterLead(state)));
        lines.Add(OverlayBox.Bottom(width, glyphs));

        return new OverlayFrame((screenWidth - width) / 2, 1, lines, targets) { ListsKeys = true };
    }

    /// <summary>How the right side is divided at a screen size; zeros when the screen shows no frame.</summary>
    /// <param name="state">The open history.</param>
    /// <param name="screenWidth">Screen columns.</param>
    /// <param name="screenHeight">Screen rows.</param>
    /// <param name="glyphs">The characters to draw with.</param>
    public static FileHistoryRightSide RightSideOf(
        FileHistoryState state,
        int screenWidth,
        int screenHeight,
        GraphGlyphSet glyphs)
    {
        if (SizeOf(screenWidth, screenHeight) is not { } size)
        {
            return new FileHistoryRightSide(0, 0);
        }

        var details = CommitDetailsBlock.Lines(state.Selected?.Details, size.DiffWidth, glyphs);
        var shown = ShownDetails(details.Count, size.Rows);
        var rule = shown > 0 ? 1 : 0;

        return new FileHistoryRightSide(details.Count - shown, size.Rows - shown - rule);
    }

    /// <summary>Rows the list and the right side show at a screen height (the page size of the half-page motions).</summary>
    /// <param name="screenHeight">Screen rows.</param>
    public static int VisibleRows(int screenHeight) => screenHeight - ScreenMargin - ChromeRows;

    /// <summary>The index of the commit drawn on <paramref name="frameLine"/>, or null for none.</summary>
    /// <param name="state">The open history.</param>
    /// <param name="frameLine">The frame line (0 is the title).</param>
    /// <param name="screenHeight">Screen rows.</param>
    public static int? EntryIndexAt(FileHistoryState state, int frameLine, int screenHeight)
    {
        var rows = VisibleRows(screenHeight);
        var window = Window(state.Entries.Count, state.SelectedIndex, rows);
        var offset = frameLine - 1;
        var isRow = offset >= 0 && offset < rows && window.Top + offset < state.Entries.Count;

        return isRow ? window.Top + offset : null;
    }

    /// <summary>The mouse view of the chip drawn at a frame position; null when there is none.</summary>
    /// <param name="frameLine">The frame line (0 is the title).</param>
    /// <param name="frameColumn">The frame column.</param>
    /// <param name="screenWidth">Screen columns.</param>
    /// <param name="screenHeight">Screen rows.</param>
    /// <param name="keys">The keymap lookup of <see cref="Build"/>.</param>
    public static string? ActionAt(
        int frameLine,
        int frameColumn,
        int screenWidth,
        int screenHeight,
        ChipKeys? keys = null)
    {
        var width = Math.Min(MaximumWidth, screenWidth - HorizontalMargin);

        return frameLine == VisibleRows(screenHeight) + 1
            ? HintChipRows.ViewAt(ChipRow(width, keys), frameColumn)
            : null;
    }

    // One chip, so one row at any width.
    private static List<HintChip> ChipRow(int width, ChipKeys? keys) =>
        ActionRow.Flow(ActionChips, DefaultKeymap.FileHistoryView, width, keys)[0];

    private static FrameSize? SizeOf(int screenWidth, int screenHeight)
    {
        var width = Math.Min(MaximumWidth, screenWidth - HorizontalMargin);
        var rows = VisibleRows(screenHeight);
        var inner = OverlayBox.InnerWidth(width);
        var listWidth = Math.Max(MinimumListWidth, inner * ListShareParts / ListShareDivisor);
        var diffWidth = inner - listWidth - DividerWidth;
        if (width < OverlayBox.MinimumWidth || rows < MinimumRows || diffWidth < MinimumDiffWidth)
        {
            return null;
        }

        return new FrameSize(width, rows, listWidth, diffWidth);
    }

    private static int ShownDetails(int count, int rows) => Math.Min(count, rows / DetailsShareDivisor);

    // The details, a rule and the diff; a history without details (nothing listed) is the diff alone.
    private static List<StyledLine> RightColumn(FileHistoryState state, int rows, int width, GraphGlyphSet glyphs)
    {
        var details = CommitDetailsBlock.Lines(state.Selected?.Details, width, glyphs);
        var shown = ShownDetails(details.Count, rows);
        var overflow = details.Count - shown;
        var skipped = Math.Min(state.DiffScroll, overflow);
        var lines = details.Skip(skipped).Take(shown).ToList();
        if (shown > 0)
        {
            lines.Add(CommitDetailsBlock.Rule(overflow - skipped, width, glyphs));
        }

        // A wider screen shortens the details, so a scroll position from before may point past the diff.
        var lastDiffRow = Math.Max(0, (state.Diff?.Rows.Count ?? 0) - 1);
        var scroll = Math.Min(state.DiffScroll - skipped, lastDiffRow);
        for (var row = 0; lines.Count < rows; row++)
        {
            lines.Add(DiffCell(state, row, scroll, width, glyphs));
        }

        return lines;
    }

    private static string TitleOf(FileHistoryState state)
    {
        var revision = state.Revision == "HEAD" ? "HEAD" : ShortHash.Of(state.Revision);

        if (state.Range is { } range)
        {
            return $"Line history: {Printable(state.Path)}:{range.Label} (from {revision})";
        }

        return $"File history: {Printable(state.Path)} (from {revision})";
    }

    private static string EmptyText(FileHistoryState state) => state.Range is null ? NoHistoryText : NoRangeHistoryText;

    private static StyledLine ListCell(
        FileHistoryState state,
        ListWindow window,
        int row,
        int width,
        GraphGlyphSet glyphs)
    {
        var builder = new LineBuilder(width, glyphs.Ellipsis);
        if (state.Entries.Count == 0)
        {
            return builder.Append(row == 0 ? $" {EmptyText(state)}" : string.Empty, SegmentRole.Faint).Build();
        }

        var index = window.Top + row;
        if (index >= state.Entries.Count)
        {
            return builder.Build();
        }

        var entry = state.Entries[index];
        var role = index == window.Selected ? SegmentRole.Cursor : SegmentRole.Plain;

        return builder.Append(ListRow(entry, width, glyphs), role).Build(role);
    }

    // Hash, date, author and subject; on a narrow list the date loses its time, then goes, then the author shrinks and
    // goes, so the subject stays readable. The date is in the details beside the list too.
    private static string ListRow(FileHistoryEntry entry, int width, GraphGlyphSet glyphs)
    {
        var hash = ShortHash.Of(entry.Hash);
        var room = width - hash.Length - 2 - ReadableSubjectWidth - 1;
        var author = Math.Min(GraphColumnLayout.AuthorWidth, room);
        var date = entry.Date;
        if (room - GraphColumnLayout.AuthorWidth - 1 < date.Length)
        {
            var fitsShort = room - GraphColumnLayout.AuthorWidth - 1 >= DateOnlyWidth;
            date = fitsShort ? date[..Math.Min(DateOnlyWidth, date.Length)] : string.Empty;
        }

        var row = new StringBuilder($" {hash}");
        if (date.Length > 0)
        {
            row.Append(' ').Append(date);
        }

        if (author >= MinimumAuthorWidth)
        {
            var name = TextWidth.Fit(Printable(entry.AuthorName), author, glyphs.Ellipsis);
            row.Append(' ').Append(name).Append(' ', author - TextWidth.Of(name));
        }

        return row.Append(' ').Append(Printable(entry.Subject)).ToString();
    }

    private static StyledLine DiffCell(FileHistoryState state, int row, int scroll, int width, GraphGlyphSet glyphs)
    {
        var builder = new LineBuilder(width, glyphs.Ellipsis);
        if (state.Entries.Count == 0)
        {
            return builder.Build();
        }

        if (state.Diff is not { } diff)
        {
            var text = state.DiffFailure.Length > 0 ? state.DiffFailure : LoadingText;
            var role = state.DiffFailure.Length > 0 ? SegmentRole.Error : SegmentRole.Loading;

            return builder.Append(row == 0 ? $" {text}" : string.Empty, role).Build();
        }

        var index = scroll + row;
        if (index >= diff.Rows.Count)
        {
            return builder.Build();
        }

        var diffRow = diff.Rows[index];
        var (marker, rowRole) = StyleOf(diffRow.Kind);

        var code = Printable(diffRow.Text);
        if (state.DiffColumn > 0 && DiffRowRenderer.IsScrollable(diffRow.Kind))
        {
            var skip = TextWidth.SkipColumns(code, state.DiffColumn);
            code = new string(' ', skip.Overshoot) + code[skip.Index..];
        }

        return builder.Append($" {marker}{code}", rowRole).Build();
    }

    /// <summary>The columns of the widest code line of a diff as the history draws it: where sideways scrolling
    /// stops.</summary>
    /// <param name="diff">The diff.</param>
    public static int WidestColumns(DiffDocument diff)
    {
        var widest = 0;
        foreach (var row in diff.Rows)
        {
            if (DiffRowRenderer.IsScrollable(row.Kind))
            {
                widest = Math.Max(widest, TextWidth.Of(Printable(row.Text)));
            }
        }

        return widest;
    }

    private static StyledLine Body(StyledLine list, StyledLine diff, int inner, GraphGlyphSet glyphs)
    {
        var rule = glyphs.For(LineDirections.Up | LineDirections.Down).ToString();
        var divider = new StyledSegment(rule, SegmentRole.Divider);
        var builder = new LineBuilder(inner, glyphs.Ellipsis).Append(list);
        builder.Append(new StyledLine([divider]));

        return OverlayBox.Wrap(builder.Append(diff).Build(), glyphs);
    }

    private static DiffMark StyleOf(DiffRowKind kind) => kind switch
    {
        DiffRowKind.Added => new DiffMark("+", SegmentRole.DiffAdded),
        DiffRowKind.Removed => new DiffMark("-", SegmentRole.DiffRemoved),
        DiffRowKind.HunkHeader => new DiffMark(string.Empty, SegmentRole.DiffHunk),
        DiffRowKind.FileHeader => new DiffMark(string.Empty, SegmentRole.DiffFile),
        DiffRowKind.Warning => new DiffMark(string.Empty, SegmentRole.Error),
        DiffRowKind.Note or DiffRowKind.NoNewline => new DiffMark(string.Empty, SegmentRole.Faint),
        _ => new DiffMark(" ", SegmentRole.Plain),
    };

    // A tab or other control character would shift the columns the frame was measured for.
    private static string Printable(string text) =>
        text.Replace("\t", "    ", StringComparison.Ordinal).Replace("\r", string.Empty, StringComparison.Ordinal);

    private static string FooterLead(FileHistoryState state)
    {
        var position = state.Entries.Count == 0 ? 0 : ListViewport.ClampIndex(state.SelectedIndex, state.Entries.Count) + 1;

        return string.Create(CultureInfo.InvariantCulture, $"{position}/{state.Entries.Count}");
    }

    private static ListWindow Window(int count, int selectedIndex, int maximumRows) =>
        ListViewport.Of(selectedIndex, count, maximumRows).Follow(ScrollPolicy.Centre).Window;

    private readonly record struct FrameSize(int Width, int Rows, int ListWidth, int DiffWidth);
}
