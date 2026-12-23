using System.Runtime.CompilerServices;
using Gitunia.App.Loading.Graph;
using Gitunia.App.Tests.Fakes;
using Gitunia.Git;
using Gitunia.Git.Commits;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.Repositories.Models;
using Xunit;

namespace Gitunia.App.Tests.Loading.Graph;

[Trait("Os", "Platform")]
public sealed class GraphPrefetchTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly FakeCommitLogReader _commitLog = FakeCommitLogReader.Chain(2);
    private readonly GraphPrefetch _prefetch;

    public GraphPrefetchTests()
    {
        _prefetch = new GraphPrefetch(new GraphLoader(_commitLog));
    }

    [Fact]
    public async Task GivenConfirmedLocation_WhenClaimingTwice_ThenOnlyTheFirstGetsTheRead()
    {
        var location = FakeStatusReader.LocationOf("claim");
        _prefetch.Start(Path.GetTempPath());
        _prefetch.Confirm(location);

        using var first = _prefetch.Claim(location);
        using var second = _prefetch.Claim(location);

        Assert.NotNull(first);
        Assert.Null(second);
        Assert.True(await first.First.WaitAsync(Patience, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void GivenNoConfirmation_WhenClaiming_ThenNothingIsHanded()
    {
        _prefetch.Start(Path.GetTempPath());

        Assert.Null(_prefetch.Claim(FakeStatusReader.LocationOf("unconfirmed")));
    }

    [Fact]
    public void GivenAnotherLocationConfirmed_WhenClaimingTheOther_ThenNothingIsHanded()
    {
        _prefetch.Start(Path.GetTempPath());
        _prefetch.Confirm(FakeStatusReader.LocationOf("one"));

        Assert.Null(_prefetch.Claim(FakeStatusReader.LocationOf("two")));
    }

    [Fact]
    public void GivenMissingDirectory_WhenStarting_ThenThereIsNothingToClaim()
    {
        var location = FakeStatusReader.LocationOf("missing");

        _prefetch.Start(Path.Combine(Path.GetTempPath(), "gitunia-missing-1392"));
        _prefetch.Confirm(location);

        Assert.Null(_prefetch.Claim(location));
        Assert.Equal(0, _commitLog.ReadCount);
    }

    [Fact]
    public void GivenRunningRead_WhenDiscarding_ThenGitIsCancelledAndNothingIsClaimable()
    {
        var location = FakeStatusReader.LocationOf("discard");
        _prefetch.Start(Path.GetTempPath());
        Assert.True(SpinWait.SpinUntil(() => _commitLog.ReadCount == 1, Patience));
        _prefetch.Confirm(location);

        _prefetch.Discard();

        Assert.True(SpinWait.SpinUntil(() => _commitLog.LastTipToken.IsCancellationRequested, Patience));
        Assert.Null(_prefetch.Claim(location));
    }

    [Fact]
    public void GivenUnclaimedRead_WhenItExpires_ThenItIsCancelledAndNothingIsClaimable()
    {
        // The clock is moved by hand, so the expiry cannot beat the start of the read, however slow the runner.
        var clock = new ManualClock();
        var expiry = TimeSpan.FromSeconds(10);
        using var expiring = new GraphPrefetch(new GraphLoader(_commitLog), expiry, clock);
        var location = FakeStatusReader.LocationOf("expire");
        expiring.Start(Path.GetTempPath());
        expiring.Confirm(location);
        Assert.True(SpinWait.SpinUntil(() => _commitLog.ReadCount == 1, Patience));
        Assert.False(_commitLog.LastTipToken.IsCancellationRequested);

        clock.Advance(expiry - TimeSpan.FromMilliseconds(1));
        Assert.False(_commitLog.LastTipToken.IsCancellationRequested);

        clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.True(_commitLog.LastTipToken.IsCancellationRequested);
        Assert.Null(expiring.Claim(location));
    }

    [Fact]
    public async Task GivenClaimedRead_WhenTheOwnerCancels_ThenTheReadStops()
    {
        var location = FakeStatusReader.LocationOf("cancel");
        _prefetch.Start(Path.GetTempPath());
        _prefetch.Confirm(location);
        using var claimed = _prefetch.Claim(location);
        Assert.NotNull(claimed);
        await claimed.First.WaitAsync(Patience, TestContext.Current.CancellationToken);

        claimed.Cancel();

        Assert.True(claimed.IsCancelled);
        Assert.True(_commitLog.LastTipToken.IsCancellationRequested);
        await claimed.Batches.DisposeAsync();
    }

    [Fact]
    public async Task GivenAReadInItsFirstStep_WhenDiscarding_ThenWaitForStopWaitsUntilItEnded()
    {
        var log = new SlowEndingCommitLog { IsFirstStepBlocked = true };
        using var prefetch = new GraphPrefetch(new GraphLoader(log));
        prefetch.Start(Path.GetTempPath());
        await log.Started.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);

        prefetch.Discard();

        Assert.False(prefetch.WaitForStop(TimeSpan.Zero));
        log.Exit.SetResult();
        Assert.True(prefetch.WaitForStop(Patience));
        Assert.True(log.HasEnded);
    }

    [Fact]
    public async Task GivenAReadWaitingForItsConsumer_WhenDiscarding_ThenTheStreamIsEndedNotOnlyCancelled()
    {
        var log = new SlowEndingCommitLog();
        using var prefetch = new GraphPrefetch(new GraphLoader(log));
        var location = FakeStatusReader.LocationOf("suspended");
        prefetch.Start(Path.GetTempPath());
        await log.Suspended.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);

        prefetch.Discard();

        Assert.False(prefetch.WaitForStop(TimeSpan.Zero));
        log.Exit.SetResult();
        Assert.True(prefetch.WaitForStop(Patience));
        Assert.True(log.HasEnded);
    }

    [Fact]
    public async Task GivenAReadWaitingForItsConsumer_WhenItExpires_ThenTheStreamIsEnded()
    {
        var log = new SlowEndingCommitLog();
        var clock = new ManualClock();
        var expiry = TimeSpan.FromSeconds(10);
        using var prefetch = new GraphPrefetch(new GraphLoader(log), expiry, clock);
        prefetch.Start(Path.GetTempPath());
        await log.Suspended.Task.WaitAsync(Patience, TestContext.Current.CancellationToken);
        log.Exit.SetResult();

        clock.Advance(expiry);

        Assert.True(prefetch.WaitForStop(Patience));
        Assert.True(log.HasEnded);
    }

    public void Dispose() => _prefetch.Dispose();

    // A log whose stream ends only when the test lets it, like a killed git that takes a moment to be gone.
    private sealed class SlowEndingCommitLog : ICommitLogReader
    {
        // More than the loader's first batch, so the stream is left waiting for its consumer.
        private readonly FakeCommitLogReader _commits = FakeCommitLogReader.Chain(400);
        private volatile bool _hasEnded;

        public bool IsFirstStepBlocked { get; init; }

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Suspended { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Exit { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool HasEnded => _hasEnded;

        public async IAsyncEnumerable<CommitInfo> ReadAsync(
            RepositoryLocation location,
            CommitOrder order,
            IReadOnlyList<string> revisions,
            ICollection<string>? warnings = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var count = 0;
            try
            {
                Started.TrySetResult();
                if (IsFirstStepBlocked)
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken);
                }

                foreach (var commit in _commits.Commits)
                {
                    // The loader takes its first batch and stops asking; this is the last commit it asks for by then.
                    if (++count == 150)
                    {
                        Suspended.TrySetResult();
                    }

                    yield return commit;
                }
            }
            finally
            {
                await Exit.Task;
                _hasEnded = true;
            }
        }

        public Task<int> CountAsync(RepositoryLocation location, CancellationToken cancellationToken) =>
            _commits.CountAsync(location, cancellationToken);

        public Task<Dictionary<ObjectId, IReadOnlyList<CommitDecoration>>> ReadTipDecorationsAsync(
            RepositoryLocation location,
            CancellationToken cancellationToken) =>
            _commits.ReadTipDecorationsAsync(location, cancellationToken);
    }
}
