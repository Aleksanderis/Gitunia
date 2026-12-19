using System.Text;
using Gitunia.Platform.Watching.Models;

namespace Gitunia.Platform.Watching;

public sealed partial class InotifyDirectoryWatching
{
    private const int ReadBufferSize = 64 * 1024;

    // struct inotify_event: int wd; uint32 mask; uint32 cookie; uint32 len; then len bytes of the zero-padded name.
    private const int MaskOffset = 4;
    private const int LengthOffset = 12;
    private const int HeaderSize = 16;

    private InotifyInstance StartLocked()
    {
        var instance = InotifyInstance.Open();
        var reader = new Thread(() => ReadEvents(instance)) { IsBackground = true, Name = "inotify" };
        try
        {
            reader.Start();
        }
        catch
        {
            instance.Close();
            throw;
        }

        _instance = instance;
        _reader = reader;

        return instance;
    }

    private void ReadEvents(InotifyInstance instance)
    {
        var buffer = new byte[ReadBufferSize];
        IOException? failure = null;
        try
        {
            while (instance.Read(buffer) is var length and > 0)
            {
                Dispatch(buffer.AsSpan(0, length));
            }
        }
        catch (IOException exception)
        {
            failure = exception;
        }

        IDirectoryWatchListener[] listeners;
        lock (_gate)
        {
            listeners = ListenersLocked();
            foreach (var subscription in _watches.Values.SelectMany(subscriptions => subscriptions))
            {
                subscription.Directories.Clear();
            }

            _watches.Clear();
            _instance = null;
            instance.Close();
        }

        if (failure is not null)
        {
            Report(listeners, failure);
        }
    }

    private void Dispatch(ReadOnlySpan<byte> events)
    {
        while (events.Length >= HeaderSize)
        {
            var watch = BitConverter.ToInt32(events);
            var mask = BitConverter.ToUInt32(events[MaskOffset..]);
            var length = BitConverter.ToInt32(events[LengthOffset..]);
            var name = events.Slice(HeaderSize, length);
            events = events[(HeaderSize + length)..];
            var end = name.IndexOf((byte)0);
            DispatchEvent(watch, mask, Encoding.UTF8.GetString(end < 0 ? name : name[..end]));
        }
    }

    private void DispatchEvent(int watch, uint mask, string name)
    {
        if ((mask & InotifyNative.QueueOverflow) != 0)
        {
            RecoverFromOverflow();
            return;
        }

        InotifyTarget[] targets;
        lock (_gate)
        {
            if (!_watches.TryGetValue(watch, out var subscriptions))
            {
                return;
            }

            if ((mask & InotifyNative.Ignored) != 0)
            {
                // The kernel dropped the watch: the directory is gone.
                foreach (var subscription in subscriptions)
                {
                    subscription.Directories.Remove(watch);
                }

                _watches.Remove(watch);
                return;
            }

            targets =
            [
                .. subscriptions.Select(
                    subscription => new InotifyTarget(subscription, subscription.Directories[watch])),
            ];
        }

        // An event without a name is about the watched directory itself; its parent reports what matters.
        if (name.Length == 0)
        {
            return;
        }

        foreach (var target in targets)
        {
            Deliver(target.Subscription, Path.Combine(target.Directory, name), mask);
        }
    }

    /// <summary>
    /// Events were lost, maybe the creation of a directory below a recursive watch: watch what is new, then tell the
    /// listeners to look again.
    /// </summary>
    private void RecoverFromOverflow()
    {
        IDirectoryWatchListener[] listeners;
        InotifySubscription[] recursive;
        lock (_gate)
        {
            listeners = ListenersLocked();
            recursive =
            [
                .. _watches.Values
                    .SelectMany(subscriptions => subscriptions)
                    .Where(subscription => subscription.IsRecursive)
                    .Distinct(),
            ];
        }

        foreach (var subscription in recursive)
        {
            AddTree(subscription, subscription.Root);
        }

        Report(listeners, new InternalBufferOverflowException("The inotify event queue overflowed."));
    }

    private void Deliver(InotifySubscription subscription, string path, uint mask)
    {
        var isCreation = (mask & (InotifyNative.Create | InotifyNative.MovedTo)) != 0;
        if (subscription.IsRecursive && (mask & InotifyNative.IsDirectory) != 0)
        {
            if ((mask & InotifyNative.MovedFrom) != 0)
            {
                RemoveTree(subscription, path);
            }
            else if (isCreation)
            {
                AddTree(subscription, path);
            }
        }

        subscription.Listener.OnChanged(path, isCreation);
    }

    private void AddTree(InotifySubscription subscription, string path)
    {
        try
        {
            if (AddDirectory(subscription, path, isRoot: false))
            {
                AddSubdirectories(subscription, path);
            }
        }
        catch (IOException exception)
        {
            subscription.Listener.OnError(exception);
        }
    }

    /// <summary>A directory moved away keeps its watches, under paths that no longer hold.</summary>
    private void RemoveTree(InotifySubscription subscription, string path)
    {
        var prefix = $"{path}{Path.DirectorySeparatorChar}";
        lock (_gate)
        {
            var moved = subscription.Directories
                .Where(entry => entry.Value == path || entry.Value.StartsWith(prefix, StringComparison.Ordinal))
                .Select(entry => entry.Key)
                .ToArray();
            foreach (var watch in moved)
            {
                DetachLocked(watch, subscription);
            }
        }
    }

    private IDirectoryWatchListener[] ListenersLocked() =>
        [.. _watches.Values.SelectMany(subscriptions => subscriptions).Select(each => each.Listener).Distinct()];

    private static void Report(IDirectoryWatchListener[] listeners, Exception exception)
    {
        foreach (var listener in listeners)
        {
            listener.OnError(exception);
        }
    }
}
