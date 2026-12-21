using Gitunia.Tui.Rendering.Screen;
using System.Globalization;
using System.Text;
using Gitunia.App.Blame;
using Gitunia.Core.Blame;
using Gitunia.Core.Hints;
using Gitunia.Core.Keymap;
using Gitunia.Core.Lists;
using Gitunia.Core.Mouse;
using Gitunia.Core.Text;
using Gitunia.Core.Visual;
using Gitunia.Git.Blame.Models;
using Gitunia.Tui.Rendering.Files;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Views.Theme;

namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>
/// Lays out the blame view over the whole screen but the status bar: a gutter with the short id, the author and the
/// age, the line number and the line. Only the visible lines are built, so a 50 000 line file costs the same as a
/// short one.
/// </summary>
public static class BlameFrameBuilder
{
    // The title, the footer and the bottom rule; the chip rows come on top.
    private const int FixedChromeRows = 3;
    private const int IdWidth = 9;
    private const int AuthorWidth = 14;
    private const int AgeWidth = 10;
    private const int NumberPadding = 5;
    private const int WideGutterMinimum = 72;
    private const int TabWidth = BlameState.TabWidth;
    private const int BorderColumns = 1;
    private const int CodeLeadWidth = 3;
    private const char Tab = '\t';
    private const string Pending = "...";
    private const string Uncommitted = "uncommitted";
    private const string Separator = " ";
    private const string Divider = "|";
    private const int PercentScale = 100;

    // The switches in force, as the title row names them.
    private const string SwitchesLead = "on: ";

    // What a key does to the line under the cursor: the hints of the view that have a chip label.
    private static readonly HintChip[] ActionChips = ActionRow.ChipsOf(HintSet.ForBlameList());

    /// <summary>The blame frame for a screen, or null when the screen is too small to show it.</summary>
    public static OverlayFrame? Build(
        BlameState state,
        BlameData? data,
        DateTimeOffset now,
        int screenWidth,
        int screenHeight,
        GraphGlyphSet glyphs,
        ChipKeys? keys = null)
    {
        var rows = VisibleRows(screenWidth, screenHeight, keys);
        if (screenWidth < OverlayBox.MinimumWidth || rows < 1)
        {
            return null;
        }

        var heading = $"Blame: {state.Title}";
        var lines = new List<StyledLine> { TitleRow(heading, state.ActiveOptions, screenWidth, glyphs, keys) };
        var top = TopOf(state, rows);
        if (data is null)
        {
            lines.Add(OverlayBox.Text($"Reading {state.Path}...", screenWidth, glyphs, SegmentRole.Faint));
        }
        else if (state.LineCount == 0)
        {
            lines.Add(OverlayBox.Text("the file is empty", screenWidth, glyphs, SegmentRole.Faint));
        }

        for (var line = top; data is not null && line < Math.Min(state.LineCount, top + rows); line++)
        {
            lines.Add(Row(state, data, line, now, screenWidth, glyphs));
        }

        while (lines.Count < rows + 1)
        {
            lines.Add(OverlayBox.Text(string.Empty, screenWidth, glyphs));
        }

        lines.AddRange(ChipRows(screenWidth, keys)
            .Select(row => HintChipRows.Line(row, screenWidth, glyphs)));
        var targets = new List<FrameTarget>();
        lines.Add(OverlayBox.Hints(
            ActionRow.FooterOf(HintSet.ForBlame(state)),
            targets,
            lines.Count,
            screenWidth,
            glyphs,
            FooterLead(state),
            field: SearchField(state)));
        lines.Add(OverlayBox.Bottom(screenWidth, glyphs));

        return new OverlayFrame(0, 0, lines, targets);
    }

    /// <summary>Lines the view shows at a screen size (the page size of the half-page motions).</summary>
    public static int VisibleRows(int screenWidth, int screenHeight, ChipKeys? keys = null) =>
        screenHeight - ScreenLayout.StatusRows(screenWidth, screenHeight) - FixedChromeRows - ChipRows(screenWidth, keys).Count;

