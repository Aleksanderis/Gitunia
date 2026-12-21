using System.Collections.Immutable;
using System.Globalization;
using Gitunia.Core.Editing;
using Gitunia.Core.Hints;
using Gitunia.Core.Picker;
using Gitunia.Core.Status;
using Gitunia.Core.Text;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Rendering.Tabs;

namespace Gitunia.Tui.Rendering.Screen;

/// <summary>Builds the tab row and status bar lines.</summary>
public static class ChromeBuilder
{
    private const string HintGap = "  ";
    private const int RightMargin = 1;

    // Columns before the first hint of a row (and the least between the left content and the bottom row's hints).
    private const int LeadingMargin = 1;

    public static StyledLine Tabs(ScreenModel model, int width, GraphGlyphSet glyphs)
    {
        if (model.Tabs is { Count: > 0 } labels)
        {
            return TabRow(labels, width, glyphs, model.RemoteBusy, model.Keys, model.Picker is null);
        }

        if (model.TabCount == 0)
        {
            return new LineBuilder(width, glyphs.Ellipsis).Append(" no repository open: Ctrl-t to open one", SegmentRole.Status).Build(SegmentRole.Status);
        }

        return new LineBuilder(width, glyphs.Ellipsis)
            .Append(" ", SegmentRole.Status)
            .Append($"  {model.TabNumber} {model.RepositoryName}  ", SegmentRole.ActiveTab)
            .Append(model.TabCount > 1 ? $"  {model.TabCount} tabs" : string.Empty, SegmentRole.Status)
            .Build(SegmentRole.Status);
    }

    // The selected sidebar name gets at most a third of the line (cut in the middle), so hints and messages stay.
    private const int NameShareDivisor = 3;
    private const int MinimumNameColumns = 12;

    public static StyledLine Status(ScreenModel model, int width, GraphGlyphSet glyphs)
    {
        var hint = model.Update is { } notice && model.Picker is null ? UpdateHintText.For(notice, width) : string.Empty;
        if (hint.Length == 0)
        {
            return StatusLeft(model, width, glyphs);
        }

        var left = StatusLeft(model, width - TextWidth.Of(hint) - UpdateHintText.Gap, glyphs);

        return new LineBuilder(width, glyphs.Ellipsis)
            .Append(left)
            .Append(new string(' ', UpdateHintText.Gap), SegmentRole.Status)
            .Append(hint, SegmentRole.StatusNotice)
            .Build(SegmentRole.Status);
    }

    /// <summary>The status bar's rows on a screen of <paramref name="height"/> rows: one, or two when the screen is
    /// tall enough and the hints would be cut (<see cref="PaneSizing.StatusRows"/>). The upper row is the hint row,
    /// right-aligned; when the hints do not all fit in it they are split between the rows in declared order so both
    /// carry about the same width. The bottom row keeps the mode chip, position and message at the left, the update
    /// notice at the right end and its share of the hints right-aligned between them. Both rows span the full width in
    /// the bar's background.</summary>
    /// <param name="model">The screen model.</param>
    /// <param name="width">The status bar width.</param>
    /// <param name="height">The screen height.</param>
    /// <param name="glyphs">The characters the bar draws with.</param>
    public static IReadOnlyList<StyledLine> StatusLines(ScreenModel model, int width, int height, GraphGlyphSet glyphs)
    {
        if (ScreenLayout.StatusRows(width, height) < 2)
        {
            return [Status(model, width, glyphs)];
        }

        var layout = TwoRows(model, width, glyphs);

        return [layout.First, layout.Second];
    }

    /// <summary>The click targets of the hints the status bar draws (frame line 0 is its first row, columns from the left
    /// edge).</summary>
    /// <param name="model">The screen model.</param>
    /// <param name="width">The status bar width.</param>
    /// <param name="height">The screen height.</param>
    /// <param name="glyphs">The characters the bar draws with.</param>
    public static IReadOnlyList<FrameTarget> StatusTargets(ScreenModel model, int width, int height, GraphGlyphSet glyphs)
    {
        if (ScreenLayout.StatusRows(width, height) >= 2)
        {
            return TwoRows(model, width, glyphs).Targets;
        }

        var hint = model.Update is { } notice && model.Picker is null ? UpdateHintText.For(notice, width) : string.Empty;
        var leftWidth = hint.Length == 0 ? width : width - TextWidth.Of(hint) - UpdateHintText.Gap;
        var spans = new List<HintSpan>();
        StatusLeft(model, leftWidth, glyphs, spans);

        return HintTargets.Of(model.Hints ?? HintSet.For(PaneKind.Graph), spans, 0, 0);
    }

