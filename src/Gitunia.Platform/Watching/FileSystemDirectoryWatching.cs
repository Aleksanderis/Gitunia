using Gitunia.Platform.Watching.Models;

namespace Gitunia.Platform.Watching;

/// <summary>One <c>FileSystemWatcher</c> per watched directory (Windows and macOS).</summary>
public sealed class FileSystemDirectoryWatching : IDirectoryWatching
{
    private const NotifyFilters Filters =
        NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size;

    public IDisposable Watch(DirectoryWatchRequest request, IDirectoryWatchListener listener)
    {
        var watcher = new FileSystemWatcher(request.Path)
        {
            IncludeSubdirectories = request.IsRecursive,
            NotifyFilter = Filters,
            InternalBufferSize = request.BufferSize,
        };

        watcher.Created += (_, arguments) => listener.OnChanged(arguments.FullPath, isCreation: true);
        watcher.Changed += (_, arguments) => listener.OnChanged(arguments.FullPath, isCreation: false);
        watcher.Deleted += (_, arguments) => listener.OnChanged(arguments.FullPath, isCreation: false);
        watcher.Renamed += (_, arguments) =>
        {
            listener.OnChanged(arguments.OldFullPath, isCreation: false);
            listener.OnChanged(arguments.FullPath, isCreation: true);
        };

        // Off the raising thread: stopping a watcher can wait for a lock that .NET holds while it raises an error.
        watcher.Error += (_, arguments) => Task.Run(() => listener.OnError(arguments.GetException()));
        try
        {
            watcher.EnableRaisingEvents = true;
        }
        catch
        {
            watcher.Dispose();
            throw;
        }

        return new FileSystemDirectoryWatch(watcher);
    }

    public void Dispose()
    {
        // Every watch owns its watcher.
    }
}
