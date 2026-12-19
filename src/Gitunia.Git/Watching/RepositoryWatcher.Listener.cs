using Gitunia.Platform.Watching;

namespace Gitunia.Git.Watching;

public sealed partial class RepositoryWatcher
{
    /// <summary>
    /// What the watched directories report to: one for the recursive working tree root, one for the rest.
    /// </summary>
    private sealed class Listener(RepositoryWatcher owner, bool isWorkingTreeRoot) : IDirectoryWatchListener
    {
        public void OnChanged(string fullPath, bool isCreation) =>
            owner.HandleEvent(fullPath, isCreation, isWorkingTreeRoot);

        public void OnError(Exception exception) => owner.OnWatcherError(exception, isWorkingTreeRoot);
    }
}