    private sealed record StatusRowPair(StyledLine First, StyledLine Second, IReadOnlyList<FrameTarget> Targets);

    private static StatusRowPair TwoRows(ScreenModel model, int width, GraphGlyphSet glyphs)
    {
        var update = model.Picker is null ? model.Update : null;
        var notice = update is null ? string.Empty : UpdateHintText.For(update, width);
        var noticeColumns = notice.Length == 0 ? 0 : TextWidth.Of(notice) + RightMargin;
        var leftWidth = notice.Length == 0 ? width : Math.Max(0, width - noticeColumns - UpdateHintText.Gap);
        var left = LeftBuilder(model, leftWidth, glyphs).BuildUnfilled();
        var leftUsed = left.Segments.Sum(segment => TextWidth.Of(segment.Text));
        var hints = model.Hints ?? HintSet.For(PaneKind.Graph);
        var items = model.SearchLine is null && model.Picker is null ? HintBar.Items(hints, glyphs.IsAscii).ToImmutableArray() : [];

        var upperAvailable = width - RightMargin - LeadingMargin;
        var lowerEnd = width - (notice.Length == 0 ? RightMargin : noticeColumns + UpdateHintText.Gap);
        var upperCount = Split(items, upperAvailable, lowerEnd - leftUsed - LeadingMargin, out var lowerCount);

        var targets = new List<FrameTarget>();
        var upper = new LineBuilder(width, glyphs.Ellipsis);
        var upperSpans = AppendRightAligned(upper, items, 0, upperCount, width - RightMargin);
        targets.AddRange(HintTargets.Of(hints.Take(upperCount).ToList(), upperSpans, 0, 0));

        var lower = new LineBuilder(width, glyphs.Ellipsis).Append(left);
        var lowerSpans = AppendRightAligned(lower, items, upperCount, lowerCount, lowerEnd);
        targets.AddRange(HintTargets.Of(hints.Skip(upperCount).Take(lowerCount).ToList(), lowerSpans, 1, 0));
        if (notice.Length > 0)
        {
            lower.Append(new string(' ', Math.Max(0, width - noticeColumns - lower.Used)), SegmentRole.Status);
            lower.Append(notice, SegmentRole.StatusNotice);
        }

        return new StatusRowPair(upper.Build(SegmentRole.Status), lower.Build(SegmentRole.Status), targets);
    }

    private static int RunWidth(ImmutableArray<HintItem> items, int first, int count)
    {
        var total = Math.Max(0, count - 1) * HintGap.Length;
        for (var index = first; index < first + count; index++)
        {
            total += HintBar.Width(items[index]);
        }

        return total;
    }

    // Splits the hints in declared order: all in the upper row when they fit; else the cut that makes the two rows
    // closest in width (both within their space); else the upper row filled and the lower one with what still fits.
    private static int Split(ImmutableArray<HintItem> items, int upperAvailable, int lowerAvailable, out int lowerCount)
    {
        lowerCount = 0;
        if (RunWidth(items, 0, items.Length) <= upperAvailable)
        {
            return items.Length;
        }

        var best = -1;
        var bestWidth = int.MaxValue;
        for (var cut = 0; cut <= items.Length; cut++)
        {
            var upperWidth = RunWidth(items, 0, cut);
            var lowerWidth = RunWidth(items, cut, items.Length - cut);
            var wider = Math.Max(upperWidth, lowerWidth);
            if (upperWidth <= upperAvailable && lowerWidth <= lowerAvailable && wider < bestWidth)
            {
                best = cut;
                bestWidth = wider;
            }
        }

        if (best >= 0)
        {
            lowerCount = items.Length - best;

            return best;
        }

        var count = 0;
        while (count < items.Length && RunWidth(items, 0, count + 1) <= upperAvailable)
        {
            count++;
        }

        while (lowerCount < items.Length - count && RunWidth(items, count, lowerCount + 1) <= lowerAvailable)
        {
            lowerCount++;
        }

        return count;
    }

