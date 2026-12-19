namespace Gitunia.Platform.Watching;

/// <summary>Hears what a watched directory reports, on the watching thread or a pool thread. Must not throw.</summary>
public interface IDirectoryWatchListener
{
    /// <summary>
    /// A file or directory was created, changed, deleted or renamed (once for the old and the new name).
    /// </summary>
    void OnChanged(string fullPath, bool isCreation);

    /// <summary>
    /// Watching failed. An <see cref="InternalBufferOverflowException"/> only means that events were lost and the
    /// watch goes on.
    /// </summary>
    void OnError(Exception exception);
}
