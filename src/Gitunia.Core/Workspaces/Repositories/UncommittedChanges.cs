using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Workspaces.Repositories;

/// <summary>What the history's <c>Uncommitted changes</c> row counts (#1557). A file staged and changed again counts on both sides.</summary>
/// <param name="Staged">Files with a change in the index.</param>
/// <param name="Unstaged">Files with a change in the working tree, untracked ones included, conflicted ones not.</param>
/// <param name="Conflicted">Unmerged files.</param>
public sealed record UncommittedChanges(int Staged, int Unstaged, int Conflicted)
{
    /// <summary>The changes of the tab's worktree as the Changes view lists them; null when it is clean, missing or not read yet.</summary>
    /// <param name="tab">The tab.</param>
    public static UncommittedChanges? Of(RepositoryState tab)
    {
        // A clean summary is at least as fresh as the list, which only the shown tab keeps up to date.
        if (tab is not { IsMissing: false, WorkingTree: { } tree } || tab.Status is { IsDirty: false })
        {
            return null;
        }

        var conflicted = tree.Unstaged.Count(entry => entry.Kind == StatusEntryKind.Unmerged);
        var changes = new UncommittedChanges(tree.Staged.Count, tree.Unstaged.Count - conflicted, conflicted);

        return changes is { Staged: 0, Unstaged: 0, Conflicted: 0 } ? null : changes;
    }
}