    /// <summary>The file line shown on a frame line, or null for none.</summary>
    public static int? LineIndexAt(
        BlameState state,
        int frameLine,
        int screenWidth,
        int screenHeight,
        ChipKeys? keys = null)
    {
        var rows = VisibleRows(screenWidth, screenHeight, keys);
        var offset = frameLine - 1;
        var line = TopOf(state, rows) + offset;
        if (offset >= 0 && offset < rows && line < state.LineCount)
        {
            return line;
        }

        return null;
    }

    /// <summary>The mouse view of the chip or title button at a frame position; null when there is none.</summary>
    public static string? ActionAt(
        int frameLine,
        int frameColumn,
        int screenWidth,
        int screenHeight,
        ChipKeys? keys = null)
    {
        if (frameLine == 0)
        {
            var button = ViewButton(screenWidth, keys);

            return button is not null && frameColumn >= button.Start && frameColumn < button.Start + button.Width
                ? button.View
                : null;
        }

        var chips = ChipRows(screenWidth, keys);
        var index = frameLine - 1 - VisibleRows(screenWidth, screenHeight, keys);

        return index >= 0 && index < chips.Count ? HintChipRows.ViewAt(chips[index], frameColumn) : null;
    }

    /// <summary>The <c>view ▾</c> chip at the right end of the title row, the chip of diffs and file lists; null when
    /// the screen has no room for it. Its dropdown hangs under it.</summary>
    /// <param name="screenWidth">The screen width.</param>
    /// <param name="keys">The keymap lookup of <see cref="Build"/>.</param>
    public static TitleButton? ViewButton(int screenWidth, ChipKeys? keys = null) =>
        ViewChip.Layout(DefaultMouseMap.BlameViewButton, DefaultKeymap.BlameView, 0, screenWidth, keys);

    private static List<List<HintChip>> ChipRows(int width, ChipKeys? keys) =>
        ActionRow.Flow(ActionChips, DefaultKeymap.BlameView, width, keys);

    // The path on the left (cut first when the row is narrow), then the switches in force, left out when they do not
    // fit, and the view chip at the right end.
    private static StyledLine TitleRow(
        string heading,
        BlameOptions options,
        int width,
        GraphGlyphSet glyphs,
        ChipKeys? keys)
    {
        var button = ViewButton(width, keys);
        var room = button?.Start ?? width;
        var names = SwitchesInForce(options);
        var switches = names.Length == 0 ? string.Empty : $" {SwitchesLead}{names} ";
        if (TextWidth.Of(switches) > room)
        {
            switches = string.Empty;
        }

        var left = TextWidth.Fit($" {heading}", room - TextWidth.Of(switches), glyphs.Ellipsis);
        var gap = Math.Max(0, room - TextWidth.Of(left) - TextWidth.Of(switches));
        var title = new LineBuilder(width, glyphs.Ellipsis)
            .Append(left + new string(' ', gap) + switches, SegmentRole.OverlayTitle);
        if (button is not null)
        {
            title.Append(new StyledLine(KeyedChip.Segments(button, glyphs)));
        }

        return title.Build(SegmentRole.OverlayTitle);
    }

    private static string SwitchesInForce(BlameOptions options)
    {
        var names = new List<string>();
        if (options.IgnoreWhitespace)
        {
            names.Add("whitespace");
        }

        if (options.DetectMoves)
        {
            names.Add("moved");
        }

        if (options.DetectCopies)
        {
            names.Add("copied");
        }

        return string.Join(", ", names);
    }

    // The search being typed, drawn with a cursor cell instead of the plain lead.
    private static CaretField? SearchField(BlameState state) =>
        state is { HasSearch: true, IsEditingSearch: true }
            ? CaretField.Of("/", state.Search)
            : null;

    /// <summary>The first file line shown at a screen size: the one the mouse pinned, else the one that centres the
    /// cursor.</summary>
    /// <param name="state">The view.</param>
    /// <param name="screenWidth">The screen width.</param>
    /// <param name="screenHeight">The screen height.</param>
    /// <param name="keys">The keymap lookup of <see cref="Build"/>.</param>
    public static int TopLine(BlameState state, int screenWidth, int screenHeight, ChipKeys? keys = null) =>
        TopOf(state, VisibleRows(screenWidth, screenHeight, keys));

