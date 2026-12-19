using System.Globalization;
using Gitunia.Platform.Watching;
using Gitunia.Platform.Watching.Models;
using Xunit;

namespace Gitunia.Platform.Tests.Watching;

/// <summary>
/// One class, so its tests run one after another: they count the inotify instances of the test process, and no other
/// test here creates any.
/// </summary>
public sealed class DirectoryWatchingTests : IDisposable
{
    private const string InotifyLink = "anon_inode:inotify";
    private const string LinuxOnly = "inotify is Linux only.";
    private const string QueuedEventsFile = "/proc/sys/fs/inotify/max_queued_events";
    private const int MaximumQueuedToFill = 65536;

    private readonly string _root = Directory.CreateTempSubdirectory("gitunia-watch-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task GivenWatchedDirectory_WhenAFileIsWrittenRenamedAndDeleted_ThenEachPathIsReported()
    {
        using var watching = DirectoryWatching.CreateForCurrentSystem();
        var listener = new RecordingListener();
        using var watch = watching.Watch(Request(_root, false), listener);
        var file = Path.Combine(_root, "file.txt");
        var renamed = Path.Combine(_root, "renamed.txt");

        File.WriteAllText(file, "content");
        var created = await listener.ReadUntilAsync(file);
        Assert.True(created[^1].IsCreation);
        File.Move(file, renamed);
        var moved = await listener.ReadUntilAsync(renamed);
        Assert.True(moved[^1].IsCreation);
        File.Delete(renamed);
        await listener.ReadUntilAsync(renamed);
    }

    [Fact]
    public async Task GivenInotifyWatches_WhenTheWatchedDirectoriesAreDeleted_ThenOneInstanceIsUsedAndFreed()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), LinuxOnly);
        var before = CountInstances();
        var watching = new InotifyDirectoryWatching();
        var listener = new RecordingListener();
        var paths = Enumerable.Range(0, 20).Select(index => Path.Combine(_root, $"directory{index}")).ToArray();
        var watches = paths
            .Select(path => watching.Watch(Request(Directory.CreateDirectory(path).FullName, false), listener))
            .ToArray();
        using var rootWatch = watching.Watch(Request(_root, false), listener);
        Assert.Equal(before + 1, CountInstances());

        foreach (var path in paths)
        {
            Directory.Delete(path);
        }

        await listener.ReadUntilAsync(paths[^1]);
        foreach (var watch in watches)
        {
            watch.Dispose();
        }

        Assert.Equal(before + 1, CountInstances());
        watching.Dispose();
        Assert.Equal(before, CountInstances());
    }

    [Fact]
    public async Task GivenRecursiveWatch_WhenADirectoryIsAddedAndRenamed_ThenFilesInItAreReportedUnderItsPath()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), LinuxOnly);
        using var watching = new InotifyDirectoryWatching();
        var listener = new RecordingListener();
        using var watch = watching.Watch(Request(_root, true), listener);
        var added = Path.Combine(_root, "added");
        var renamed = Path.Combine(_root, "renamed");

        Directory.CreateDirectory(added);
        await listener.ReadUntilAsync(added);
        var first = Path.Combine(added, "first.txt");
        File.WriteAllText(first, "content");
        await listener.ReadUntilAsync(first);
        Directory.Move(added, renamed);
        await listener.ReadUntilAsync(renamed);
        var second = Path.Combine(renamed, "second.txt");
        File.WriteAllText(second, "content");
        var changes = await listener.ReadUntilAsync(second);

        Assert.DoesNotContain(changes, change => change.Path == Path.Combine(added, "second.txt"));
    }

    [Fact]
    public async Task GivenNonRecursiveWatch_WhenAFileIsWrittenInASubdirectory_ThenItIsNotReported()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), LinuxOnly);
        var nested = Directory.CreateDirectory(Path.Combine(_root, "nested")).FullName;
        using var watching = new InotifyDirectoryWatching();
        var listener = new RecordingListener();
        using var watch = watching.Watch(Request(_root, false), listener);
        var marker = Path.Combine(_root, "marker.txt");

        File.WriteAllText(Path.Combine(nested, "file.txt"), "content");
        File.WriteAllText(marker, "content");
        var changes = await listener.ReadUntilAsync(marker);

        Assert.All(changes, change => Assert.Equal(marker, change.Path));
    }

    [Fact]
    public async Task GivenOneDirectoryWatchedTwice_WhenOneWatchIsDisposed_ThenTheOtherStillReports()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), LinuxOnly);
        using var watching = new InotifyDirectoryWatching();
        var disposed = new RecordingListener();
        var kept = new RecordingListener();
        var first = watching.Watch(Request(_root, false), disposed);
        using var second = watching.Watch(Request(_root, false), kept);
        var file = Path.Combine(_root, "file.txt");

        first.Dispose();
        File.WriteAllText(file, "content");

        await kept.ReadUntilAsync(file);
    }

    [Fact]
    public async Task GivenRecursiveWatch_WhenTheQueueOverflows_ThenDirectoriesAddedMeanwhileAreWatched()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), LinuxOnly);
        var queued = int.Parse(File.ReadAllText(QueuedEventsFile), CultureInfo.InvariantCulture);
        Assert.SkipWhen(queued > MaximumQueuedToFill, "The inotify queue is too large to fill in a test.");
        using var watching = new InotifyDirectoryWatching();
        using var listener = new HeldListener();
        using var watch = watching.Watch(Request(_root, true), listener);

        // The first event holds the reading thread, so what follows piles up in the kernel queue.
        File.WriteAllText(Path.Combine(_root, "first.txt"), string.Empty);
        await listener.Held;
        for (var index = 0; index < queued; index++)
        {
            File.WriteAllText(Path.Combine(_root, $"file{index}"), string.Empty);
        }

        var late = Directory.CreateDirectory(Path.Combine(_root, "late")).FullName;
        listener.Release();
        await listener.Overflowed;

        await listener.WriteAndWaitAsync(Path.Combine(late, "file.txt"));
    }

    [Fact]
    public void GivenAMissingDirectory_WhenWatched_ThenAnIoExceptionIsThrown()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), LinuxOnly);
        using var watching = new InotifyDirectoryWatching();

        Assert.Throws<IOException>(
            () => watching.Watch(Request(Path.Combine(_root, "missing"), false), new RecordingListener()));
    }

    private static DirectoryWatchRequest Request(string path, bool isRecursive) => new(path, isRecursive, 16 * 1024);

    private static int CountInstances() =>
        new DirectoryInfo("/proc/self/fd").EnumerateFileSystemInfos().Count(entry => entry.LinkTarget == InotifyLink);
}
