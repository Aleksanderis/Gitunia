using Gitunia.Core.Integration;
using Gitunia.Core.Operations;
using Gitunia.Core.Running;
using Gitunia.Core.Sync;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Merge;

namespace Gitunia.Core.Conflicts;

/// <summary>
/// Notices actions that may leave conflicts behind: an operation that starts on a tab without conflicts marks it, and
/// its result asks for a fresh look at the working tree.
/// </summary>
public static class ConflictOfferWatch
{
    /// <summary>Marks and unmarks the tabs after <paramref name="command"/> was reduced to
    /// <paramref name="update"/>.</summary>
    public static AppUpdate Apply(AppCommand command, AppUpdate update)
    {
        var state = update.State;
        foreach (var effect in update.Effects)
        {
            if (effect is OperationEffect operation && MayConflict(operation))
            {
                return new AppUpdate(Mark(state, operation.TabId, operation.Kind), update.Effects);
            }
        }

        // Only the marked action's own result: another one may end while a pull or a rebase runs.
        if (command is not IOperationResult result
            || state.Workspace.FindTab(result.TabId) is not { } tab
            || tab.MayLeaveConflicts != result.Kind)
        {
            return update;
        }

        return new AppUpdate(
            Mark(state, result.TabId, null),
            [.. update.Effects, new CheckConflictsLeftEffect(result.TabId)]);
    }

    // Of the sync effects only a pull writes the working tree. A squash merge conflicts with the merged commits, not
    // with local changes, and its own report says what to do.
    private static bool MayConflict(OperationEffect operation) =>
        operation is not MergeBranchEffect { Mode: MergeMode.Squash }
        && (operation is PullEffect
            || operation.Kind is RunningOperationKind.Integration
                or RunningOperationKind.Rebase
                or RunningOperationKind.Stash);

    private static AppState Mark(AppState state, TabId tabId, RunningOperationKind? kind)
    {
        var tabs = state.Workspace.Tabs;
        for (var index = 0; index < tabs.Length; index++)
        {
            var tab = tabs[index];
            if (tab.Id != tabId)
            {
                continue;
            }

            // Conflicts that were there before the action are not its doing.
            var marked = OperationBannerBuilder.HasConflicts(tab.WorkingTree) ? null : kind;
            if (tab.MayLeaveConflicts == marked)
            {
                return state;
            }

            var changed = tabs.SetItem(index, tab with { MayLeaveConflicts = marked });

            return state with { Workspace = state.Workspace with { Tabs = changed } };
        }

        return state;
    }
}
