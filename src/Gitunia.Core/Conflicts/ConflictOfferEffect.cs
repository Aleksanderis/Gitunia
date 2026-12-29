using Gitunia.Core.Running;
using Gitunia.Core.Staging;
using Gitunia.Core.Discard;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Conflicts.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Conflicts;

/// <summary>After an action: read the status again and report conflicts it left without an operation.</summary>
/// <param name="TabId">The tab.</param>
public sealed record CheckConflictsLeftEffect(TabId TabId) : AppEffect;

/// <summary>Before the discard dialog of a conflicted file: is it still in a stash?</summary>
/// <param name="TabId">The tab.</param>
/// <param name="Location">Where to look.</param>
/// <param name="File">The conflicted file.</param>
/// <param name="EndsRange">The file was picked by a Visual range, which ends once the discard starts.</param>
public sealed record CheckConflictDiscardEffect(
    TabId TabId,
    RepositoryLocation Location,
    StatusEntry File,
    bool EndsRange = false) : AppEffect;

/// <summary>Keep or delete a conflicted file that a side does not have, and stage that. Posts a staging result, after the
/// status was read again.</summary>
/// <param name="TabId">The tab.</param>
/// <param name="Location">Where the operation runs.</param>
/// <param name="File">The file the dialog named.</param>
/// <param name="KeepsFile">Keep it; false deletes it.</param>
public sealed record SettleConflictEffect(
    TabId TabId,
    RepositoryLocation Location,
    StatusEntry File,
    bool KeepsFile) : OperationEffect(TabId, RunningOperationKind.Staging)
{
    /// <inheritdoc />
    public override AppCommand FailedWith(string text) => new StagingFailed(TabId, text);
}

/// <summary>Drop the incoming side of one conflicted file.</summary>
/// <param name="TabId">The tab.</param>
/// <param name="Location">Where the operation runs.</param>
/// <param name="File">The file the dialog named.</param>
/// <param name="Stash">The stash the dialog named, null when none holds the changes.</param>
public sealed record DiscardConflictEffect(
    TabId TabId,
    RepositoryLocation Location,
    StatusEntry File,
    StashHolder? Stash) : OperationEffect(TabId, RunningOperationKind.Discard)
{
    /// <inheritdoc />
    public override AppCommand FailedWith(string text) => new DiscardFailed(TabId, text);
}
