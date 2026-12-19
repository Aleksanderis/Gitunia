using Gitunia.App;
using Gitunia.App.Status;
using Gitunia.Core.Graph;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Tui.Input;
using Gitunia.Tui.Views;
using Gitunia.Tui.Views.Lists;

namespace Gitunia.Tui.App.Selection;

/// <summary>
/// The actions of the graph's <c>Uncommitted changes</c> row (#1557): opening it shows the Changes view and an action
/// that needs a commit is refused, before any other handler reads a selection that holds none.
/// </summary>
/// <param name="host">Holds the active tab and takes the command.</param>
/// <param name="lists">The graph list and its cursor.</param>
/// <param name="statuses">Shows the refusal.</param>
public sealed class UncommittedRowActions(Dispatcher host, IPaneLists lists, StatusReporter statuses) : IActionHandler
{
    /// <inheritdoc />
    public bool TryExecute(ActionId action, int? count)
    {
        if (host.Workspace.ActiveTab is not { View: { Mode: TabViewMode.History, FocusedPane: PaneKind.Graph } } tab
            || !IsOnRow())
        {
            return false;
        }

        if (UncommittedRow.Opens(action))
        {
            host.Dispatch(new TabCommand(tab.Id, new OpenWorkingTreeCommand()));

            return true;
        }

        // An open range that reached the row still has to end.
        var endsRange = action == ActionIds.VisualToggle && host.State.Shell.Visual is not null;
        if (endsRange || !UncommittedRow.Refuses(action))
        {
            return false;
        }

        statuses.Warning(UncommittedRow.Refusal);

        return true;
    }

    private bool IsOnRow()
    {
        var graph = lists.ListOf(PaneKind.Graph);

        return graph is { SelectedItem: { } item, Source: GraphListSource source } && source.IsUncommittedRow(item);
    }
}
