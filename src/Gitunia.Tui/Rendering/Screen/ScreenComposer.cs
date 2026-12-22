using Gitunia.Core.Graph;
using Gitunia.Core.Keymap.Repeat;
using Gitunia.Core.Lists;
using Gitunia.Core.Search.Models;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Tui.Rendering.Details;
using Gitunia.Tui.Rendering.Diff;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Panes;
using Gitunia.Tui.Rendering.Sidebar;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Rendering.WorkingTree;

namespace Gitunia.Tui.Rendering.Screen;

/// <summary>Lays out a whole frame as styled lines, without a terminal: what snapshot tests and <c>--print-frame</c> show.</summary>
public static class ScreenComposer
{
    /// <param name="model">The chrome content.</param>
    /// <param name="graph">The loaded commits.</param>
    /// <param name="selectedItem">Selected list item (the reserved leading rows count as items).</param>
    /// <param name="topItem">First visible list item.</param>
    /// <param name="width">Terminal columns.</param>
    /// <param name="height">Terminal rows.</param>
    /// <param name="glyphs">The characters to draw the graph with.</param>
    /// <param name="sidebar">The sidebar to show left of the graph (when the terminal is wide enough), or null for none.</param>
    /// <param name="highlight">The active graph search whose matches are highlighted, null when none.</param>
    /// <param name="detail">The commit detail pane below the graph, or null to leave it out (it is also left out on short screens).</param>
    /// <param name="diff">The diff pane, or null when none is open (then <paramref name="arrangement"/> must not open or zoom the diff).</param>
    /// <param name="arrangement">Whether the diff is open and which pane is zoomed, null for the normal layout.</param>
    /// <param name="upstreamGoneBranches">Local branches whose upstream is gone (marked); null if none.</param>
    /// <param name="remoteNamedBranches">Local branches whose labels name their remotes; null if none.</param>
    public static IReadOnlyList<StyledLine> Compose(
        ScreenModel model,
        CommitGraph graph,
        int selectedItem,
        int topItem,
        int width,
        int height,
        GraphGlyphSet glyphs,
        DetailPaneModel? detail = null,
        SidebarModel? sidebar = null,
        SearchQuery? highlight = null,
        DiffPaneModel? diff = null,
        PaneArrangement? arrangement = null,
        IReadOnlySet<string>? upstreamGoneBranches = null,
        IReadOnlySet<string>? remoteNamedBranches = null,
        GraphLeadingRows? leading = null)
    {
        var lines = new List<StyledLine>(height);
        var bannerRows = BannerRenderer.Rows(model, height);
        var frameHeight = height - bannerRows;
        if (height > ScreenLayout.TabRow)
        {
            lines.Add(ChromeBuilder.Tabs(model, width, glyphs));
        }

        detail = detail is null ? null : detail with { IsRepeating = model.RepeatPane == PaneKind.Detail };
        diff = model.RepeatPane == PaneKind.Diff ? WithRepeatMarker(diff) : diff;
        var layout = arrangement ?? PaneArrangement.Normal;
        var isPicker = model.Picker is not null;
        var rects = RectsFor(isPicker, width, frameHeight, layout, diff);
        var focused = FocusedPane(sidebar, detail, diff);
        var sidebarTitle = model.RepositoryName.Length > 0 ? model.RepositoryName : "Repository";
        var gridFocus = isPicker ? PaneKind.Graph : focused;
        var isSidebarRepeating = model.RepeatPane == PaneKind.Sidebar;
        var isGraphRepeating = model.RepeatPane == PaneKind.Graph;
        var gridSidebarTitle = isPicker ? string.Empty : RepeatMode.Mark(sidebarTitle, isSidebarRepeating);
        var gridGraphTitle = isPicker ? string.Empty : RepeatMode.Mark("History", isGraphRepeating);
        var grid = FrameGrid.Build(width, frameHeight, rects, gridFocus, glyphs, gridSidebarTitle, gridGraphTitle);
        var overlays = new List<PaneLines>();
        if (isPicker)
        {
            var pickerLines = PickerComposer.Compose(
                model.Picker!,
                model.HomeDirectory,
                rects.Graph.Width,
                rects.Graph.Height,
                glyphs,
                model.Keys,
                model.PickerBranches);
            var pickerLayout = PickerLayout.Compute(model.Picker!, rects.Graph.Width, rects.Graph.Height);
            overlays.Add(new PaneLines(
                rects.Graph.X + pickerLayout.BoxX,
                rects.Graph.Y + pickerLayout.BoxY,
                pickerLines,
                SegmentSelection.Focused));
        }
        else
        {
            var showsCutMarker = model.TruncatedTotal is not null && !model.IsLoading;
            var padding = PanePadding.ColumnsFor(width);
            AddPanes(
                overlays,
                graph,
                selectedItem,
                topItem,
                glyphs,
                detail,
                sidebar,
                highlight,
                diff,
                rects,
                padding,
                showsCutMarker,
                upstreamGoneBranches,
                remoteNamedBranches,
                leading);
        }

        for (var row = ScreenLayout.FrameTop; row < frameHeight - 1; row++)
        {
            lines.Add(BuildRow(grid, row, width, overlays));
        }

        if (bannerRows > 0)
        {
            lines.Add(BannerRenderer.RowLine(model, width, glyphs));
        }

        if (height > ScreenLayout.TabRow + 1)
        {
            lines.Add(ChromeBuilder.Status(BannerRenderer.ForStatusBar(model, height), width, glyphs));
        }

        return lines;
    }

