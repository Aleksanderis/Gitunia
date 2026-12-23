using Gitunia.Git.Repositories;
using Gitunia.Git.Tests.Fixtures;
using Gitunia.Git.Watching;
using Gitunia.Git.Watching.Models;
using Xunit;

namespace Gitunia.Git.Tests.Watching;

[Collection(RealFileWatchersGroup.Name)]
[Trait("Os", "Platform")]
public class WatcherShutdownTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(60);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // True: the rescan of the per-directory watches. False: the read of the ignored set of the recursive watcher.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GivenADirectoryListingInFlight_WhenTheWatcherIsDisposed_ThenItStopsOnlyWhenTheListingEnded(bool isPerDirectory)
    {
        using var repository = TestRepositories.Linear(1);
        var location = await new RepositoryDiscovery(IsolatedGit.CreateRunner()).DiscoverAsync(repository.WorkingTreePath, Token);
        var lister = new SlowEndingLister();
        var options = new RepositoryWatcherOptions(
            TimeSpan.FromMilliseconds(10),
            TimeSpan.FromMilliseconds(100),
            TimeSpan.FromSeconds(60),
            WatchDirectoriesIndividually: isPerDirectory);
        var watcher = new RepositoryWatcher(location, new WatchBudget(), options, directoryLister: lister);
        watcher.Start();
        await lister.Started.Task.WaitAsync(WaitLimit, Token);

        watcher.Dispose();

        Assert.True(lister.ListingToken.IsCancellationRequested);
        Assert.False(watcher.WaitForStop(TimeSpan.Zero));
        lister.Exit.SetResult();
        Assert.True(watcher.WaitForStop(WaitLimit));
        Assert.True(lister.HasEnded);
    }

    // A listing that ends only when the test lets it, like a killed git that takes a moment to be gone.
    private sealed class SlowEndingLister : IWorkingTreeDirectoryLister
    {
        private volatile bool _hasEnded;

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Exit { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken ListingToken { get; private set; }

        public bool HasEnded => _hasEnded;

        public Task<IReadOnlyList<string>?> ListAsync(string workingTreePath, CancellationToken cancellationToken) =>
            BlockAsync(cancellationToken);

        public Task<IReadOnlyList<string>?> ListIgnoredAsync(string workingTreePath, CancellationToken cancellationToken) =>
            BlockAsync(cancellationToken);

        private async Task<IReadOnlyList<string>?> BlockAsync(CancellationToken cancellationToken)
        {
            ListingToken = cancellationToken;
            Started.TrySetResult();
            await Exit.Task.WaitAsync(WaitLimit, CancellationToken.None);
            _hasEnded = true;

            return [];
        }
    }
}