    // Draws the hints so the last one ends at column `end` (the builder's columns); returns each hint's columns.
    private static List<HintSpan> AppendRightAligned(
        LineBuilder builder,
        ImmutableArray<HintItem> items,
        int first,
        int count,
        int end)
    {
        var spans = new List<HintSpan>();
        if (count == 0)
        {
            return spans;
        }

        var padding = Math.Max(0, end - RunWidth(items, first, count) - builder.Used);
        builder.Append(new string(' ', padding), SegmentRole.Status);
        for (var index = first; index < first + count; index++)
        {
            if (index > first)
            {
                builder.Append(HintGap, SegmentRole.Status);
            }

            var start = builder.Used;
            HintBar.AppendOne(builder, items[index]);
            spans.Add(new HintSpan(start, builder.Used - start));
        }

        return spans;
    }

    private static StyledLine StatusLeft(
        ScreenModel model,
        int width,
        GraphGlyphSet glyphs,
        List<HintSpan>? spans = null)
    {
        return StatusLeft(model, width, glyphs, spans, out _, false);
    }

    // With <paramref name="fitOnly"/> only the hints that fit are drawn and their count is returned in
    // <paramref name="shown"/>, for the second row to continue with; otherwise the row is cut from the right.
    private static StyledLine StatusLeft(
        ScreenModel model,
        int width,
        GraphGlyphSet glyphs,
        List<HintSpan>? spans,
        out int shown,
        bool fitOnly = true)
    {
        shown = 0;
        var builder = LeftBuilder(model, width, glyphs);
        if (model.SearchLine is null && model.Picker is null)
        {
            shown = AppendHints(builder, model.Hints ?? HintSet.For(PaneKind.Graph), spans, fitOnly, glyphs.IsAscii);
        }

        return builder.Build(SegmentRole.Status);
    }

    // Mode chip, pending prefix, position (or find bar), selected name, progress and message: all left of the hints.
    private static LineBuilder LeftBuilder(ScreenModel model, int width, GraphGlyphSet glyphs)
    {
        var position = model.Picker is { } picker ? PickerPosition(picker) : GraphPosition(model);
        var builder = new LineBuilder(width, glyphs.Ellipsis)
            .Append($" {model.ModeName} ", SegmentRole.StatusMode)
            .Append(" ", SegmentRole.Status);
        if (model.PendingKeys.Length > 0)
        {
            builder.Append($"{model.PendingKeys} ", SegmentRole.StatusMode);
        }

        if (model.SearchLine is { } search)
        {
            AppendSearch(builder, search);
        }
        else
        {
            builder.Append($"{position} ", SegmentRole.Status);
        }

        if (model.Picker is null && model.SearchLine is null && model.SelectedName.Length > 0)
        {
            var name = TextWidth.FitMiddle(model.SelectedName, Math.Max(MinimumNameColumns, width / NameShareDivisor), glyphs.Ellipsis);
            builder.Append($"{name} ", SegmentRole.Status);
        }

        if (model.IsLoading && model.Picker is null)
        {
            builder.Append($"{UiTexts.Loading} ", SegmentRole.StatusProgress);
        }

        if (model.Message.Length > 0)
        {
            builder.Append($" {model.Message} ", MessageRole(model));
        }

        return builder;
    }

    // The caret of a find bar is a cursor cell inside the typed text, like every other field.
    private static void AppendSearch(LineBuilder builder, PromptLine search)
    {
        if (search.Caret is not { } caret)
        {
            builder.Append($"{search.Plain} ", SegmentRole.Status);

            return;
        }

        new CaretField(search.Prefix, search.Text, caret, search.Suffix).AppendTo(builder, FieldRoles.Bar);
        builder.Append(" ", SegmentRole.Status);
    }

    // The picker's status bar keeps the mode chip and the position of the highlight; its keys are in the box.
    private static string PickerPosition(PickerState picker)
    {
        var selected = picker.Rows.IsEmpty ? 0 : picker.Highlight + 1;
        var total = picker.Rows.Length;
        return $"{selected.ToString(CultureInfo.InvariantCulture)}/{total.ToString(CultureInfo.InvariantCulture)}";
    }

    private static string GraphPosition(ScreenModel model)
    {
        var selected = model.SelectedPosition.ToString(CultureInfo.InvariantCulture);
        var loaded = model.LoadedCount.ToString(CultureInfo.InvariantCulture);
        var more = model.IsLoading || model.TruncatedTotal is not null ? "+" : string.Empty;
        var position = $"{selected}/{loaded}{more}";
        if (model.TruncatedTotal is { } total)
        {
            position += $" of {total.ToString(CultureInfo.InvariantCulture)}";
        }

        return position;
    }

