using Gitunia.Git.Conflicts.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;

namespace Gitunia.Git.Conflicts;

/// <summary>Conflicts that stay behind when no operation is in progress (a stash pop, an autostash).</summary>
public interface IConflictLeftovers
{
    /// <summary>The newest stash that holds the stashed side of every given conflict, null when none does.</summary>
    Task<StashHolder?> FindStashAsync(
        RepositoryLocation location,
        IReadOnlyList<StatusEntry> conflicts,
        CancellationToken cancellationToken);

    /// <summary>
    /// Puts one conflicted file back as HEAD has it (removes it when HEAD has none), index included. False, and
    /// nothing changes, when the file is not conflicted any more.
    /// </summary>
    Task<bool> RestoreCommittedAsync(RepositoryLocation location, string path, CancellationToken cancellationToken);
}
