using Gitunia.Core.Editing;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Shell;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Core.Workspaces.Repositories;

namespace Gitunia.Core.Commits;

/// <summary>What must hold after every command, whoever caused it: Insert mode ends when the box that owned it lost the
/// focus (a click, <c>Tab</c> or a tab switch), and the output of a commit that failed in the background opens once its
/// tab is shown.</summary>
public static class CommitSettle
{
    /// <summary>Applies both rules to the state after a command.</summary>
    /// <param name="state">The state after a command.</param>
    public static AppState Settle(AppState state)
    {
        var active = state.Workspace.ActiveTab;
        var current = state;
        foreach (var tab in state.Workspace.Tabs)
        {
            if (tab.Commit.IsInserting)
            {
                current = LeaveInsert(current, tab, active);
            }
            else if (tab.Commit.Draft is { Editor.Visual: not TextVisual.None })
            {
                current = LeaveSelection(current, tab, active);
            }
        }

        if (active is { Commit.PendingFailure: { } lines })
        {
            current = ShowPending(current, active, lines);
        }

        return current;
    }

    /// <summary>True when a tab whose message box owned Insert mode is gone from the workspace after a change, so the
    /// mode it held has no owner.</summary>
    /// <param name="before">The workspace before.</param>
    /// <param name="after">The workspace after.</param>
    public static bool OwnerClosed(Workspace before, Workspace after) =>
        before.Tabs.Any(tab => tab.Commit.IsInserting && after.FindTab(tab.Id) is null);

    // The box owned Insert mode: it keeps it only while it is focused in the active tab and the mode is still Insert.
    private static AppState LeaveInsert(AppState state, RepositoryState tab, RepositoryState? active)
    {
        var current = state.Workspace.FindTab(tab.Id) ?? tab;
        var isInBox = active is { View: { Mode: TabViewMode.WorkingTree, FocusedPane: PaneKind.WorkingMessage } }
            && active.Id == tab.Id;
        if (isInBox && state.Shell.Mode == KeyMode.Insert)
        {
            return state;
        }

        var draft = current.Commit.Draft?.Clone();
        draft?.Editor.DropUndoPointIfUnchanged();
        var left = current with { Commit = current.Commit with { Draft = draft, IsInserting = false } };
        var shell = state.Shell;
        if (!isInBox && shell.Mode == KeyMode.Insert)
        {
            shell = shell.WithMode(KeyMode.Normal);
        }

        return new AppState(Replace(state.Workspace, left), shell);
    }

    // A Normal mode selection lasts while its box keeps the focus and the mode.
    private static AppState LeaveSelection(AppState state, RepositoryState tab, RepositoryState? active)
    {
        var isInBox = active is { View: { Mode: TabViewMode.WorkingTree, FocusedPane: PaneKind.WorkingMessage } }
            && active.Id == tab.Id;
        if (isInBox && state.Shell.Mode == KeyMode.Visual)
        {
            return state;
        }

        var current = state.Workspace.FindTab(tab.Id) ?? tab;
        var draft = current.Commit.Draft!.Clone();
        draft.Editor.EndVisual();
        var left = current with { Commit = current.Commit with { Draft = draft } };
        var shell = state.Shell;
        if (!isInBox && shell.Mode == KeyMode.Visual && shell.Visual is null)
        {
            shell = shell.WithMode(KeyMode.Normal);
        }

        return new AppState(Replace(state.Workspace, left), shell);
    }

    private static AppState ShowPending(AppState state, RepositoryState active, IReadOnlyList<string> lines)
    {
        var cleared = active with { Commit = active.Commit with { PendingFailure = null } };
        var shown = ShellReducer.Reduce(
            state.Shell,
            new OutputShownCommand(CommitFailureReport.Title, CommitFailureReport.Heading, lines));

        return new AppState(Replace(state.Workspace, cleared), shown.State);
    }

    private static Workspace Replace(Workspace workspace, RepositoryState tab)
    {
        var tabs = workspace.Tabs;
        for (var index = 0; index < tabs.Length; index++)
        {
            if (tabs[index].Id == tab.Id)
            {
                return workspace with { Tabs = tabs.SetItem(index, tab) };
            }
        }

        return workspace;
    }
}