    // One role per severity, a filled chip while the message is fresh. No severity (a key's own notice, progress)
    // keeps the plain bar style, except progress of a running remote operation.
    private static SegmentRole MessageRole(ScreenModel model) => model.MessageSeverity switch
    {
        null => model.RemoteBusy ? SegmentRole.StatusProgress : SegmentRole.Status,
        StatusSeverity.Error => model.MessageIsFresh ? SegmentRole.StatusErrorFresh : SegmentRole.StatusError,
        StatusSeverity.Warning => model.MessageIsFresh ? SegmentRole.StatusWarningFresh : SegmentRole.StatusWarning,
        _ => model.MessageIsFresh ? SegmentRole.StatusNoticeFresh : SegmentRole.StatusNotice,
    };

    // Returns how many hints were drawn: only whole hints that fit with <paramref name="fitOnly"/>, else all of them, the
    // last ones cut at the right edge.
    private static int AppendHints(LineBuilder builder, IReadOnlyList<KeyHint> hints, List<HintSpan>? spans, bool fitOnly, bool ascii)
    {
        if (fitOnly)
        {
            var fitted = new List<HintSpan>();
            var count = HintBar.AppendFitting(builder, HintBar.Items(hints, ascii), HintGap, fitted);
            spans?.AddRange(fitted);

            return count;
        }

        var drawn = HintBar.Append(builder, HintBar.Items(hints, ascii), HintGap);
        spans?.AddRange(drawn);

        return drawn.Count;
    }

    private static StyledLine TabRow(
        IReadOnlyList<TabLabel> labels,
        int width,
        GraphGlyphSet glyphs,
        bool remoteBusy,
        ChipKeys? keys,
        bool showRemoteChips)
    {
        var cells = TabBarLayout.Layout(labels, width, glyphs, keys);
        var builder = new LineBuilder(width, glyphs.Ellipsis).Append(new string(' ', TabBarLayout.LeftMargin), SegmentRole.Status);
        if (cells.Count > 0 && cells[0].Number > 1)
        {
            builder.Append("< ", SegmentRole.Status);
        }

        for (var index = 0; index < cells.Count; index++)
        {
            builder.Append(index > 0 ? " " : string.Empty, SegmentRole.Status);
            builder.Append(
                cells[index].IsActive ? cells[index].Text : ButtonLabel.For(cells[index].Text, glyphs.IsAscii),
                cells[index].IsActive ? SegmentRole.ActiveTab : SegmentRole.RepositoryTab);
        }

        builder.Append(" ", SegmentRole.Status);
        builder.Append(TabBarLayout.NewTabLabel, SegmentRole.BarButton);
        if (showRemoteChips && RemoteChips.Start(width, keys) is { } chipsStart)
        {
            AppendRemoteChips(builder, width, chipsStart, remoteBusy, glyphs, keys);
        }

        if (TabBarLayout.CommandsStart(width, keys) is { } commandsStart)
        {
            builder.Append(new string(' ', Math.Max(0, commandsStart - (width - builder.Remaining))), SegmentRole.Status);
            foreach (var piece in KeyedChip.Segments(
                TabBarLayout.CommandsChip(keys),
                glyphs,
                ChipStyle.Bar(glyphs.IsAscii)))
            {
                builder.Append(piece.Text, piece.Role);
            }
        }

        return builder.Build(SegmentRole.Status);
    }

    private static void AppendRemoteChips(
        LineBuilder builder,
        int width,
        int start,
        bool isBusy,
        GraphGlyphSet glyphs,
        ChipKeys? keys)
    {
        builder.Append(new string(' ', Math.Max(0, start - (width - builder.Remaining))), SegmentRole.Status);
        var first = true;
        foreach (var chip in RemoteChips.Shown(width, isBusy, keys))
        {
            builder.Append(first ? string.Empty : " ", SegmentRole.Status);

            // The key is styled like a status bar hint: bold accent key, plain description.
            var pieces = KeyedChip.Segments(chip, glyphs, ChipStyle.Bar(glyphs.IsAscii));
            foreach (var piece in pieces)
            {
                builder.Append(piece.Text, piece.Role);
            }

            first = false;
        }
    }
}
