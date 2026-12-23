using Gitunia.App.Status;
using Gitunia.Core;
using Gitunia.App.Tabs;
using Gitunia.App.Loading;
using Gitunia.App.Loading.Commits;
using Gitunia.App.Loading.Graph;
using Gitunia.Core.Status;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Core.Workspaces.Tabs;
using System.Runtime.CompilerServices;
using Gitunia.Git;
using Gitunia.Git.Commits;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.Execution.Exceptions;
using Gitunia.Git.Refs;
using Gitunia.Git.Worktrees;
using Gitunia.Git.Refs.Models;
using Gitunia.Git.Stash;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status;
using Gitunia.Git.Status.Models;
using Xunit;

namespace Gitunia.App.Tests.Loading;

// Every test here runs on fakes of the readers: what is under test is how the loader hands results to the UI and reports failures,
// not git. The wiring against real git is covered by EffectRunnerTests and TabRefresherTests.
[Trait("Os", "Platform")]
public class RepositoryLoaderTests
{
    [Fact]
    public async Task GivenOpenedTab_WhenLoading_ThenGraphHeadAndRefsArriveAndLoadingEnds()
    {
        using var harness = new Harness();
        harness.CommitLog.AddOnTop("root");
        harness.CommitLog.AddOnTop("second");
        harness.Refs.Refs.Add(new GitRef("refs/tags/v1", "v1", RefKind.Tag, "1", "1", null, null, null, false, false, null, null));
        var changes = 0;
        harness.Session.Changed += () => changes++;

        // Posts run inline but serialized by InlineUi, standing in for the single UI thread.
        await harness.RunAsync();

        Assert.False(harness.Session.IsLoading);
        Assert.Equal(string.Empty, harness.Session.LoadError);
        Assert.Equal(2, harness.Session.Graph.Count);
        Assert.True(changes >= 2);
        Assert.Equal("main", harness.Tab.Head!.BranchName);
        Assert.Contains(harness.Tab.Refs, reference => reference.Name == "v1");
    }

    [Fact]
    public async Task GivenCancelledTab_WhenLoading_ThenSessionStaysLoadingAndNothingThrows()
    {
        using var harness = new Harness();
        harness.CommitLog.AddOnTop("root");
        await harness.Session.Cancellation.CancelAsync();

        await harness.RunAsync();

        Assert.Empty(harness.Statuses.Log.History);
        Assert.True(harness.Session.IsLoading);
        Assert.Equal(0, harness.Session.Graph.Count);
    }

    [Fact]
    public async Task GivenDirtyRepository_WhenLoading_ThenTheStatusSummaryArrivesForTheTabBar()
    {
        using var harness = new Harness();
        harness.CommitLog.AddOnTop("root");
        harness.Status.SetDirty(harness.Location, true);

        await harness.RunAsync();

        Assert.Equal(new RepositoryStatusSummary(true, 0, 0), harness.Tab.Status);
    }

    [Fact]
    public async Task GivenANewerStatusAlreadyApplied_WhenTheLoadsOlderReadArrives_ThenTheNewerStatusStays()
    {
        using var harness = new Harness();
        harness.CommitLog.AddOnTop("root");
        harness.Status.SetDirty(harness.Location, true);
        var newer = await harness.Status.ReadStatusAsync(
            harness.Location,
            false,
            UntrackedFilesMode.All,
            TestContext.Current.CancellationToken);
        harness.Host.Dispatch(new TabCommand(harness.TabId, new WorkingTreeLoadedCommand(newer)));
        harness.Status.SetDirty(harness.Location, false);

        await harness.RunAsync();

        Assert.Equal(new RepositoryStatusSummary(true, 0, 0), harness.Tab.Status);
        Assert.Single(harness.Tab.WorkingTree!.Snapshot.Entries);
    }

    [Fact]
    public async Task GivenCleanRepository_WhenLoading_ThenTheStatusSummaryIsNotDirty()
    {
        using var harness = new Harness();
        harness.CommitLog.AddOnTop("root");

        await harness.RunAsync();

        Assert.Equal(new RepositoryStatusSummary(false, 0, 0), harness.Tab.Status);
    }

