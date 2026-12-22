using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Conflicts.Models;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Conflicts;

/// <summary>The way from conflicts that are left in the working tree to the resolver, for one tab.</summary>
public abstract record ConflictOfferCommand : AppCommand
{
    private protected ConflictOfferCommand(TabId tabId) => TabId = tabId;

    /// <summary>The tab.</summary>
    public TabId TabId { get; }
}

/// <summary>An action ended and left conflicted files with no operation in progress.</summary>
/// <param name="TabId">The tab.</param>
/// <param name="Count">The conflicted files that are local changes; 0 opens nothing.</param>
/// <param name="IsStashKept">A stash still holds the changes.</param>
public sealed record ConflictsLeft(TabId TabId, int Count, bool IsStashKept) : ConflictOfferCommand(TabId);

/// <summary>The discard key on a conflicted file, after the stashes were read.</summary>
/// <param name="TabId">The tab.</param>
/// <param name="File">The conflicted file.</param>
/// <param name="Stash">The stash that holds the changes to it, null when none does.</param>
/// <param name="Ours">What discarding leaves of the file.</param>
/// <param name="EndsRange">The file was picked by a Visual range.</param>
/// <param name="IsSquash">A squash merge is pending: the merged commits still hold the incoming changes.</param>
public sealed record ConflictDiscardChecked(
    TabId TabId,
    StatusEntry File,
    StashHolder? Stash,
    ConflictOurs Ours,
    bool EndsRange = false,
    bool IsSquash = false) : ConflictOfferCommand(TabId);

/// <summary>An answer of one of the two conflict dialogs.</summary>
/// <param name="TabId">The tab.</param>
/// <param name="Choice">
/// <see cref="ConflictOfferReducer.Resolve"/> or <see cref="ConflictOfferReducer.Discard"/>.
/// </param>
/// <param name="File">The file of the discard dialog, null for the dialog after an action.</param>
/// <param name="Stash">The stash that holds the changes to the file, null when none does.</param>
/// <param name="EndsRange">The file was picked by a Visual range.</param>
public sealed record ConflictOfferAnswered(
    TabId TabId,
    string Choice,
    StatusEntry? File,
    StashHolder? Stash,
    bool EndsRange = false) : ConflictOfferCommand(TabId);
