using System.Text;
using Gitunia.Git.Execution;
using Gitunia.Git.Repositories;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Tests.Fixtures;
using Gitunia.Git.Watching;
using Gitunia.Git.Watching.Models;
using Xunit;

namespace Gitunia.Git.Tests.Watching;

[Collection(RealFileWatchersGroup.Name)]
[Trait("Os", "Platform")]
public class IgnoreAwareWatchingTests
{
    private static readonly GitRunner Runner = IsolatedGit.CreateRunner();
    private static readonly RepositoryDiscovery Discovery = new(Runner);
    private static readonly WorkingTreeDirectoryLister Lister = new(Runner);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(60);

    // The cap is 6: the two listed directories, the room left for the new tree, and a few for a repeated pass.
    private const int MaximumCreatedForBigTree = 14;

    private static readonly RepositoryWatcherOptions FastOptions = new(
        TimeSpan.FromMilliseconds(40),
        TimeSpan.FromMilliseconds(400),
        TimeSpan.FromMilliseconds(60),
        WatchDirectoriesIndividually: true);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void GivenFilePaths_WhenParsing_ThenEveryParentDirectoryAppearsOnceAndRootIsExcluded()
    {
        var output = Encoding.UTF8.GetBytes("top.txt\0src/a/one.txt\0src/a/two.txt\0docs/my notes/n.txt\0");

        var directories = WorkingTreeDirectoryParser.Parse(Path.Combine("root"), output);

        Assert.Equal(
            new[] { "docs", Path.Combine("docs", "my notes"), "src", Path.Combine("src", "a") }
                .Select(relative => Path.Combine("root", relative))
                .Order(),
            directories.Order());
    }

    [Fact]
    public void GivenNoOutput_WhenParsing_ThenNoDirectories()
    {
        Assert.Empty(WorkingTreeDirectoryParser.Parse("root", []));
    }

    [Fact]
    public async Task GivenIgnoredDirectory_WhenListing_ThenOnlyDirectoriesWithNonIgnoredFilesAreListed()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();

        var directories = await Lister.ListAsync(testRepository.WorkingTreePath, Token);

