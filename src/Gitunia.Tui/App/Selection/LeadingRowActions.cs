using Gitunia.App;
using Gitunia.App.Status;
using Gitunia.Core.Graph;
using Gitunia.Core.Input;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Overlays;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Tui.Input;
using Gitunia.Tui.Views;
using Gitunia.Tui.Views.Lists;

namespace Gitunia.Tui.App.Selection;

/// <summary>
/// The actions of the graph's rows above the commits (#1557, #1592): opening one shows its view (the conflict editor,
/// the Changes view) and an action that needs a commit is refused, before any other handler reads a selection that
/// holds none.
/// </summary>
/// <param name="host">Holds the active tab and takes the command.</param>
/// <param name="lists">The graph list and its cursor.</param>
/// <param name="statuses">Shows the refusal.</param>
public sealed class LeadingRowActions(Dispatcher host, IPaneLists lists, StatusReporter statuses) : IActionHandler
{
    /// <inheritdoc />
    public bool TryExecute(ActionId action, int? count)
    {
        if (host.Workspace.ActiveTab is not { View: { Mode: TabViewMode.History, FocusedPane: PaneKind.Graph } } tab
            || RowUnderCursor() is not { } row)
        {
            return false;
        }

        if (LeadingRow.Opens(action))
        {
            Open(tab, row.Source, row.Kind);

            return true;
        }

        // An open range that reached the row still has to end.
        var endsRange = action == ActionIds.VisualToggle && host.State.Shell.Visual is not null;
        if (endsRange || !LeadingRow.Refuses(action))
        {
            return false;
        }

        statuses.Warning(LeadingRow.Refusal(row.Kind));

        return true;
    }

    private void Open(RepositoryState tab, GraphListSource source, LeadingRowKind kind)
    {
        if (kind == LeadingRowKind.Uncommitted)
        {
            host.Dispatch(new TabCommand(tab.Id, new OpenWorkingTreeCommand()));

            return;
        }

        var target = source.Leading.EditorOpens ? ActionIds.ConflictOpen : ActionIds.ToolMergetool;
        host.Dispatch(new ActionInvoked(target, null, new InputFocus(OverlayKind.None, false)));
    }

    private LeadingRowUnderCursor? RowUnderCursor()
    {
        var graph = lists.ListOf(PaneKind.Graph);
        if (graph is { SelectedItem: { } item, Source: GraphListSource source }
            && source.LeadingRowAt(item) is { } kind)
        {
            return new LeadingRowUnderCursor(source, kind);
        }

        return null;
    }
}
