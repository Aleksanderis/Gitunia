namespace Gitunia.Platform.Watching;

/// <summary>
/// One watch of <see cref="FileSystemDirectoryWatching"/>. Stopping can wait for running handlers, which may wait for
/// the caller, so it happens on a pool thread.
/// </summary>
internal sealed class FileSystemDirectoryWatch(FileSystemWatcher watcher) : IDisposable
{
    public void Dispose() => Task.Run(Stop);

    private void Stop()
    {
        watcher.EnableRaisingEvents = false;
        watcher.Dispose();
    }
}
