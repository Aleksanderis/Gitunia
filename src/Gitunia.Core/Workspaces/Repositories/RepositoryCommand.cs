using Gitunia.Core.Graph;
using System.Collections.Immutable;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Git;
using Gitunia.Git.Refs.Models;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Workspaces.Repositories;

/// <summary>A change to one tab's <see cref="RepositoryState"/>.</summary>
public abstract record RepositoryCommand
{
    private protected RepositoryCommand()
    {
    }
}

/// <summary>Select a commit (null selects the newest).</summary>
/// <param name="Commit">The commit id.</param>
public sealed record SelectCommitCommand(ObjectId? Commit) : RepositoryCommand;

/// <summary>The graph cursor moved to a row above the commits; the selected commit is remembered.</summary>
/// <param name="Row">The row.</param>
public sealed record SelectLeadingRowCommand(LeadingRowKind Row) : RepositoryCommand;

/// <summary>Set the first visible graph row; negative values clamp to zero.</summary>
/// <param name="Offset">The row index.</param>
public sealed record ScrollToCommand(int Offset) : RepositoryCommand;

/// <summary>Set the graph filter text.</summary>
/// <param name="Text">The filter; empty clears it.</param>
public sealed record SetFilterCommand(string Text) : RepositoryCommand;

/// <summary>Set the pane sizes the user chose (null is automatic).</summary>
/// <param name="SidebarWidth">Columns of the sidebar.</param>
/// <param name="BottomHeight">Rows of the bottom strip.</param>
/// <param name="DetailWidth">Columns of the detail pane beside the diff.</param>
public sealed record SetPaneSizesCommand(int? SidebarWidth, int? BottomHeight, int? DetailWidth) : RepositoryCommand;

/// <summary>Sets the width of the Changes view file lists.</summary>
/// <param name="Width">Columns of the lists, null for automatic.</param>
public sealed record SetWorkingListWidthCommand(int? Width) : RepositoryCommand;

/// <summary>Move focus to a pane.</summary>
/// <param name="Pane">The pane.</param>
public sealed record FocusPaneCommand(PaneKind Pane) : RepositoryCommand;

/// <summary>HEAD was (re)loaded.</summary>
/// <param name="Head">The new HEAD state.</param>
public sealed record HeadLoadedCommand(HeadState Head) : RepositoryCommand;

/// <summary>Refs were (re)loaded.</summary>
/// <param name="Refs">The new refs.</param>
public sealed record RefsLoadedCommand(ImmutableArray<GitRef> Refs) : RepositoryCommand;

/// <summary>The repository directory vanished or came back.</summary>
/// <param name="IsMissing">Whether it is missing.</param>
/// <param name="CheckedPath">
/// The command path a slow existence check asked about, or null for an unconditional change. A mark carrying a path
/// is dropped when the tab has moved to another path or has loaded successfully since the check started.
/// </param>
public sealed record SetMissingCommand(bool IsMissing, string? CheckedPath = null) : RepositoryCommand;

/// <summary>The working tree status was (re)loaded.</summary>
/// <param name="Summary">What the tab bar shows.</param>
public sealed record StatusLoadedCommand(RepositoryStatusSummary Summary) : RepositoryCommand;

/// <summary>
/// The full working tree status was (re)loaded: replaces the tab's snapshot, updates the tab bar summary and keeps the selection.
/// A snapshot with the same content changes nothing, so a refresh that finds nothing new never repaints or loops.
/// </summary>
/// <param name="Snapshot">The status read.</param>
public sealed record WorkingTreeLoadedCommand(StatusSnapshot Snapshot) : RepositoryCommand;

/// <summary>Show the Changes view of the tab and focus its first non-empty list (Unstaged, else Staged).</summary>
public sealed record OpenWorkingTreeCommand : RepositoryCommand;

/// <summary>Go back from the Changes view to the history view (the graph keeps its selection).</summary>
public sealed record LeaveWorkingTreeCommand : RepositoryCommand;

/// <summary>Select a row (a file, or a folder in the tree style) in the Changes view.</summary>
/// <param name="Section">The list.</param>
/// <param name="Index">Row index; clamped to the list, ignored when the list is empty.</param>
public sealed record SelectWorkingTreeFileCommand(WorkingTreeSection Section, int Index) : RepositoryCommand;

/// <summary>Close or open a folder of a Changes view list in the tree style.</summary>
/// <param name="Section">The list.</param>
/// <param name="Folder">The folder path from the repository root.</param>
/// <param name="Collapse">True to close, false to open, null to flip it.</param>
public sealed record ToggleWorkingFolderCommand(WorkingTreeSection Section, string Folder, bool? Collapse = null)
    : RepositoryCommand;

/// <summary>The status of the tab's other worktrees was (re)read, for the sidebar overview.</summary>
/// <param name="Statuses">The status by worktree path; replaces the previous set.</param>
public sealed record WorktreeStatusesLoadedCommand(ImmutableDictionary<string, WorktreeStatus> Statuses)
    : RepositoryCommand;