    /// <summary>Lays out the Changes view as styled lines, without a terminal: what snapshot tests and <c>--print-frame</c> show.</summary>
    /// <param name="model">The chrome content.</param>
    /// <param name="working">What the view shows.</param>
    /// <param name="width">Terminal columns.</param>
    /// <param name="height">Terminal rows.</param>
    /// <param name="glyphs">The character set.</param>
    public static IReadOnlyList<StyledLine> ComposeWorkingTree(
        ScreenModel model,
        WorkingTreeModel working,
        int width,
        int height,
        GraphGlyphSet glyphs)
    {
        var lines = new List<StyledLine>(height);
        var bannerRows = BannerRenderer.Rows(model, height);
        var frameHeight = height - bannerRows;
        if (height > ScreenLayout.TabRow)
        {
            lines.Add(ChromeBuilder.Tabs(model, width, glyphs));
        }

        var rects = WorkingTreeLayout.Compute(width, frameHeight, working.Focused, working.IsDiffZoomed, working.ListWidth);
        var isUnstagedFocused = working.Focused == PaneKind.WorkingUnstaged;
        var isStagedFocused = working.Focused == PaneKind.WorkingStaged;
        var isMessageFocused = working.Focused == PaneKind.WorkingMessage;
        var tree = working.Tree;
        var boxes = new List<FrameBox>
        {
            new(rects.Unstaged, isUnstagedFocused, WorkingTreePaneRenderer.ListTitle(tree, WorkingTreeSection.Unstaged)),
            new(rects.Staged, isStagedFocused, WorkingTreePaneRenderer.ListTitle(tree, WorkingTreeSection.Staged)),
            new(rects.Diff, WorkingPanes.IsDiff(working.Focused), string.Empty),
            new(rects.Message, isMessageFocused, working.Draft?.Title ?? WorkingTreePaneRenderer.MessageTitle),
        };
        var grid = FrameGrid.Build(width, frameHeight, boxes, glyphs);
        var padding = PanePadding.ColumnsFor(width);
        var overlays = new List<PaneLines>();
        AddWorkingList(
            overlays, tree, WorkingTreeSection.Unstaged, rects.Unstaged, working.UnstagedTop, isUnstagedFocused, padding, glyphs);
        AddWorkingList(
            overlays, tree, WorkingTreeSection.Staged, rects.Staged, working.StagedTop, isStagedFocused, padding, glyphs);
        if (!rects.Diff.IsEmpty)
        {
            var diffRows = WorkingTreePaneRenderer.DiffLines(working.Diff, rects.Diff, padding, glyphs);
            overlays.Add(new PaneLines(rects.Diff.X, rects.Diff.Y, diffRows, SegmentSelection.Focused));
            var isRepeating = model.RepeatPane is PaneKind.WorkingUnstagedDiff or PaneKind.WorkingStagedDiff;
            var shownDiff = isRepeating ? WithRepeatMarker(working.Diff) : working.Diff;
            var titleLine = DiffPaneRenderer.RenderWorkingTitle(
                WorkingTreePaneRenderer.DiffTitle(tree, shownDiff),
                WorkingPanes.IsDiff(working.Focused),
                WorkingTreePaneRenderer.StagingButtons(tree),
                rects.Diff.Width,
                glyphs,
                model.Keys);
            overlays.Add(new PaneLines(rects.Diff.X, rects.Diff.Y - 1, [titleLine], SegmentSelection.None));
        }

        if (!rects.Message.IsEmpty)
        {
            var editor = MessageBoxRenderer.EditorLines(working.Draft, rects.MessageEditor, padding, working.IsEditing, glyphs, working.IsCommitting);
            AddPlaceholder(overlays, rects.MessageEditor, editor);
            AddPlaceholder(
                overlays,
                rects.MessageOptions,
                [
                    MessageBoxRenderer.OptionsLine(
                        working.Draft,
                        rects.MessageOptions.Width,
                        padding,
                        glyphs,
                        model.Keys,
                        working.IsCommitting),
                ]);
        }

        for (var row = ScreenLayout.FrameTop; row < frameHeight - 1; row++)
        {
            lines.Add(BuildRow(grid, row, width, overlays));
        }

        if (bannerRows > 0)
        {
            lines.Add(BannerRenderer.RowLine(model, width, glyphs));
        }

        if (height > ScreenLayout.TabRow + 1)
        {
            lines.Add(ChromeBuilder.Status(BannerRenderer.ForStatusBar(model, height), width, glyphs));
        }

        return lines;
    }

