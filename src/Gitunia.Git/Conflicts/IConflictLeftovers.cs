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
    /// A squash merge is not committed yet and its newest commit has the incoming side of every one of the paths.
    /// </summary>
    Task<bool> IsHeldBySquashAsync(
        RepositoryLocation location,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken);

    /// <summary>What <see cref="RestoreOursAsync"/> would leave of a conflicted file.</summary>
    Task<ConflictOurs> ReadOursAsync(RepositoryLocation location, string path, CancellationToken cancellationToken);

    /// <summary>
    /// Drops the incoming side of one conflicted file: index and working tree get our side back (the committed version,
    /// or what was staged before; no file when our side has none). False, and nothing changes, when the file is not
    /// conflicted any more.
    /// </summary>
    Task<bool> RestoreOursAsync(RepositoryLocation location, string path, CancellationToken cancellationToken);

    /// <summary>
    /// Resolves a conflicted file that a side does not have. Keeping stages the file as it is in the working tree, or
    /// the one version there is when it is missing there; deleting removes it from the working tree and the index.
    /// False, and nothing changes, when the file is not such a conflict any more.
    /// </summary>
    Task<bool> SettleAsync(
        RepositoryLocation location,
        string path,
        bool keepsFile,
        CancellationToken cancellationToken);
}
