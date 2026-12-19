using System.Runtime.InteropServices;
using Gitunia.Platform.Watching.Models;

namespace Gitunia.Platform.Watching;

/// <summary>
/// Linux watching over one inotify instance with a watch per directory, read by one thread. Instances are a scarce
/// per-user resource, and .NET's <c>FileSystemWatcher</c> takes one per watcher and keeps it for good when the watched
/// directory is deleted (#1572). The instance is created with the first watch and closed by <see cref="Dispose"/>.
/// Watching the same directory twice shares the kernel watch. Recursive watches do not follow symbolic links.
/// </summary>
public sealed partial class InotifyDirectoryWatching : IDirectoryWatching
{
    private const uint Mask = InotifyNative.Modify | InotifyNative.Attributes | InotifyNative.MovedFrom
        | InotifyNative.MovedTo | InotifyNative.Create | InotifyNative.Delete | InotifyNative.OnlyDirectory
        | InotifyNative.ExcludeUnlinked;

    private static readonly TimeSpan StopLimit = TimeSpan.FromSeconds(5);

    private static readonly EnumerationOptions Subdirectories = new()
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = true,
    };

    private readonly object _gate = new();
    private readonly Dictionary<int, List<InotifySubscription>> _watches = [];
    private InotifyInstance? _instance;
    private Thread? _reader;
    private bool _isDisposed;

    public IDisposable Watch(DirectoryWatchRequest request, IDirectoryWatchListener listener)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException("inotify exists on Linux only.");
        }

        var root = Path.GetFullPath(request.Path);
        var subscription = new InotifySubscription(this, listener, root, request.IsRecursive);
        try
        {
            AddDirectory(subscription, root, isRoot: true);
            if (request.IsRecursive)
            {
                AddSubdirectories(subscription, root);
            }
        }
        catch
        {
            Remove(subscription);
            throw;
        }

        return subscription;
    }

    public void Dispose()
    {
        Thread? reader;
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _instance?.Wake();
            reader = _reader;
        }

        // A listener may dispose from the reading thread, which then closes the instance when the listener returns.
        if (reader != Thread.CurrentThread)
        {
            reader?.Join(StopLimit);
        }
    }

    internal void Remove(InotifySubscription subscription)
    {
        lock (_gate)
        {
            subscription.IsRemoved = true;
            foreach (var watch in subscription.Directories.Keys.ToArray())
            {
                DetachLocked(watch, subscription);
            }
        }
    }

    private void DetachLocked(int watch, InotifySubscription subscription)
    {
        subscription.Directories.Remove(watch);
        if (!_watches.TryGetValue(watch, out var subscriptions))
        {
            return;
        }

        subscriptions.Remove(subscription);
        if (subscriptions.Count == 0)
        {
            _watches.Remove(watch);
            _instance?.RemoveWatch(watch);
        }
    }

    /// <summary>
    /// False when the subscription ended, or a directory below the watched one vanished or cannot be read. Any other
    /// failure throws (the watch limit, an unreadable root).
    /// </summary>
    private bool AddDirectory(InotifySubscription subscription, string path, bool isRoot)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed && isRoot, this);
            if (_isDisposed || subscription.IsRemoved)
            {
                return false;
            }

            var instance = _instance ?? StartLocked();
            var watch = instance.AddWatch(path, Mask);
            if (watch < 0)
            {
                var error = Marshal.GetLastPInvokeError();
                if (!isRoot && error is InotifyNative.NoSuchEntry or InotifyNative.NotADirectory
                    or InotifyNative.AccessDenied)
                {
                    return false;
                }

                throw new IOException($"Could not watch {path} (errno {error}).");
            }

            if (!_watches.TryGetValue(watch, out var subscriptions))
            {
                subscriptions = [];
                _watches[watch] = subscriptions;
            }

            if (!subscriptions.Contains(subscription))
            {
                subscriptions.Add(subscription);
            }

            subscription.Directories[watch] = path;

            return true;
        }
    }

    private void AddSubdirectories(InotifySubscription subscription, string path)
    {
        var pending = new Stack<string>([path]);
        while (pending.TryPop(out var directory))
        {
            foreach (var child in ListSubdirectories(directory))
            {
                if (AddDirectory(subscription, child, isRoot: false))
                {
                    pending.Push(child);
                }
            }
        }
    }

    private static string[] ListSubdirectories(string directory)
    {
        try
        {
            return Directory.GetDirectories(directory, "*", Subdirectories);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It vanished meanwhile; its parent reports that.
            return [];
        }
    }
}
