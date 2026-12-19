using Gitunia.Platform.Watching.Models;

namespace Gitunia.Platform.Watching;

/// <summary>
/// Watches directories for changes. Dispose every watch first: disposing this frees what the watches share.
/// </summary>
public interface IDirectoryWatching : IDisposable
{
    /// <summary>
    /// Watches a directory until the returned object is disposed. Throws <see cref="IOException"/> and the like when
    /// the directory cannot be watched (gone, not readable, a system limit). Disposing the returned object never
    /// waits for a running listener, so it is safe under a lock the listener takes.
    /// </summary>
    IDisposable Watch(DirectoryWatchRequest request, IDirectoryWatchListener listener);
}