    private static void AddWorkingList(
        List<PaneLines> overlays,
        WorkingTreeState? tree,
        WorkingTreeSection section,
        PaneRect rect,
        int top,
        bool isFocused,
        int padding,
        GraphGlyphSet glyphs)
    {
        if (!rect.IsEmpty)
        {
            var cursor = tree?.Selection is { } selection && selection.Section == section ? selection.Index : -1;
            var shownTop = ListViewport.EdgeTopFor(cursor, top, rect.Height);
            var rows = WorkingTreePaneRenderer.ListLines(tree, section, rect, shownTop, true, padding, glyphs);
            overlays.Add(new PaneLines(rect.X, rect.Y, rows, isFocused ? SegmentSelection.Focused : SegmentSelection.Dim));
        }
    }

    private static void AddPlaceholder(List<PaneLines> overlays, PaneRect rect, IReadOnlyList<StyledLine> rows)
    {
        if (!rect.IsEmpty)
        {
            overlays.Add(new PaneLines(rect.X, rect.Y, rows, SegmentSelection.None));
        }
    }

    private static void AddPanes(
        List<PaneLines> overlays,
        CommitGraph graph,
        int selectedItem,
        int topItem,
        GraphGlyphSet glyphs,
        DetailPaneModel? detail,
        SidebarModel? sidebar,
        SearchQuery? highlight,
        DiffPaneModel? diff,
        PaneRects rects,
        int paddingColumns,
        bool showsCutMarker,
        IReadOnlySet<string>? upstreamGoneBranches,
        IReadOnlySet<string>? remoteNamedBranches,
        GraphLeadingRows? leading)
    {
        var showDetail = detail is not null && !rects.Detail.IsEmpty;
        var showDiff = diff is not null && !rects.Diff.IsEmpty;
        if (!rects.Graph.IsEmpty)
        {
            var graphHeight = rects.Graph.Height;
            var textWidth = PanePadding.GraphTextWidth(rects.Graph.Width, paddingColumns);
            var options = new GraphRowOptions(
                textWidth,
                GraphRowOptions.ChooseLaneColumns(graph.MaximumLaneCount, textWidth),
                glyphs,
                highlight,
                upstreamGoneBranches,
                RemoteNamedBranches: remoteNamedBranches);
            var graphLines = new List<StyledLine>(graphHeight);
            for (var offset = 0; offset < graphHeight; offset++)
            {
                var item = topItem + offset;
                var rows = leading ?? GraphLeadingRows.None;
                var commitIndex = item - rows.Count;
                var isSelected = item == selectedItem;
                var graphRow = rows.KindAt(item) switch
                {
                    LeadingRowKind.Conflicts => GraphRowRenderer.RenderConflicts(
                        rows,
                        isSelected ? "Enter" : string.Empty,
                        options,
                        isSelected),
                    LeadingRowKind.Uncommitted =>
                        GraphRowRenderer.RenderUncommitted(rows.Uncommitted!, options, isSelected),
                    _ => GraphRowAt(graph, commitIndex, options, isSelected, showsCutMarker),
                };
                graphLines.Add(PanePadding.WrapGraph(graphRow, paddingColumns));
            }

            overlays.Add(new PaneLines(rects.Graph.X, rects.Graph.Y, graphLines, SegmentSelection.Focused));
        }

        if (sidebar is not null && !rects.Sidebar.IsEmpty)
        {
            var sidebarLines = SidebarPane.Compose(
                sidebar,
                PanePadding.TextWidth(rects.Sidebar.Width),
                rects.Sidebar.Height + rects.SidebarFilter.Height,
                glyphs,
                RowMenuMarker.ReservedColumns(rects.Sidebar.Width, PanePadding.Columns));
            var markedLines = sidebarLines.Select((line, offset) => RowMenuMarker.Apply(
                PanePadding.Wrap(line),
                rects.Sidebar.Width,
                sidebar.TopRow + offset == sidebar.Cursor && sidebar.Cursor < sidebar.Rows.Length));
            var sidebarSelection = sidebar.IsFocused ? SegmentSelection.Focused : SegmentSelection.Dim;
            overlays.Add(new PaneLines(rects.Sidebar.X, rects.Sidebar.Y, [.. markedLines], sidebarSelection));
        }

        if (showDetail)
        {
            overlays.Add(new PaneLines(rects.DetailTitle.X, rects.DetailTitle.Y, DetailPaneRenderer.RenderPane(detail!, rects.DetailTitle.Width, rects.Detail.Height, glyphs, paddingColumns), SegmentSelection.Focused));
        }

        if (showDiff)
        {
            overlays.Add(new PaneLines(rects.DiffTitle.X, rects.DiffTitle.Y, DiffPaneRenderer.RenderPane(diff!, rects.DiffTitle.Width, rects.Diff.Height, glyphs, paddingColumns), SegmentSelection.Focused));
        }
    }

