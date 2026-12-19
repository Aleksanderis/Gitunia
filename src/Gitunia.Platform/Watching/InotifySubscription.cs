namespace Gitunia.Platform.Watching;

/// <summary>
/// One watch of <see cref="InotifyDirectoryWatching"/>: a directory, or a tree of them. The fields are guarded by the
/// owner's lock.
/// </summary>
internal sealed class InotifySubscription(
    InotifyDirectoryWatching owner,
    IDirectoryWatchListener listener,
    string root,
    bool isRecursive) : IDisposable
{
    public IDirectoryWatchListener Listener { get; } = listener;

    /// <summary>The full path of the directory that was asked for.</summary>
    public string Root { get; } = root;

    public bool IsRecursive { get; } = isRecursive;

    /// <summary>The watched directories by inotify watch descriptor.</summary>
    public Dictionary<int, string> Directories { get; } = [];

    public bool IsRemoved { get; set; }

    public void Dispose() => owner.Remove(this);
}
