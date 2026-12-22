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

    public static StyledLine Status(ScreenModel model, int width, GraphGlyphSet glyphs) =>
        Compose(model, width, glyphs).Line;

    /// <summary>The click targets of the hints the status bar draws (frame line 0, columns from the left edge).</summary>
    /// <param name="model">The screen model.</param>
    /// <param name="width">The status bar width.</param>
    /// <param name="glyphs">The characters the bar draws with.</param>
    public static IReadOnlyList<FrameTarget> StatusTargets(ScreenModel model, int width, GraphGlyphSet glyphs)
    {
        var row = Compose(model, width, glyphs);

        return HintTargets.Of(row.Hints, row.Spans, 0, 0);
    }

    // Mode, position, message and notice on the left, cut so that help, commands and quit keep their room.
    private static BarRowLine Compose(ScreenModel model, int width, GraphGlyphSet glyphs)
    {
        var showsHints = model.SearchLine is null && model.Picker is null;
        var hints = showsHints ? model.Hints ?? HintSet.For(PaneKind.Graph) : [];
        var chipWidth = TextWidth.Of($" {model.ModeName} ");
        var left = Left(model, BarRow.LeftRoom(hints, width, chipWidth, glyphs), glyphs);

        return BarRow.Build(left, hints, width, glyphs);
    }

    // Mode chip, pending prefix, position (or find bar), selected name, progress, message and the update notice.
    private static StyledLine Left(ScreenModel model, int width, GraphGlyphSet glyphs)
    {
        var position = model.Picker is { } picker ? PickerPosition(picker) : GraphPosition(model);
        var builder = new LineBuilder(width, glyphs.Ellipsis)
            .Append($" {model.ModeName} ", SegmentRole.StatusMode)
            .Append(" ", SegmentRole.Status);
        if (model.PendingKeys.Length > 0)
        {
            // A chip like the mode's: a blank inside on each side, an unfilled one after it.
            builder.Append($" {model.PendingKeys} ", SegmentRole.StatusMode)
                .Append(" ", SegmentRole.Status);
        }

        if (model.SearchLine is { } search)
        {
            AppendSearch(builder, search);
        }
        else if (TextWidth.Of(position) < builder.Remaining)
        {
            // Left out whole rather than cut: "1…" says nothing.
            builder.Append($"{position} ", SegmentRole.Status);
        }

        if (model.Picker is null && model.SearchLine is null && model.SelectedName.Length > 0)
        {
            var name = TextWidth.FitMiddle(model.SelectedName, Math.Max(MinimumNameColumns, width / NameShareDivisor), glyphs.Ellipsis);
            builder.Append($"{name} ", SegmentRole.Status);
        }

        if (model.IsLoading && model.Picker is null && TextWidth.Of(UiTexts.Loading) < builder.Remaining)
        {
            builder.Append($"{UiTexts.Loading} ", SegmentRole.StatusProgress);
        }

        if (model.Message.Length > 0)
        {
            builder.Append($" {model.Message} ", MessageRole(model));
        }

        AppendNotice(builder, model);

        return builder.BuildUnfilled();
    }

    private static void AppendNotice(LineBuilder builder, ScreenModel model)
    {
        if (model.Update is not { } update || model.Picker is not null)
        {
            return;
        }

        var notice = UpdateHintText.For(update, builder.Remaining);
        if (notice.Length > 0)
        {
            builder.Append(" ", SegmentRole.Status)
                .Append(notice, SegmentRole.StatusNotice)
                .Append(" ", SegmentRole.Status);
        }
    }

    // The caret of a find bar is a cursor cell inside the typed text, like every other field.
    private static void AppendSearch(LineBuilder builder, PromptLine search)
    {
        if (search.Caret is not { } caret)
        {
            if (search.Idle is { } idle)
            {
                builder.Append(search.Prefix, SegmentRole.Status)
                    .AppendIdle(search.Text, SegmentRole.Status, idle, TextWidth.Of(search.Prefix))
                    .Append(" ", SegmentRole.Status);
            }
            else
            {
                builder.Append($"{search.Plain} ", SegmentRole.Status);
            }

            return;
        }

        var field = new CaretField(
            search.Prefix, search.Text, caret, search.Suffix, Anchor: search.Anchor, First: search.First);
        field.AppendTo(builder, FieldRoles.Bar);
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
