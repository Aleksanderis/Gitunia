namespace Gitunia.Platform.Watching;

/// <summary>Picks the directory watching of the running system.</summary>
public static class DirectoryWatching
{
    /// <summary>
    /// Linux reads inotify itself: .NET's <c>FileSystemWatcher</c> takes one instance per watched directory and never
    /// frees it when the directory is deleted (#1572). Elsewhere <c>FileSystemWatcher</c> does.
    /// </summary>
    public static IDirectoryWatching CreateForCurrentSystem()
    {
        if (OperatingSystem.IsLinux())
        {
            return new InotifyDirectoryWatching();
        }

        return new FileSystemDirectoryWatching();
    }
}
