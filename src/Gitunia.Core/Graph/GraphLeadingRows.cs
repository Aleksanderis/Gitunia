using Gitunia.Core.Conflicts;
using Gitunia.Core.Workspaces.Repositories;

namespace Gitunia.Core.Graph;

/// <summary>
/// The rows above the newest commit, top first: the conflicts row, then <c>Uncommitted changes</c>. Either may be
/// absent.
/// </summary>
/// <param name="Conflicted">Unmerged files; 0 for no conflicts row.</param>
/// <param name="CanResolve">At least one of them is resolved without the mergetool.</param>
/// <param name="Uncommitted">The other changes, null for no <c>Uncommitted changes</c> row.</param>
public sealed record GraphLeadingRows(int Conflicted, bool CanResolve, UncommittedChanges? Uncommitted)
{
    /// <summary>A clean working tree: no row.</summary>
    public static GraphLeadingRows None { get; } = new(0, false, null);

    /// <summary>How many rows there are.</summary>
    public int Count => (Conflicted > 0 ? 1 : 0) + (Uncommitted is null ? 0 : 1);

    /// <summary>The row at a list item, null for a commit.</summary>
    /// <param name="item">The list item.</param>
    public LeadingRowKind? KindAt(int item)
    {
        if (item < 0 || item >= Count)
        {
            return null;
        }

        return item == 0 && Conflicted > 0 ? LeadingRowKind.Conflicts : LeadingRowKind.Uncommitted;
    }

    /// <summary>The list item of a row, -1 when the row is not shown.</summary>
    /// <param name="kind">The row.</param>
    public int ItemOf(LeadingRowKind kind)
    {
        if (kind == LeadingRowKind.Conflicts)
        {
            return Conflicted > 0 ? 0 : -1;
        }

        return Uncommitted is null ? -1 : Count - 1;
    }

    /// <summary>The same rows are there, whatever they count.</summary>
    /// <param name="other">The rows to compare with.</param>
    public bool HasRowsOf(GraphLeadingRows other) =>
        Conflicted > 0 == other.Conflicted > 0 && Uncommitted is null == other.Uncommitted is null;

    /// <summary>The rows of a tab's worktree. The conflicts row does not depend on the setting.</summary>
    /// <param name="tab">The tab.</param>
    /// <param name="showsUncommitted">The setting of the <c>Uncommitted changes</c> row (#1574).</param>
    public static GraphLeadingRows Of(RepositoryState tab, bool showsUncommitted)
    {
        if (UncommittedChanges.Of(tab) is not { } changes)
        {
            return None;
        }

        var hasOthers = changes.Staged > 0 || changes.Unstaged > 0;
        var others = showsUncommitted && hasOthers ? changes : null;

        return new GraphLeadingRows(changes.Conflicted, ConflictEditorSupport.AnyCanResolve(tab.WorkingTree), others);
    }
}