    private static int TopOf(BlameState state, int rows)
    {
        if (state.PinnedTop is { } pinned)
        {
            return ListViewport.Of(0, pinned, state.LineCount, rows).Top;
        }

        return TopOf(state.Cursor, state.LineCount, rows);
    }

    private static int TopOf(int cursor, int count, int rows) =>
        ListViewport.TopFor(cursor, 0, count, rows, ScrollPolicy.Centre);

    private static StyledLine Row(
        BlameState state,
        BlameData data,
        int line,
        DateTimeOffset now,
        int width,
        GraphGlyphSet glyphs)
    {
        var inner = OverlayBox.InnerWidth(width);
        var builder = new LineBuilder(inner, glyphs.Ellipsis).Append(Separator, SegmentRole.Plain);
        var owner = data.OwnerOf(line);
        var isWide = width >= WideGutterMinimum;
        builder.Append(Pad(IdText(owner), IdWidth, glyphs), owner is null ? SegmentRole.Faint : SegmentRole.Hash);
        if (isWide)
        {
            builder
                .Append(Pad(AuthorText(owner), AuthorWidth, glyphs), SegmentRole.Plain)
                .Append(Pad(AgeText(owner, now), AgeWidth, glyphs), SegmentRole.Faint);
        }

        var text = Printable(data.Lines[line]);
        var skip = TextWidth.SkipColumns(text, state.HorizontalScroll);
        var number = (line + 1).ToString(CultureInfo.InvariantCulture).PadLeft(NumberPadding);
        builder
            .Append($"{number}{Separator}{Divider}{Separator}", SegmentRole.Faint)
            .Append(new string(' ', skip.Overshoot) + text[skip.Index..], SegmentRole.Plain);

        return OverlayBox.Wrap(Marked(state, data, line, builder.Build(), width), glyphs, line == state.Cursor);
    }

    // The line with the selection drawn on it: every segment of a selected line, or the selected characters only.
    private static StyledLine Marked(BlameState state, BlameData data, int line, StyledLine inner, int width)
    {
        if (state.Selection is not { } selection)
        {
            return inner;
        }

        var range = selection.RangeTo(state.Cursor);
        if (!range.Contains(line))
        {
            return inner;
        }

        if (selection.TextTo(state.Cursor) is not { } text)
        {
            return inner with
            {
                Segments = [.. inner.Segments.Select(segment => segment with { Selection = SegmentSelection.Range })],
            };
        }

        var raw = data.Lines[line];
        if (text.SpanOn(line, raw) is not { } span)
        {
            return inner;
        }

        var start = CodeStart(width) - BorderColumns;
        var scroll = state.HorizontalScroll;
        var from = start + Math.Max(0, ShownColumns.OfIndex(raw, span.First, TabWidth) - scroll);
        var to = start + ShownColumns.OfIndex(raw, span.Last, TabWidth)
            + ShownColumns.WidthAt(raw, span.Last, TabWidth) - scroll;

        // A selection scrolled out of sight leaves nothing to mark.
        return to <= start ? inner : SelectionMarker.Mark(inner, from, to);
    }

    /// <summary>The frame column where the code of a line starts at a screen width.</summary>
    /// <param name="screenWidth">The screen width.</param>
    public static int CodeStart(int screenWidth)
    {
        var gutter = screenWidth >= WideGutterMinimum ? IdWidth + AuthorWidth + AgeWidth : IdWidth;

        return BorderColumns + Separator.Length + gutter + NumberPadding + CodeLeadWidth;
    }

    /// <summary>The columns of code a line shows at a screen width.</summary>
    /// <param name="screenWidth">The screen width.</param>
    public static int CodeColumns(int screenWidth) => Math.Max(0, screenWidth - BorderColumns - CodeStart(screenWidth));

    /// <summary>The index of the character of a line drawn at a frame column, 0 for an empty line and the last one
    /// past the end; null in the gutter.</summary>
    /// <param name="text">The text of the line.</param>
    /// <param name="frameColumn">The frame column.</param>
    /// <param name="screenWidth">The screen width.</param>
    /// <param name="scroll">The columns the code is scrolled sideways.</param>
    public static int? CharacterAt(string text, int frameColumn, int screenWidth, int scroll = 0)
    {
        var shown = frameColumn - CodeStart(screenWidth);

        return shown < 0 ? null : ShownColumns.IndexAt(text, shown + scroll, TabWidth);
    }

