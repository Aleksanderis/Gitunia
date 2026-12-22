using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Overlays;
using Gitunia.App;
using Gitunia.Tui.App.Selection;
using Gitunia.Tui.Rendering.Details;
using Gitunia.Tui.Rendering.Overlays;
using Gitunia.Tui.Views;
using Gitunia.Tui.Views.Lists;

namespace Gitunia.Tui.App.Overlays;

/// <summary>The actions menu of the row under the cursor of the graph or the sidebar, hanging at that row.</summary>
/// <param name="panes">The lists, which know where their cursor is on screen.</param>
/// <param name="geometry">The rows the panes are laid out in.</param>
/// <param name="anchors">Where the view dropdowns hang.</param>
/// <param name="graph">The commit selected in the graph.</param>
/// <param name="rows">The sidebar row under the cursor.</param>
/// <param name="host">The state, for the blame view's switches its dropdown lists.</param>
public sealed class RowMenuTargets(
    PaneViews panes,
    PaneGeometry geometry,
    MenuAnchors anchors,
    GraphSelection graph,
    RowSelection rows,
    Dispatcher host)
    : IRowMenuTargets
{
    /// <inheritdoc />
    public RowMenuTarget? TargetOf(string view, ActionId action)
    {
        if (action == ActionIds.MenuOpenForRow && IsFileListView(view))
        {
            return FileTarget(view);
        }

        if (view == DefaultKeymap.ConflictSideView || view == DefaultKeymap.ConflictResultView)
        {
            // By the hint that opens it, at the foot of the screen.
            return new RowMenuTarget(
                RowActions.ConflictEditorActions,
                new MenuAnchor(geometry.ScreenWidth, geometry.ScreenHeight - 1),
                RowActions.ConflictEditorTitle,
                ListsEveryLevel: true);
        }

        if (view == DefaultKeymap.BlameView)
        {
            return BlameTarget();
        }

        if (view == DefaultKeymap.DiffView)
        {
            return DiffTarget();
        }

        if (view == DefaultKeymap.WorkingUnstagedDiffView || view == DefaultKeymap.WorkingStagedDiffView)
        {
            return new RowMenuTarget(
                RowActions.ViewOptions,
                anchors.ViewMenuAnchor(isWorking: true),
                RowActions.ViewOptionsTitle);
        }

        if (view == DefaultKeymap.DetailChangesView
            || view == DefaultKeymap.WorkingUnstagedView
            || view == DefaultKeymap.WorkingStagedView)
        {
            return new RowMenuTarget(
                RowActions.PathStyleOptions,
                anchors.ListViewMenuAnchor(view),
                RowActions.ListViewOptionsTitle);
        }

        if (view == DefaultKeymap.DetailFilesView)
        {
            return new RowMenuTarget(
                RowActions.FilesTabViewOptions,
                anchors.ListViewMenuAnchor(view),
                RowActions.ListViewOptionsTitle);
        }

        if (view == DefaultKeymap.SidebarView)
        {
            return SidebarTarget();
        }

        if (view == DefaultKeymap.GraphView && graph.GraphCommitHash() is not null)
        {
            return new RowMenuTarget(
                RowActions.OfGraphRowFor(
                    DetailLayout.PaneHeight(geometry.FrameHeight) > 0,
                    graph.IsSelectedCommitRoot()),
                AnchorOf(panes.Graph));
        }

        return null;
    }

    private static bool IsFileListView(string view) =>
        view is DefaultKeymap.DetailChangesView
            or DefaultKeymap.DetailFilesView
            or DefaultKeymap.WorkingUnstagedView
            or DefaultKeymap.WorkingStagedView;

    // Hangs at the selected file row; a folder row or an empty list has no menu.
    private RowMenuTarget? FileTarget(string view)
    {
        var list = view switch
        {
            DefaultKeymap.WorkingUnstagedView => panes.WorkingUnstaged,
            DefaultKeymap.WorkingStagedView => panes.WorkingStaged,
            _ => panes.Detail,
        };
        if (list.Source is not IRowMenuSource menus
            || list.SelectedItem is not { } selected
            || !menus.HasRowMenu(selected))
        {
            return null;
        }

        return new RowMenuTarget(RowActions.OfFileRow, AnchorOf(list), RowActions.FileRowTitle);
    }

    private static MenuAnchor AnchorOf(PaneListView list)
    {
        var lastRow = Math.Max(0, list.Viewport.Height - 1);
        var visibleRow = Math.Clamp((list.SelectedItem ?? 0) - list.Viewport.Y, 0, lastRow);

        return new MenuAnchor(list.Frame.X, list.Frame.Y + visibleRow);
    }

    private RowMenuTarget? DiffTarget()
    {
        if (panes.Diff.Source is DiffListSource { Document.IsFileContent: true })
        {
            return null;
        }

        return new RowMenuTarget(
            RowActions.ViewOptions,
            anchors.ViewMenuAnchor(isWorking: false),
            RowActions.ViewOptionsTitle);
    }

    // Each switch says whether it is on: the dropdown is where the blame view's switches are read and flipped.
    private RowMenuTarget? BlameTarget()
    {
        if (host.State.Shell.Blame.View is not { } view)
        {
            return null;
        }

        var options = view.ActiveOptions;
        var labels = new Dictionary<ActionId, string>
        {
            [ActionIds.BlameIgnoreWhitespace] = Switch("Ignore whitespace", options.IgnoreWhitespace),
            [ActionIds.BlameDetectMoves] = Switch("Follow moved lines", options.DetectMoves),
            [ActionIds.BlameDetectCopies] = Switch("Follow copied lines", options.DetectCopies),
        };

        return new RowMenuTarget(
            RowActions.BlameViewOptions,
            new MenuAnchor((BlameFrameBuilder.ViewButton(host.State.Shell.Screen?.Width ?? 0)?.Start ?? 0) - 2, 0),
            RowActions.ViewOptionsTitle,
            labels);
    }

    private static string Switch(string label, bool isOn) => $"{label}: {(isOn ? "on" : "off")}";

    private RowMenuTarget? SidebarTarget()
    {
        if (rows.SelectedSidebarRow() is { IsFolder: false } row)
        {
            return new RowMenuTarget(RowActions.OfSidebarRow(row), AnchorOf(panes.Sidebar));
        }

        return null;
    }
}