    private static DiffPaneModel? WithRepeatMarker(DiffPaneModel? diff) =>
        diff is null ? null : diff with { IsRepeating = true };

    // The picker takes the place of the panes: one box between the edges.
    private static PaneRects PickerRects(int width, int height)
    {
        var none = new PaneRect(0, 0, 0, 0);
        return new PaneRects(none, none, none, new PaneRect(1, ScreenLayout.GraphTop, ScreenLayout.InnerWidth(width), ScreenLayout.GraphHeight(height)), none, none, none, none, none);
    }

    private static PaneRects RectsFor(
        bool isPicker,
        int width,
        int height,
        PaneArrangement layout,
        DiffPaneModel? diff)
    {
        if (isPicker)
        {
            return PickerRects(width, height);
        }

        return PaneLayout.Compute(
            width,
            height,
            layout.IsDiffOpen && diff is not null,
            layout.Zoomed,
            layout.Sizes,
            layout.ZoomBoth);
    }

    private static StyledLine GraphRowAt(
        CommitGraph graph,
        int commitIndex,
        GraphRowOptions options,
        bool isSelected,
        bool showsCutMarker)
    {
        if (commitIndex >= 0 && commitIndex < graph.Count)
        {
            return GraphRowRenderer.Render(graph, commitIndex, options, isSelected);
        }

        if (showsCutMarker && commitIndex == graph.Count)
        {
            return GraphRowRenderer.RenderCutMarker(options, isSelected);
        }

        return GraphRowRenderer.RenderEmpty(options, isSelected && graph.Count > 0);
    }

    private static PaneKind FocusedPane(SidebarModel? sidebar, DetailPaneModel? detail, DiffPaneModel? diff)
    {
        if (sidebar is { IsFocused: true })
        {
            return PaneKind.Sidebar;
        }

        if (detail is { IsFocused: true })
        {
            return PaneKind.Detail;
        }

        return diff is { IsFocused: true } ? PaneKind.Diff : PaneKind.Graph;
    }

    // One screen row: the frame's cells with the panes' lines laid over them where they sit.
    private static StyledLine BuildRow(FrameGrid grid, int row, int width, List<PaneLines> overlays)
    {
        var segments = new List<StyledSegment>();
        var column = 0;
        foreach (var overlay in overlays.Where(overlay => row >= overlay.Top && row < overlay.Top + overlay.Lines.Count).OrderBy(overlay => overlay.Left))
        {
            if (overlay.Left > column)
            {
                segments.AddRange(grid.Row(row, column, overlay.Left - column).Segments);
            }

            var line = grid.ResolveRules(overlay.Lines[row - overlay.Top], row, overlay.Left);
            var selection = line.IsSelected ? overlay.Selection : SegmentSelection.None;
            segments.AddRange(line.Segments.Select(segment => segment with { Selection = selection }));
            column = overlay.Left + line.Segments.Sum(segment => TextWidth.Of(segment.Text));
        }

        if (column < width)
        {
            segments.AddRange(grid.Row(row, column, width - column).Segments);
        }

        return new StyledLine(segments);
    }
}
