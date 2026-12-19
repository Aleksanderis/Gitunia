using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Graph;

/// <summary>
/// What an action does while the graph cursor is on the <c>Uncommitted changes</c> row (#1557): the row is a doorway to
/// the Changes view and holds no commit.
/// </summary>
public static class UncommittedRow
{
    /// <summary>The title of the row.</summary>
    public const string Title = "Uncommitted changes";

    /// <summary>The status message of an action that needs a commit.</summary>
    public const string Refusal = $"{Title} is not a commit: select a commit first";

    // Without this an action would run with no commit and could fall back to HEAD.
    private static readonly HashSet<ActionId> CommitActions =
    [
        ActionIds.BranchCreate,
        ActionIds.BranchCreateOnly,
        ActionIds.BranchSwitch,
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
        ActionIds.ToolCommitEditor,
        ActionIds.VisualToggle,
    ];

    /// <summary><c>Enter</c>, a double-click and the row menu key open the Changes view.</summary>
    /// <param name="action">The action.</param>
    public static bool Opens(ActionId action) =>
        action == ActionIds.GraphOpenDetails || action == ActionIds.MenuOpenForRow;

    /// <summary>The action needs a commit and is refused.</summary>
    /// <param name="action">The action.</param>
    public static bool Refuses(ActionId action) => CommitActions.Contains(action);
}
