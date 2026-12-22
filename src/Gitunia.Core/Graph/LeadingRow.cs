using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Text;

namespace Gitunia.Core.Graph;

/// <summary>
/// The texts of the rows above the commits and what an action does while the graph cursor is on one (#1557, #1592):
/// a row is a doorway to a view and holds no commit.
/// </summary>
public static class LeadingRow
{
    /// <summary>The title of the <c>Uncommitted changes</c> row.</summary>
    public const string UncommittedTitle = "Uncommitted changes";

    /// <summary>The title of the conflicts row.</summary>
    /// <param name="files">How many files are conflicted.</param>
    public static string ConflictsTitle(int files) => $"Conflicts in {CountText.Plural(files, "file")}";

    /// <summary>The status message of an action that needs a commit.</summary>
    /// <param name="kind">The row the cursor is on.</param>
    public static string Refusal(LeadingRowKind kind)
    {
        var name = kind == LeadingRowKind.Conflicts ? "The conflicts row" : UncommittedTitle;

        return $"{name} is not a commit: select a commit first";
    }

    // Without this an action would run with no commit and could fall back to HEAD.
    private static readonly HashSet<ActionId> CommitActions =
    [
        ActionIds.BranchCreate,
        ActionIds.BranchCreateOnly,
        ActionIds.BranchSwitch,
        ActionIds.BranchCopyName,
        ActionIds.BranchRename,
        ActionIds.BranchDelete,
        ActionIds.BranchSetUpstream,
        ActionIds.BranchUnsetUpstream,
        ActionIds.BranchFastForward,
        ActionIds.RemoteDeleteBranch,
        ActionIds.TagCreate,
        ActionIds.TagDelete,
        ActionIds.TagPush,
        ActionIds.TagDeleteRemote,
        ActionIds.ResetBranch,
        ActionIds.RebaseOnto,
        ActionIds.RebaseInteractive,
        ActionIds.RebaseInteractiveRoot,
        ActionIds.RebaseFixup,
        ActionIds.RebaseReword,
        ActionIds.RebaseDrop,
        ActionIds.MergeBranch,
        ActionIds.MergeBranchNoFastForward,
        ActionIds.MergeBranchSquash,
        ActionIds.PickCherry,
        ActionIds.PickRevert,
        ActionIds.WorktreeAdd,
        ActionIds.GraphCopyHash,
        ActionIds.GraphCompare,
        ActionIds.ToolDifftool,
        ActionIds.VisualToggle,
    ];

    /// <summary><c>Enter</c>, a double-click and the row menu key open the row's view.</summary>
    /// <param name="action">The action.</param>
    public static bool Opens(ActionId action) =>
        action == ActionIds.GraphOpenDetails || action == ActionIds.MenuOpenForRow;

    /// <summary>The action needs a commit and is refused.</summary>
    /// <param name="action">The action.</param>
    public static bool Refuses(ActionId action) => CommitActions.Contains(action);
}
