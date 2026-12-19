using System.Diagnostics;
using System.Globalization;
using Gitunia.Git.Repositories;
using Gitunia.Git.Tests.Fixtures;
using Gitunia.Git.Watching;
using Gitunia.Git.Watching.Models;
using Gitunia.Platform.Watching;
using Xunit;

namespace Gitunia.Git.Tests.Watching;

[Collection(RealFileWatchersGroup.Name)]
public class WatcherInstanceReleaseTests
{
    private const int Rounds = 20;

    [Fact]
    public async Task GivenStartedWatcher_WhenDisposeReturns_ThenNoKernelWatchIsLeft()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "inotify is Linux only.");
        var token = TestContext.Current.CancellationToken;
        var discovery = new RepositoryDiscovery(IsolatedGit.CreateRunner());
        using var testRepository = TestRepositories.Linear(1);
        var location = await discovery.DiscoverAsync(testRepository.WorkingTreePath, token);
        // Only the recursive working tree watcher holds a watch on the root, so its event proves that reader is running.
        var inode = await ReadInodeAsync(testRepository.WorkingTreePath, token);

        // Repeated because a pool thread could remove the watches in time once by luck.
        for (var round = 0; round < Rounds; round++)
        {
            var watcher = new RepositoryWatcher(location, new WatchBudget(), RepositoryWatcherOptions.Default);
            var recorder = new ChangeRecorder();
            watcher.Changed += recorder.Record;
            watcher.Start();
            // Until its thread runs, .NET cannot remove a watch for a stop (nothing leaks then).
            testRepository.WriteFile("probe.txt", $"{round}");
            await recorder.WaitForAsync(RepositoryChangeKinds.WorkingTree, token);
            var descriptors = Directory.GetFiles("/proc/self/fdinfo").Where(file => HasWatch(file, inode)).ToArray();
            Assert.NotEmpty(descriptors);

            watcher.Dispose();

            // A watch that outlives Dispose loses the race against the deletion of its directory, and .NET then never
            // frees the inotify instance (#1566).
            Assert.DoesNotContain(descriptors, file => HasWatch(file, inode));
        }
    }

    [Fact]
    public async Task GivenWatchingTab_WhenWatchedDirectoriesAreDeleted_ThenNoInotifyInstanceIsAdded()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "inotify is Linux only.");
        var token = TestContext.Current.CancellationToken;
        var discovery = new RepositoryDiscovery(IsolatedGit.CreateRunner());
        using var testRepository = TestRepositories.Linear(1);
        testRepository.WriteFile("nested/deeper/file.txt", "x");
        var linked = $"{testRepository.WorkingTreePath}-linked";
        testRepository.Git("worktree", "add", "--detach", linked);
        var location = await discovery.DiscoverAsync(testRepository.WorkingTreePath, token);
        var lister = new WorkingTreeDirectoryLister(IsolatedGit.CreateRunner());
        var before = CountInstances();

        // One watching for the process, as the effect runner holds it.
        using var watching = DirectoryWatching.CreateForCurrentSystem();
        using var watcher = new RepositoryWatcher(
            location,
            new WatchBudget(),
            RepositoryWatcherOptions.Default,
            directoryLister: lister,
            directoryWatching: watching);
        var recorder = new ChangeRecorder();
        watcher.Changed += recorder.Record;
        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2, watcher);
        Assert.Equal(before + 1, CountInstances());

        Directory.Delete(Path.Combine(testRepository.WorkingTreePath, "nested"), recursive: true);
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 0, watcher);
        testRepository.Git("worktree", "remove", "--force", linked);
        await recorder.WaitForAsync(RepositoryChangeKinds.Worktrees, token);
        Assert.False(watcher.IsPolling);
        Assert.Equal(before + 1, CountInstances());

        // The repository of an open tab is removed.
        Directory.Delete(location.GitDirectory, recursive: true);
        await recorder.WaitForAsync(RepositoryChangeKinds.Head, token);

        Assert.Equal(before + 1, CountInstances());
    }

    private static int CountInstances() =>
        new DirectoryInfo("/proc/self/fd")
            .EnumerateFileSystemInfos()
            .Count(entry => entry.LinkTarget == "anon_inode:inotify");

    private static async Task<string> ReadInodeAsync(string path, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo("stat") { RedirectStandardOutput = true };
        start.ArgumentList.Add("--format=%i");
        start.ArgumentList.Add(path);
        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        return long.Parse(output, CultureInfo.InvariantCulture).ToString("x", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Whether the descriptor behind this <c>/proc/self/fdinfo</c> file holds an inotify watch on the directory. Looking
    /// for the directory's inode keeps the watchers of tests running meanwhile out of the picture.
    /// </summary>
    private static bool HasWatch(string descriptorInfo, string inode)
    {
        try
        {
            return File.ReadLines(descriptorInfo).Any(line =>
                line.StartsWith("inotify ", StringComparison.Ordinal)
                && line.Contains($" ino:{inode} ", StringComparison.Ordinal));
        }
        catch (IOException)
        {
            // The descriptor was closed meanwhile.
            return false;
        }
    }
}