        Assert.NotNull(directories);
        Assert.Equal(
            ExpectedDirectories(testRepository, "src", Path.Combine("src", "a")).Order(),
            directories.Order());
    }

    [Fact]
    public async Task GivenNotARepository_WhenListing_ThenNull()
    {
        var directory = Directory.CreateTempSubdirectory("gitunia-lister");
        try
        {
            Assert.Null(await Lister.ListAsync(directory.FullName, Token));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task GivenIgnoredDirectory_WhenWatching_ThenOnlyNonIgnoredDirectoriesGetWatchers()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        var budget = new WatchBudget();
        using var watcher = new RepositoryWatcher(location, budget, FastOptions, directoryLister: Lister);

        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2, watcher);

        Assert.False(watcher.IsPolling);
        Assert.Equal(watcher.WatcherCount, budget.InUse);
    }

    [Fact]
    public async Task GivenWatchedSubdirectory_WhenFileChanges_ThenWorkingTreeIsReported()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var recorder = new ChangeRecorder();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        using var watcher = CreateWatcher(location, recorder.Record);
        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2, watcher);

        testRepository.WriteFile(Path.Combine("src", "a", "x.txt"), "changed");

        await recorder.WaitForAsync(RepositoryChangeKinds.WorkingTree, Token);
    }

    [Fact]
    public async Task GivenNewNestedDirectories_WhenFileIsCreatedDeepInside_ThenItIsReported()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var recorder = new ChangeRecorder();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        using var watcher = CreateWatcher(location, recorder.Record);
        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2, watcher);

        // `mkdir -p`: the inner directory can appear before the outer one has a watcher (#604).
        Directory.CreateDirectory(Path.Combine(testRepository.WorkingTreePath, "fresh", "deeper"));
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 4, watcher);
        await recorder.WaitForAsync(RepositoryChangeKinds.WorkingTree, Token);
        var callsBefore = recorder.CallCount;
        testRepository.WriteFile(Path.Combine("fresh", "deeper", "file.txt"), "x");

        await WatcherWait.UntilAsync(() => recorder.CallCount > callsBefore, watcher, recorder: recorder);
    }

    [Fact]
    public async Task GivenFileWrittenBetweenListingAndDiskCheck_WhenRescanning_ThenItsDirectoryStaysWatched()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var recorder = new ChangeRecorder();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        var deeper = Path.Combine(testRepository.WorkingTreePath, "fresh", "deeper");
        var lister = new StaleListingLister(Lister, Path.Combine(deeper, "first.txt"));
        using var watcher = new RepositoryWatcher(location, new WatchBudget(), FastOptions, directoryLister: lister);
        watcher.Changed += recorder.Record;
        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2, watcher, recorder: recorder);

        // The rescan's listing is stale: the file appears after it was taken, before the disk check (#1395).
        Directory.CreateDirectory(deeper);
        // The third call is the confirming listing; the old code never makes it and times out here or below.
        await WatcherWait.UntilAsync(() => lister.StaleCalls > 0 && lister.Calls >= 3, watcher, recorder: recorder);
        await recorder.WaitForAsync(RepositoryChangeKinds.WorkingTree, Token);
        var callsBefore = recorder.CallCount;
        testRepository.WriteFile(Path.Combine("fresh", "deeper", "second.txt"), "x");

        await WatcherWait.UntilAsync(() => recorder.CallCount > callsBefore, watcher, recorder: recorder);
        Assert.Equal(4, watcher.WorkingTreeDirectoryCount);
    }

    [Fact]
    public async Task GivenManyQuickMakeDirectoryPaths_WhenCreated_ThenEveryLevelIsWatched()
    {
        // Four paths on purpose (the test once used 40): each level is an inotify watch, a per-user resource.
        // Four back-to-back mkdir -p calls still race the watcher installs.
        const int pathCount = 4;
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        using var watcher = CreateWatcher(location, _ => { });
        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2, watcher);

        for (var index = 0; index < pathCount; index++)
        {
            Directory.CreateDirectory(
                Path.Combine(testRepository.WorkingTreePath, $"fresh{index}", "deeper", "deepest"));
        }

        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2 + (pathCount * 3), watcher);
    }

    [Fact]
    public async Task GivenNewIgnoredDirectoryWithFiles_WhenRescanned_ThenItsWatchersAreDropped()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        using var watcher = CreateWatcher(location, _ => { });
        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2, watcher);

        testRepository.WriteFile(".gitignore", "ignored/\ntmpcache/\n");
        testRepository.WriteFile(Path.Combine("ignored", "built", "deep", "blob.bin"), "x");
        Directory.Move(
            Path.Combine(testRepository.WorkingTreePath, "ignored", "built"),
            Path.Combine(testRepository.WorkingTreePath, "tmpcache"));
        testRepository.WriteFile(Path.Combine("src", "b", "late.txt"), "x");

        // The count passes 3 on the way: src/b is watched first, the moved directory (and its subdirectory) is watched
        // when its creation events arrive (suspected to arrive late on macOS and win-arm64, #1524, #959; not confirmed) and a later rescan drops it
        // again. Only a count that stays 3 for a whole second is the settled state; a stuck 5 fails the wait. The watcher
        // has no rescan-finished signal, so a settle period is the best available check.
        var settledSince = DateTime.UtcNow;
        await WatcherWait.UntilAsync(
            () =>
            {
                if (watcher.WorkingTreeDirectoryCount != 3)
                {
                    settledSince = DateTime.UtcNow;
                    return false;
                }

                return DateTime.UtcNow - settledSince > TimeSpan.FromSeconds(1);
            },
            watcher);

        Assert.Equal(3, watcher.WorkingTreeDirectoryCount);
    }

    [Fact]
    public async Task GivenWatchedDirectoryRemoved_WhenRescanned_ThenItsWatcherIsReleased()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        using var watcher = CreateWatcher(location, _ => { });
        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2, watcher);

        testRepository.Git("rm", "-r", "-q", "-f", "src");

        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 0, watcher);
    }

    [Fact]
    public async Task GivenMoreDirectoriesThanTheLimit_WhenStarting_ThenTabPollsAndStillReportsChanges()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var recorder = new ChangeRecorder();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        var options = FastOptions with { MaximumWorkingTreeDirectories = 1 };
        var budget = new WatchBudget();
        using var watcher = new RepositoryWatcher(location, budget, options, directoryLister: Lister);
        watcher.Changed += recorder.Record;

        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.IsPolling, watcher, expectPolling: true);

        Assert.Equal(0, watcher.WorkingTreeDirectoryCount);
        Assert.Equal(0, budget.InUse);
        testRepository.WriteFile(Path.Combine("src", "a", "x.txt"), "changed");
        await recorder.WaitForAsync(RepositoryChangeKinds.WorkingTree, Token);
    }

    [Fact]
    public async Task GivenBigNewIgnoredTree_WhenItAppears_ThenTabKeepsWatchingInsteadOfPolling()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        var options = FastOptions with { MaximumWorkingTreeDirectories = 6 };
        using var watcher = new RepositoryWatcher(
            location,
            new WatchBudget(),
            options,
            directoryLister: Lister);
        watcher.Start();
        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 2, watcher);
        testRepository.WriteFile(".gitignore", "ignored/\nmodules/\n");
        var staging = Path.Combine(testRepository.WorkingTreePath, "ignored", "staging");
        for (var index = 0; index < 40; index++)
        {
            Directory.CreateDirectory(Path.Combine(staging, $"package{index}", "lib"));
            File.WriteAllText(Path.Combine(staging, $"package{index}", "lib", "index.js"), "x");
        }

        Directory.Move(staging, Path.Combine(testRepository.WorkingTreePath, "modules"));

        testRepository.WriteFile(Path.Combine("src", "b", "s.txt"), "x");

        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount == 3 && !watcher.IsPolling, watcher);
        Assert.False(watcher.IsPolling);

        // Without the per-tab room limit a new directory created up to 65 watches at once, each counted against the
        // per-user limit (#1398).
        Assert.True(
            watcher.CreatedDirectoryWatcherCount <= MaximumCreatedForBigTree,
            $"Created {watcher.CreatedDirectoryWatcherCount} directory watchers for a cap of 6.");
    }

    [Fact]
    public async Task GivenListingFails_WhenStarting_ThenWorkingTreeIsWatchedRecursively()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var recorder = new ChangeRecorder();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        var budget = new WatchBudget();
        using var watcher = new RepositoryWatcher(
            location,
            budget,
            FastOptions,
            directoryLister: new FailingLister());
        watcher.Changed += recorder.Record;
        watcher.Start();
        var watchersBefore = watcher.WatcherCount;
        await WatcherWait.UntilAsync(() => watcher.WatcherCount > watchersBefore, watcher);

        testRepository.WriteFile(Path.Combine("src", "a", "x.txt"), "changed");

        await recorder.WaitForAsync(RepositoryChangeKinds.WorkingTree, Token);
        Assert.Equal(0, watcher.WorkingTreeDirectoryCount);
    }

    [Fact]
    public async Task GivenListingStillRunning_WhenDisposed_ThenNoDirectoryWatcherIsInstalled()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        var lister = new FixedLister(Path.Combine(testRepository.WorkingTreePath, "src"));
        var watcher = new RepositoryWatcher(
            location,
            new WatchBudget(),
            FastOptions,
            directoryLister: lister);
        watcher.Start();
        await lister.Started.Task.WaitAsync(WaitLimit, Token);

        watcher.Dispose();
        lister.Release.SetResult();
        await Task.Delay(200, Token);

        Assert.Equal(0, watcher.WorkingTreeDirectoryCount);
    }

    [Fact]
    public async Task GivenListingWithDuplicatePaths_WhenApplied_ThenEachDirectoryIsWatchedOnce()
    {
        using var testRepository = CreateRepositoryWithIgnoredTree();
        var location = await Discovery.DiscoverAsync(testRepository.WorkingTreePath, Token);
        var source = Path.Combine(testRepository.WorkingTreePath, "src");
        var lister = new FixedLister(source, source, Path.Combine(source, "a"));
        using var watcher = new RepositoryWatcher(
            location,
            new WatchBudget(),
            FastOptions,
            directoryLister: lister);
        watcher.Start();
        await lister.Started.Task.WaitAsync(WaitLimit, Token);

        lister.Release.SetResult();

        await WatcherWait.UntilAsync(() => watcher.WorkingTreeDirectoryCount > 0, watcher);
        Assert.Equal(2, watcher.WorkingTreeDirectoryCount);
    }

    private static RepositoryWatcher CreateWatcher(
        RepositoryLocation location,
        Action<RepositoryChangeKinds> onChanged)
    {
        var watcher = new RepositoryWatcher(location, new WatchBudget(), FastOptions, directoryLister: Lister);
        watcher.Changed += onChanged;

        return watcher;
    }

    private static TestRepository CreateRepositoryWithIgnoredTree()
    {
        var testRepository = TestRepositories.Linear(1);
        testRepository.Commit(
            "tree",
            new TestFile(".gitignore", "ignored/\n"),
            new TestFile(Path.Combine("src", "a", "x.txt"), "x"));
        testRepository.WriteFile(Path.Combine("ignored", "deep", "y.txt"), "y");
        testRepository.WriteFile(Path.Combine("ignored", "other", "z.txt"), "z");

        return testRepository;
    }

    private static IEnumerable<string> ExpectedDirectories(TestRepository testRepository, params string[] relative) =>
        relative.Select(path => Path.Combine(testRepository.WorkingTreePath, path));

    private sealed class FixedLister(params string[] directories) : IWorkingTreeDirectoryLister
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<IReadOnlyList<string>?> ListAsync(
            string workingTreePath,
            CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);

            return directories;
        }

        public Task<IReadOnlyList<string>?> ListIgnoredAsync(string workingTreePath, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>?>(null);
    }

    private sealed class StaleListingLister(IWorkingTreeDirectoryLister inner, string fileToWrite)
        : IWorkingTreeDirectoryLister
    {
        private int _calls;
        private int _staleCalls;

        public int Calls => Volatile.Read(ref _calls);

        public int StaleCalls => Volatile.Read(ref _staleCalls);

        public async Task<IReadOnlyList<string>?> ListAsync(
            string workingTreePath,
            CancellationToken cancellationToken)
        {
            var listing = await inner.ListAsync(workingTreePath, cancellationToken);
            var call = Interlocked.Increment(ref _calls);
            if (call >= 2 && Directory.Exists(Path.GetDirectoryName(fileToWrite)) && !File.Exists(fileToWrite))
            {
                await File.WriteAllTextAsync(fileToWrite, "x", cancellationToken);
                Interlocked.Increment(ref _staleCalls);
            }

            return listing;
        }

        public Task<IReadOnlyList<string>?> ListIgnoredAsync(string workingTreePath, CancellationToken cancellationToken) =>
            inner.ListIgnoredAsync(workingTreePath, cancellationToken);
    }

    private sealed class FailingLister : IWorkingTreeDirectoryLister
    {
        public Task<IReadOnlyList<string>?> ListAsync(string workingTreePath, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>?>(null);

        public Task<IReadOnlyList<string>?> ListIgnoredAsync(string workingTreePath, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<string>?>(null);
    }
}
