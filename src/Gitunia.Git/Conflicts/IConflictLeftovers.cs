using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;

namespace Gitunia.Git.Conflicts;

/// <summary>Conflicts that stay behind when no operation is in progress (a stash pop, an autostash).</summary>
public interface IConflictLeftovers
{
    /// <summary>Whether one of the newest stashes still holds the stashed side of every given conflict.</summary>
    Task<bool> IsStashKeptAsync(
        RepositoryLocation location,
        IReadOnlyList<StatusEntry> conflicts,
        CancellationToken cancellationToken);

    /// <summary>Puts one conflicted file back as HEAD has it (removes it when HEAD has none); index included.</summary>
    Task RestoreCommittedAsync(RepositoryLocation location, string path, CancellationToken cancellationToken);
}
