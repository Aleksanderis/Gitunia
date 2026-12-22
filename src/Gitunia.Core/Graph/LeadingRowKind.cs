namespace Gitunia.Core.Graph;

/// <summary>A row of the history above the newest commit: it holds no commit and opens a view.</summary>
public enum LeadingRowKind
{
    /// <summary>The working tree has conflicted files; the row opens the conflict editor (#1592).</summary>
    Conflicts,

    /// <summary>The worktree has other changes; the row opens the Changes view (#1557).</summary>
    Uncommitted,
}