    /// <summary>The columns of the widest line as the view draws it: where sideways scrolling stops.</summary>
    /// <param name="data">The lines.</param>
    public static int WidestColumns(BlameData data)
    {
        var widest = 0;
        foreach (var line in data.Lines)
        {
            widest = Math.Max(widest, TextWidth.Of(Printable(line)));
        }

        return widest;
    }

    /// <summary>The file line shown on a frame line, the first or last shown one for a line above or below them;
    /// null when no line is shown.</summary>
    /// <param name="state">The view.</param>
    /// <param name="frameLine">The frame line.</param>
    /// <param name="screenWidth">The screen width.</param>
    /// <param name="screenHeight">The screen height.</param>
    /// <param name="keys">The keymap lookup of <see cref="Build"/>.</param>
    public static int? NearestLineIndexAt(
        BlameState state,
        int frameLine,
        int screenWidth,
        int screenHeight,
        ChipKeys? keys = null)
    {
        var rows = VisibleRows(screenWidth, screenHeight, keys);
        if (rows < 1 || state.LineCount == 0)
        {
            return null;
        }

        var offset = Math.Clamp(frameLine - 1, 0, rows - 1);

        return Math.Min(TopOf(state, rows) + offset, state.LineCount - 1);
    }

    private static string IdText(BlameCommit? owner)
    {
        if (owner is null)
        {
            return Pending;
        }

        var hash = ShortHash.Of(owner.Id);

        return owner.IsBoundary ? $"^{hash}" : hash;
    }

    private static string AuthorText(BlameCommit? owner)
    {
        if (owner is null)
        {
            return string.Empty;
        }

        return owner.IsUncommitted ? Uncommitted : owner.Author;
    }

    private static string AgeText(BlameCommit? owner, DateTimeOffset now)
    {
        if (owner is null || owner.IsUncommitted)
        {
            return string.Empty;
        }

        return ValueFormat.Relative(owner.AuthorTime, now);
    }

    private static string Pad(string text, int columns, GraphGlyphSet glyphs)
    {
        var fitted = TextWidth.Fit(text, columns - 1, glyphs.Ellipsis);

        return fitted + new string(' ', Math.Max(1, columns - TextWidth.Of(fitted)));
    }

    // Tabs and other control characters would break the column count.
    private static string Printable(string text)
    {
        if (!text.Any(character => character == Tab || char.IsControl(character)))
        {
            return text;
        }

        // Tabs go to tab stops and other control characters take one column, the way ShownColumns counts them.
        var builder = new StringBuilder();
        var column = 0;
        var counter = new WidthCounter();
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value == Tab)
            {
                var spaces = TabWidth - (column % TabWidth);
                builder.Append(' ', spaces);
                column += spaces;
            }
            else if (Rune.IsControl(rune))
            {
                builder.Append(' ');
                column++;
            }
            else
            {
                builder.Append(rune.ToString());
                column += counter.Next(rune);
            }
        }

        return builder.ToString();
    }

    // What is selected, so the user sees the mode without the status bar.
    private static string Selected(BlameState state)
    {
        if (state.Selection is not { } selection)
        {
            return string.Empty;
        }

        var lines = selection.RangeTo(state.Cursor).Count;
        var kind = selection.Kind == VisualKind.Chars ? " chars," : string.Empty;

        return $"  VISUAL{kind} {CountText.Plural(lines, "line")}";
    }

    private static string FooterLead(BlameState state)
    {
        if (state.HasSearch)
        {
            return $"/{state.SearchText}";
        }

        var position = state.LineCount == 0 ? 0 : state.Cursor + 1;
        var counts = string.Create(CultureInfo.InvariantCulture, $"{position}/{state.LineCount}");
        var ignore = state.IgnoreRevsFile is null ? string.Empty : "  ignore-revs";
        var text = $"{counts}{ignore}{Selected(state)}";
        if (state.IsComplete || state.LineCount == 0)
        {
            return text;
        }

        var percent = state.BlamedLines * PercentScale / state.LineCount;

        return string.Create(CultureInfo.InvariantCulture, $"{text}  blaming {percent}%");
    }
}
