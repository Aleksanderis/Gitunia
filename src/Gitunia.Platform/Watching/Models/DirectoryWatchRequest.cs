namespace Gitunia.Platform.Watching.Models;

/// <summary>A directory to watch.</summary>
/// <param name="Path">The directory.</param>
/// <param name="IsRecursive">Whether subdirectories are watched too.</param>
/// <param name="BufferSize">
/// The event buffer of a <c>FileSystemWatcher</c> (Windows and macOS). Unused with inotify, whose queue belongs to the
/// whole instance.
/// </param>
public sealed record DirectoryWatchRequest(string Path, bool IsRecursive, int BufferSize);