    [Fact]
    public async Task GivenRepositoryThatVanished_WhenLoading_ThenTheFailedReadsAreReportedToTheStatusChannel()
    {
        using var harness = new Harness();
        var failure = new GitException("not a git repository");
        harness.Refs.WorktreesFailure = failure;
        harness.Stashes.Failure = failure;
        harness.CommitLog.Failure = failure;

        await harness.RunAsync();

        var texts = harness.Statuses.Log.History.Select(message => message.Text).ToList();
        Assert.Contains(texts, text => text.Contains("could not read the worktrees", StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains("could not read the stashes", StringComparison.Ordinal));
        Assert.Contains(texts, text => text.Contains(": could not load the graph:", StringComparison.Ordinal));
        Assert.NotEqual(string.Empty, harness.Session.LoadError);
        Assert.All(harness.Statuses.Log.History, message => Assert.Equal(StatusSeverity.Error, message.Severity));
    }

    [Fact]
    public async Task GivenHeadReadFails_WhenLoading_ThenTheStatusReadFailureIsReportedAndTheGraphStillLoads()
    {
        using var harness = new Harness();
        harness.CommitLog.AddOnTop("root");
        harness.Refs.HeadFailure = new GitException("boom");

        await harness.RunAsync();

        var texts = harness.Statuses.Log.History.Select(message => message.Text).ToList();
        Assert.Contains(texts, text => text.Contains("could not read the repository status: boom", StringComparison.Ordinal));
        Assert.Equal(1, harness.Session.Graph.Count);
        Assert.False(harness.Session.IsLoading);
    }

    [Fact]
    public async Task GivenLogLongerThanTheSoftLimit_WhenLoading_ThenOnlyTheNewestRowsLoadAndTheSessionIsTruncated()
    {
        using var harness = new Harness(softRowLimit: 4);
        AddCommits(harness, 10);

        await harness.RunAsync();

        Assert.Equal(4, harness.Session.Graph.Count);
        Assert.Equal(10, harness.Session.TruncatedTotal);
        Assert.False(harness.Session.IsLoading);
        Assert.False(harness.Session.IsGraphComplete);
        Assert.Equal("commit 10", harness.Session.Graph[0].Subject);
    }

    [Fact]
    public async Task GivenLogWithinTheSoftLimit_WhenLoading_ThenTheSessionIsNotTruncated()
    {
        using var harness = new Harness(softRowLimit: 4);
        AddCommits(harness, 4);

        await harness.RunAsync();

        Assert.Equal(4, harness.Session.Graph.Count);
        Assert.Null(harness.Session.TruncatedTotal);
        Assert.True(harness.Session.IsGraphComplete);
    }

    [Fact]
    public async Task GivenTruncatedSession_WhenRequestingTheRest_ThenTheRowsAreAppendedAndTheGraphIsComplete()
    {
        using var harness = new Harness(softRowLimit: 4);
        AddCommits(harness, 10);
        await harness.RunAsync();

        harness.Session.RequestExpand(true);
        Assert.True(harness.Session.IsLoading);
        await harness.ExpandAsync();

        Assert.Equal(10, harness.Session.Graph.Count);
        var graph = harness.Session.Graph;
        var shownIds = Enumerable.Range(0, 10).Select(index => graph[index].Id);
        Assert.Equal(harness.CommitLog.Commits.Select(commit => commit.Id), shownIds);
        Assert.True(harness.Session.IsGraphComplete);
        Assert.Null(harness.Session.TruncatedTotal);
    }

    [Fact]
    public async Task GivenCompleteSession_WhenRequestingTheRest_ThenNothingHappens()
    {
        using var harness = new Harness(softRowLimit: 4);
        AddCommits(harness, 4);
        await harness.RunAsync();
        var requests = 0;
        harness.Session.ExpandRequested += () => requests++;

        harness.Session.RequestExpand(true);

        Assert.Equal(0, requests);
        Assert.False(harness.Session.IsLoading);
    }

    [Fact]
    public async Task GivenRestIsLoading_WhenRequestingAgain_ThenNoSecondLoadStarts()
    {
        using var harness = new Harness(softRowLimit: 4);
        AddCommits(harness, 10);
        await harness.RunAsync();
        var requests = 0;
        harness.Session.ExpandRequested += () => requests++;

        harness.Session.RequestExpand();
        harness.Session.RequestExpand(true);

        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task GivenGraphReplacedWhileTheRestLoads_WhenTheStaleReadArrives_ThenItAddsNothing()
    {
        using var harness = new Harness(softRowLimit: 4);
        AddCommits(harness, 10);
        await harness.RunAsync();

        var shown = harness.Session.Graph.Count;
        var staleVersion = harness.Session.GraphVersion;
        var graph = harness.Session.Graph;
        harness.Session.ReplaceGraph([.. Enumerable.Range(0, shown).Select(index => graph[index])], 10);

        await harness.Loader.ExpandAsync(
            harness.Location,
            harness.Session,
            harness.Statuses,
            InlineUi.Instance,
            shown,
            harness.Session.Graph[shown - 1].Id,
            staleVersion,
            CancellationToken.None);

        Assert.Equal(4, harness.Session.Graph.Count);
        Assert.Equal(10, harness.Session.TruncatedTotal);
    }

    [Fact]
    public async Task GivenHistoryChangedUnderTheShownRows_WhenTheRestLoads_ThenNothingIsAppendedAndItIsReported()
    {
        using var harness = new Harness(softRowLimit: 4);
        AddCommits(harness, 10);
        await harness.RunAsync();
        harness.CommitLog.AddOnTop("new top");
        harness.Session.RequestExpand(true);

        await harness.ExpandAsync();

        Assert.Equal(4, harness.Session.Graph.Count);
        Assert.True(harness.Session.IsTruncated);
        Assert.True(harness.Session.ExpansionFailed);
        Assert.False(harness.Session.IsLoading);
        var texts = harness.Statuses.Log.History.Select(message => message.Text);
        Assert.Contains(texts, text => text.Contains("history changed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GivenFailedRestLoad_WhenRequestingWithoutTheUser_ThenItDoesNotRetryAndAUserActionDoes()
    {
        using var harness = new Harness(softRowLimit: 4);
        AddCommits(harness, 10);
        await harness.RunAsync();
        harness.Session.RequestExpand(true);
        harness.CommitLog.Failure = new GitException("boom");
        await harness.ExpandAsync();
        var requests = 0;
        harness.Session.ExpandRequested += () => requests++;

        harness.Session.RequestExpand();
        Assert.Equal(0, requests);
        harness.Session.RequestExpand(true);

        Assert.Equal(1, requests);
    }

    [Fact]
    public async Task GivenOpenedTab_WhenLoading_ThenTheGraphReadsStartBeforeTheMetadataReads()
    {
        // Windows starts processes one at a time, and the first rows wait for the log and its tip read (#1378).
        using var harness = new Harness();
        harness.CommitLog.AddOnTop("root");
        var starts = new List<string>();
        var loader = new RepositoryLoader(
            new RecordingRefReader(harness.Refs, starts),
            harness.Status,
            new GraphLoader(new RecordingCommitLogReader(harness.CommitLog, starts)),
            new SidebarDataLoader(new RecordingRefReader(harness.Refs, starts), harness.Stashes));

        await loader.RunAsync(
            harness.Location,
            harness.Session,
            harness.Host,
            harness.Statuses,
            InlineUi.Instance,
            harness.Session.Cancellation.Token);

        Assert.Equal(["log", "tips"], starts.Take(2).Order());
        Assert.Contains("refs", starts.Skip(2));
    }

    [Fact]
    public async Task GivenPrefetchedGraphConfirmedByDiscovery_WhenLoading_ThenTheRunningReadFeedsTheTab()
    {
        // The log starts before discovery has answered (#1392) and is read once, not started again by the load.
        using var harness = new Harness();
        AddCommits(harness, 3);

        harness.Loader.PrefetchGraph(Path.GetTempPath());
        var started = harness.WaitForLogStart();
        harness.Loader.ConfirmPrefetch(harness.Location);
        await harness.RunAsync();

        Assert.True(started);
        Assert.Equal(1, harness.CommitLog.ReadCount);
        Assert.Equal(3, harness.Session.Graph.Count);
        Assert.False(harness.Session.IsLoading);
    }

    [Fact]
    public async Task GivenPrefetchedGraphDiscardedAfterFailedDiscovery_WhenLoading_ThenTheLoadReadsTheLogItself()
    {
        using var harness = new Harness();
        AddCommits(harness, 3);
        harness.Loader.PrefetchGraph(Path.GetTempPath());
        harness.Loader.ConfirmPrefetch(harness.Location);
        harness.Loader.DiscardPrefetch();

        await harness.RunAsync();

        Assert.Equal(3, harness.Session.Graph.Count);
        Assert.False(harness.Session.IsLoading);
        Assert.Equal(string.Empty, harness.Session.LoadError);
    }

    [Fact]
    public async Task GivenPrefetchedGraphConfirmedForAnotherRepository_WhenLoading_ThenItIsNotUsed()
    {
        using var harness = new Harness();
        AddCommits(harness, 3);
        harness.Loader.PrefetchGraph(Path.GetTempPath());
        harness.Loader.ConfirmPrefetch(FakeStatusReader.LocationOf("other"));
        harness.WaitForLogStart();

        await harness.RunAsync();

        Assert.Equal(2, harness.CommitLog.ReadCount);
        Assert.Equal(3, harness.Session.Graph.Count);
    }

    // The shutdown waits for the load, so the load must not end while one of its reads still runs git.
    [Fact]
    public async Task GivenHeadReadFails_WhenTheStatusReadStillRuns_ThenTheLoadEndsOnlyWithIt()
    {
        using var harness = new Harness();
        harness.CommitLog.AddOnTop("root");
        harness.Refs.HeadFailure = new GitException("boom");
        var pending = new TaskCompletionSource<StatusSnapshot>();
        var graphLoader = new GraphLoader(harness.CommitLog);
        using var loader = new RepositoryLoader(
            harness.Refs,
            new PendingStatusReader(pending.Task),
            graphLoader,
            new SidebarDataLoader(harness.Refs, harness.Stashes));

        var load = loader.RunAsync(harness.Location, harness.Session, harness.Host, harness.Statuses, InlineUi.Instance, harness.Session.Cancellation.Token);

        Assert.False(load.IsCompleted);
        pending.SetCanceled(TestContext.Current.CancellationToken);
        await load;
    }

    // Not a git failure, so the failing part itself does not catch it: the load still has to wait for the other part.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GivenOnePartFailsUnexpectedly_WhenTheOtherStillRuns_ThenTheLoadEndsOnlyWithIt(bool metadataFails)
    {
        using var harness = new Harness();
        harness.CommitLog.AddOnTop("root");
        var failure = new IOException("boom");
        var pending = new TaskCompletionSource<ParseResult<StashEntry>>();
        if (metadataFails)
        {
            harness.Refs.HeadFailure = failure;
        }
        else
        {
            harness.Refs.WorktreesFailure = failure;
        }

        using var loader = new RepositoryLoader(
            harness.Refs,
            harness.Status,
            new GraphLoader(harness.CommitLog),
            new SidebarDataLoader(harness.Refs, new PendingStashReader(pending.Task)));

        var load = loader.RunAsync(harness.Location, harness.Session, harness.Host, harness.Statuses, InlineUi.Instance, harness.Session.Cancellation.Token);

        Assert.False(load.IsCompleted);
        pending.SetCanceled(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<IOException>(() => load);
    }

    private static void AddCommits(Harness harness, int count)
    {
        for (var number = 1; number <= count; number++)
        {
            harness.CommitLog.AddOnTop($"commit {number}");
        }
    }

    private sealed class Harness : IDisposable
    {
        public Harness(int softRowLimit = GraphLoader.DefaultSoftRowLimit)
        {
            Location = FakeStatusReader.LocationOf("loader");
            Host = new Dispatcher(AppState.Empty);
            Statuses = new StatusReporter(Host);
            Host.Dispatch(new OpenRepositoryCommand(Location));
            TabId = Host.Workspace.ActiveTabId!.Value;
            Session = new TabSession(
                new TabSessionParts(
                    TabId,
                    new CommitDetailsStore(new FakeCommitDetailsReader(), Location, InlineUi.Instance, TimeSpan.Zero)));
            var graphLoader = new GraphLoader(CommitLog, softRowLimit);
            Loader = new RepositoryLoader(Refs, Status, graphLoader, new SidebarDataLoader(Refs, Stashes));
            Session.ExpandRequested += OnExpandRequested;
        }

        public RepositoryLocation Location { get; }

        public FakeCommitLogReader CommitLog { get; } = new();

        public FakeRefReader Refs { get; } = new();

        public FakeStatusReader Status { get; } = new();

        public FakeStashReader Stashes { get; } = new();

        public StatusReporter Statuses { get; }

        public Dispatcher Host { get; }

        public TabId TabId { get; }

        public TabSession Session { get; }

        public RepositoryState Tab => Host.Workspace.FindTab(TabId)!;

        public RepositoryLoader Loader { get; }

        public Task RunAsync() => Loader.RunAsync(Location, Session, Host, Statuses, InlineUi.Instance, Session.Cancellation.Token);

        // Stands in for the effect runner's answer to a request for the rest of the log.
        public Task ExpandAsync()
        {
            var shown = Session.Graph.Count;

            return Loader.ExpandAsync(
                Location,
                Session,
                Statuses,
                InlineUi.Instance,
                shown,
                Session.Graph[shown - 1].Id,
                Session.GraphVersion,
                Session.Cancellation.Token);
        }

        // Bounded wait for the log read the prefetch starts on a pool thread.
        public bool WaitForLogStart() => SpinWait.SpinUntil(() => CommitLog.ReadCount == 1, TimeSpan.FromSeconds(10));

        public void Dispose()
        {
            Loader.Dispose();
            Session.Dispose();
        }

        private void OnExpandRequested()
        {
        }
    }

    private sealed class PendingStatusReader(Task<StatusSnapshot> status) : IStatusReader
    {
        public Task<StatusSnapshot> ReadStatusAsync(RepositoryLocation location, bool includeIgnored, UntrackedFilesMode untrackedFiles, CancellationToken cancellationToken) =>
            status;
    }

    private sealed class PendingStashReader(Task<ParseResult<StashEntry>> stashes) : IStashReader
    {
        public Task<ParseResult<StashEntry>> ReadStashesAsync(RepositoryLocation location, CancellationToken cancellationToken) =>
            stashes;
    }

    // Notes when a ref read starts, then reads from the fake.
    private sealed class RecordingRefReader(FakeRefReader inner, List<string> starts) : IRefReader
    {
        public Task<ParseResult<GitRef>> ReadRefsAsync(RepositoryLocation location, CancellationToken cancellationToken)
        {
            Note();

            return inner.ReadRefsAsync(location, cancellationToken);
        }

        public Task<ParseResult<WorktreeInfo>> ReadWorktreesAsync(
            RepositoryLocation location,
            CancellationToken cancellationToken)
        {
            Note();

            return inner.ReadWorktreesAsync(location, cancellationToken);
        }

        public Task<HeadState> ReadHeadAsync(RepositoryLocation location, CancellationToken cancellationToken)
        {
            Note();

            return inner.ReadHeadAsync(location, cancellationToken);
        }

        private void Note()
        {
            lock (starts)
            {
                starts.Add("refs");
            }
        }
    }

    // Notes when the log stream and the tip read start, then reads from the fake.
    private sealed class RecordingCommitLogReader(FakeCommitLogReader inner, List<string> starts) : ICommitLogReader
    {
        public async IAsyncEnumerable<CommitInfo> ReadAsync(
            RepositoryLocation location,
            CommitOrder order,
            IReadOnlyList<string> revisions,
            ICollection<string>? warnings = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Note("log");
            var commits = inner.ReadAsync(location, order, revisions, warnings, cancellationToken);
            await foreach (var commit in commits.ConfigureAwait(false))
            {
                yield return commit;
            }
        }

        public Task<int> CountAsync(RepositoryLocation location, CancellationToken cancellationToken) =>
            inner.CountAsync(location, cancellationToken);

        public Task<Dictionary<ObjectId, IReadOnlyList<CommitDecoration>>> ReadTipDecorationsAsync(
            RepositoryLocation location,
            CancellationToken cancellationToken)
        {
            Note("tips");

            return inner.ReadTipDecorationsAsync(location, cancellationToken);
        }

        private void Note(string read)
        {
            lock (starts)
            {
                starts.Add(read);
            }
        }
    }
}
