using Gitunia.Core.Running;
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
public sealed record CheckConflictDiscardEffect(TabId TabId, RepositoryLocation Location, StatusEntry File)
    : AppEffect;

/// <summary>Put one conflicted file back as the commit has it.</summary>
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
