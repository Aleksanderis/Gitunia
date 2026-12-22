using Gitunia.App.Tabs;
using Gitunia.App.Tabs.Models;
using Gitunia.Tui.Views;
using Gitunia.Tui.Tests.Fakes;
using Gitunia.App.Status;
using Gitunia.Core;
using Gitunia.App;
using Gitunia.Core.Graph;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git;
using Gitunia.Git.Tests.Fixtures;
using Gitunia.Tui.App.Tabs;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Views.Lists;
using Terminal.Gui.Views;
using Xunit;

namespace Gitunia.Tui.Tests.App.Tabs;

[Trait("Os", "Independent")]
public class GraphTabBinderTests
{
    [Fact]
    public async Task GivenACursorOnHead_WhenTheTreeGetsDirty_ThenTheRowShowsAtTheTopAndTheCommitStaysSelected()
    {
        using var repository = WordCommits(3);
        using var harness = await Harness.LoadAsync(repository);
        var head = harness.Session.Graph[0].Id;
        Assert.Equal(0, harness.Session.Source.LeadingRows);

        repository.WriteFile("a.txt", "changed").WriteFile("new.txt", "new");
        repository.Git("add", "new.txt");
        await harness.RefreshUntilAsync(() => harness.Session.Source.LeadingRows == 1);

        Assert.Equal(new UncommittedChanges(1, 1, 0), harness.Session.Source.Leading.Uncommitted);
        Assert.Equal(1, harness.Graph.SelectedItem);
        Assert.Equal(0, harness.Graph.Viewport.Y);
        Assert.Equal(head, harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedCommit);
    }

    [Fact]
    public async Task GivenTheCursorOnTheRow_WhenACommitCleansTheTree_ThenTheRowGoesAndHeadIsSelected()
    {
        using var repository = WordCommits(2);
        repository.WriteFile("a.txt", "changed");
        using var harness = await Harness.LoadAsync(repository);
        Assert.Equal(1, harness.Session.Source.LeadingRows);
        harness.Graph.SelectedItem = 0;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectLeadingRowCommand(LeadingRowKind.Uncommitted)));

        repository.Git("commit", "-am", "three");
        await harness.RefreshUntilAsync(
            () => harness.Session.Source.LeadingRows == 0 && harness.Session.Graph.Count == 3);

        var view = harness.Host.Workspace.FindTab(harness.TabId)!.View;
        Assert.Equal(0, harness.Graph.SelectedItem);
        Assert.Equal(harness.Session.Graph[0].Id, view.SelectedCommit);
        Assert.Null(view.SelectedLeadingRow);
    }

    [Fact]
    public async Task GivenTheCursorOnTheRow_WhenACommitArrivesAndTheTreeStaysDirty_ThenTheRowStaysSelected()
    {
        using var repository = WordCommits(2);
        repository.WriteFile("other.txt", "untracked");
        using var harness = await Harness.LoadAsync(repository);
        harness.Graph.SelectedItem = 0;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectLeadingRowCommand(LeadingRowKind.Uncommitted)));

        // Commits a tracked file only: the untracked one keeps the tree dirty.
        repository.WriteFile("a.txt", "3").Git("commit", "-m", "three", "a.txt");
        await harness.RefreshUntilAsync(() => harness.Session.Graph.Count == 3);

        Assert.Equal(1, harness.Session.Source.LeadingRows);
        Assert.Equal(0, harness.Graph.SelectedItem);
        Assert.Equal(LeadingRowKind.Uncommitted, harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedLeadingRow);
    }

    [Fact]
    public async Task GivenTheRowLeftWhileTheTabWasHidden_WhenTheTabIsShownAgain_ThenTheCursorIsOnHeadAndTheRowForgotten()
    {
        using var repository = WordCommits(2);
        repository.WriteFile("a.txt", "changed");
        using var other = WordCommits(1);
        using var harness = await Harness.LoadAsync(repository);
        harness.Graph.SelectedItem = 0;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectLeadingRowCommand(LeadingRowKind.Uncommitted)));
        var location = await TestGit.Services.Discovery.DiscoverAsync(other.WorkingTreePath, CancellationToken.None);
        harness.Host.Dispatch(new OpenRepositoryCommand(location));
        await harness.Pump.RunUntilAsync(() => !harness.Effects.SessionOf(harness.Host.Workspace.ActiveTabId!.Value)!.IsLoading);

        var clean = new RepositoryStatusSummary(false, 0, 0);
        harness.Host.Dispatch(new TabCommand(harness.TabId, new StatusLoadedCommand(clean)));
        harness.Host.Dispatch(new ActivateTabCommand(harness.TabId));

        var view = harness.Host.Workspace.FindTab(harness.TabId)!.View;
        Assert.Equal(0, harness.Session.Source.LeadingRows);
        Assert.Equal(0, harness.Graph.SelectedItem);
        Assert.Null(view.SelectedLeadingRow);
        Assert.Equal(harness.Session.Graph[0].Id, view.SelectedCommit);
    }

    [Fact]
    public async Task GivenSelectedCommit_WhenTheGraphIsReplacedWithNewCommitsOnTop_ThenTheSameCommitStaysSelected()
    {
        using var repository = WordCommits(3);
        using var harness = await Harness.LoadAsync(repository);
        var selected = harness.Session.Graph[2].Id;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(selected)));
        harness.Graph.SelectedItem = 2;

        var replaced = 0;
        harness.Session.GraphReplaced += () => replaced++;
        repository.Commit("four", new TestFile("a.txt", "4"));
        harness.Effects.Refresh(harness.TabId);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        Assert.Equal(3, harness.Graph.SelectedItem);
        Assert.Equal(selected, harness.Session.Graph[harness.Graph.SelectedItem!.Value].Id);
        Assert.Equal(selected, harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedCommit);
    }

    [Fact]
    public async Task GivenSelectedCommit_WhenTheGraphIsReplaced_ThenTheBinderReportsReplacingOnlyWhileItMovesTheRow()
    {
        using var repository = WordCommits(2);
        using var harness = await Harness.LoadAsync(repository);
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(harness.Session.Graph[1].Id)));
        harness.Graph.SelectedItem = 1;
        Assert.False(harness.Binder.IsReplacing);

        var replaced = 0;
        var replacingDuringMove = false;
        var binder = harness.Binder;
        harness.Graph.ValueChanged += (_, _) => replacingDuringMove |= binder.IsReplacing;
        harness.Session.GraphReplaced += () => replaced++;
        repository.Commit("three", new TestFile("a.txt", "3"));
        harness.Effects.Refresh(harness.TabId);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        Assert.True(replacingDuringMove);
        Assert.False(harness.Binder.IsReplacing);
    }

    [Fact]
    public async Task GivenCursorOnHead_WhenANewCommitArrives_ThenSelectionReplacedReportsTheNewTopCommitOnTheSameRow()
    {
        using var repository = WordCommits(2);
        using var harness = await Harness.LoadAsync(repository);
        var oldTop = harness.Session.Graph[0].Id;
        harness.Graph.SelectedItem = 0;
        var rowEvents = 0;
        harness.Graph.ValueChanged += (_, _) => rowEvents++;

        var shownOnReplace = new List<ObjectId>();
        var effects = harness.Effects;
        var tabId = harness.TabId;
        var graph = harness.Graph;
        harness.Binder.SelectionReplaced += () =>
            shownOnReplace.Add(effects.SessionOf(tabId)!.Graph[graph.SelectedItem!.Value].Id);
        repository.Commit("three", new TestFile("a.txt", "3"));
        harness.Effects.Refresh(harness.TabId);
        await harness.Pump.RunUntilAsync(() => shownOnReplace.Count == 1);

        var newTop = harness.Session.Graph[0].Id;
        Assert.NotEqual(oldTop, newTop);
        Assert.Equal(0, rowEvents);
        Assert.Equal([newTop], shownOnReplace);
    }

    [Fact]
    public async Task GivenSelectedCommit_WhenItDisappearsFromTheGraph_ThenTheNearestRowIsSelectedAndSaved()
    {
        using var repository = WordCommits(3);
        using var harness = await Harness.LoadAsync(repository);
        var selected = harness.Session.Graph[0].Id;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(selected)));
        harness.Graph.SelectedItem = 0;

        var replaced = 0;
        harness.Session.GraphReplaced += () => replaced++;
        repository.Git("reset", "--hard", "HEAD~1");
        harness.Effects.Refresh(harness.TabId);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        var current = harness.Session.Graph[harness.Graph.SelectedItem!.Value].Id;
        Assert.NotEqual(selected, current);
        Assert.Equal(current, harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedCommit);
    }

    [Fact]
    public async Task GivenScrolledList_WhenCommitsArriveOnTop_ThenSelectionKeepsItsScreenRow()
    {
        using var repository = NumberedCommits(30);

        using var harness = await Harness.LoadAsync(repository);
        var selected = harness.Session.Graph[15].Id;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(selected)));
        harness.Graph.SelectedItem = 15;
        harness.Graph.Viewport = harness.Graph.Viewport with { Y = 10 };
        var rowBefore = 15 - harness.Graph.Viewport.Y;
        var replaced = 0;
        harness.Session.GraphReplaced += () => replaced++;

        repository.Commit("new", new TestFile("a.txt", "new"));
        harness.Effects.Refresh(harness.TabId);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        Assert.Equal(16, harness.Graph.SelectedItem);
        Assert.Equal(rowBefore, harness.Graph.SelectedItem - harness.Graph.Viewport.Y);
    }

    [Fact]
    public async Task GivenSelectedCommit_WhenTheTabSwitchesWorktree_ThenTheNewSessionIsShownAndTheCommitStaysSelected()
    {
        using var repository = TestRepositories.WithWorktree(out var worktreePath);
        using var harness = await Harness.LoadAsync(repository);
        var before = harness.Session;
        var selected = before.Graph[1].Id;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(selected)));
        harness.Graph.SelectedItem = 1;
        var location = await TestGit.Services.Discovery.DiscoverAsync(worktreePath, CancellationToken.None);

        harness.Host.Dispatch(new SwitchWorktreeCommand(harness.TabId, location));
        await harness.Pump.RunUntilAsync(() => !harness.Session.IsLoading);

        Assert.NotSame(before, harness.Session);
        Assert.Same(harness.Session.Source, harness.Graph.Source);
        Assert.Equal(selected, harness.Session.Graph[harness.Graph.SelectedItem!.Value].Id);
        Assert.Equal(selected, harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedCommit);
        Assert.Equal(worktreePath, harness.Host.Workspace.FindTab(harness.TabId)!.Location.RootPath);
    }

    [Fact]
    public async Task GivenCursorOnHead_WhenACommitArrivesOnTop_ThenTheCursorFollowsTheNewHeadAndSavesIt()
    {
        using var repository = NumberedCommits(30);

        using var harness = await Harness.LoadAsync(repository);
        harness.Graph.SelectedItem = 0;
        var replaced = 0;
        harness.Session.GraphReplaced += () => replaced++;

        repository.Commit("new", new TestFile("a.txt", "new"));
        harness.Effects.Refresh(harness.TabId);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        var view = harness.Host.Workspace.FindTab(harness.TabId)!.View;
        Assert.Equal(0, harness.Graph.SelectedItem);
        Assert.Equal(0, harness.Graph.Viewport.Y);
        Assert.Equal("new", harness.Session.Graph[0].Subject);
        Assert.Equal(harness.Session.Graph[0].Id, view.SelectedCommit);
        Assert.Equal(0, view.ScrollOffset);
    }

    [Fact]
    public async Task GivenCursorDeepInHistory_WhenAFetchBringsNewCommits_ThenTheListScrollsToTheTopAndTheSelectedCommitStays()
    {
        using var repository = NumberedCommits(30);
        using var harness = await Harness.LoadAsync(repository);
        var selected = harness.Session.Graph[20].Id;
        harness.Graph.SelectedItem = 20;
        harness.Graph.Viewport = harness.Graph.Viewport with { Y = 15 };
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(selected)));
        var replaced = 0;
        harness.Session.GraphReplaced += () => replaced++;

        repository.Commit("new", new TestFile("a.txt", "new"));
        harness.Effects.Refresh(harness.TabId, false, true);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        var view = harness.Host.Workspace.FindTab(harness.TabId)!.View;
        Assert.Equal(21, harness.Graph.SelectedItem);
        Assert.Equal(0, harness.Graph.Viewport.Y);
        Assert.Equal(selected, view.SelectedCommit);
        Assert.Equal(0, view.ScrollOffset);
    }

    [Fact]
    public async Task GivenCursorDeepInHistory_WhenAFetchBringsNoNewCommits_ThenTheScrollPositionAndSelectionStay()
    {
        using var repository = NumberedCommits(30);
        using var harness = await Harness.LoadAsync(repository);
        var selected = harness.Session.Graph[20].Id;
        harness.Graph.SelectedItem = 20;
        harness.Graph.Viewport = harness.Graph.Viewport with { Y = 15 };
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(selected)));
        var replaced = 0;
        harness.Session.GraphReplaced += () => replaced++;

        harness.Effects.Refresh(harness.TabId, false, true);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        Assert.Equal(20, harness.Graph.SelectedItem);
        Assert.Equal(15, harness.Graph.Viewport.Y);
        Assert.Equal(selected, harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedCommit);
    }

    [Fact]
    public async Task GivenCursorDeepInHistory_WhenOtherRefreshBringsNewCommits_ThenTheCursorStaysOnItsCommit()
    {
        using var repository = NumberedCommits(30);
        using var harness = await Harness.LoadAsync(repository);
        var selected = harness.Session.Graph[20].Id;
        harness.Graph.SelectedItem = 20;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(selected)));
        var replaced = 0;
        harness.Session.GraphReplaced += () => replaced++;

        repository.Commit("new", new TestFile("a.txt", "new"));
        harness.Effects.Refresh(harness.TabId);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        Assert.Equal(selected, harness.Session.Graph[harness.Graph.SelectedItem!.Value].Id);
    }

    [Fact]
    public async Task GivenCursorOnHeadScrolledDown_WhenACommitArrivesOnTop_ThenTheListScrollsBackToTheTop()
    {
        using var repository = NumberedCommits(30, 12);
        using var harness = await Harness.LoadAsync(repository);
        Assert.Equal(12, harness.Session.Graph.HeadIndex());
        harness.Graph.SelectedItem = 12;
        harness.Graph.Viewport = harness.Graph.Viewport with { Y = 10 };
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(harness.Session.Graph[12].Id)));
        var replaced = 0;
        harness.Session.GraphReplaced += () => replaced++;

        repository.Commit("new", new TestFile("a.txt", "new"));
        harness.Effects.Refresh(harness.TabId);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        Assert.Equal(harness.Session.Graph.HeadIndex(), harness.Graph.SelectedItem);
        Assert.Equal(0, harness.Graph.Viewport.Y);
        Assert.Equal(
            harness.Session.Graph[harness.Graph.SelectedItem!.Value].Id,
            harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedCommit);
    }

    [Fact]
    public async Task GivenSavedDeepSelection_WhenTheTabOpens_ThenTheCursorIsOnHeadAtTheTop()
    {
        using var repository = NumberedCommits(30);

        var deep = repository.Git("rev-parse", "HEAD~20").Trim();
        using var harness = await Harness.LoadAsync(repository, deep, 15);

        var view = harness.Host.Workspace.FindTab(harness.TabId)!.View;
        Assert.Equal(0, harness.Graph.SelectedItem);
        Assert.Equal(0, harness.Graph.Viewport.Y);
        Assert.Equal(harness.Session.Graph[0].Id, view.SelectedCommit);
        Assert.Equal(0, view.ScrollOffset);
    }

    [Fact]
    public async Task GivenDetachedHeadBelowTheNewestCommit_WhenTheTabOpens_ThenTheCursorIsOnTheDetachedHead()
    {
        using var repository = NumberedCommits(8);
        var head = repository.Git("rev-parse", "HEAD~3").Trim();
        repository.Git("checkout", "--detach", head);
        repository.Git("branch", "-f", "other", "main");
        using var harness = await Harness.LoadAsync(repository, null, 0);

        var selected = harness.Session.Graph[harness.Graph.SelectedItem!.Value];
        Assert.Equal(harness.Session.Graph.HeadIndex(), harness.Graph.SelectedItem);
        Assert.Equal(head, selected.Id.ToString());
        Assert.Equal(selected.Id, harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedCommit);
    }

    [Fact]
    public async Task GivenTabShownBefore_WhenAnotherTabIsShownAndThisOneAgain_ThenItKeepsItsOwnSelection()
    {
        using var first = NumberedCommits(10);
        using var second = TestRepository.FromTemplate(
            "graph-tab-binder-other-10",
            () => BuildNumbered(10, "other", "b.txt"));

        using var harness = await Harness.LoadAsync(first);
        var deep = harness.Session.Graph[6].Id;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(deep)));
        harness.Graph.SelectedItem = 6;
        var location = await TestGit.Services.Discovery.DiscoverAsync(second.WorkingTreePath, CancellationToken.None);

        harness.Host.Dispatch(new OpenRepositoryCommand(location));
        var otherId = harness.Host.Workspace.ActiveTabId!.Value;
        await harness.Pump.RunUntilAsync(() => harness.Effects.SessionOf(otherId) is { IsLoading: false });
        Assert.NotEqual(harness.TabId, otherId);
        harness.Host.Dispatch(new ActivateTabCommand(harness.TabId));

        Assert.Equal(6, harness.Graph.SelectedItem);
        Assert.Equal(deep, harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedCommit);
    }

    [Fact]
    public async Task GivenCursorOnTheNewestCommitAboveHead_WhenACommitArrives_ThenTheCursorStaysOnItsCommit()
    {
        using var repository = NumberedCommits(6, 3);
        using var harness = await Harness.LoadAsync(repository);
        var newest = harness.Session.Graph[0].Id;
        harness.Graph.SelectedItem = 0;
        harness.Host.Dispatch(new TabCommand(harness.TabId, new SelectCommitCommand(newest)));
        var replaced = 0;
        harness.Session.GraphReplaced += () => replaced++;

        repository.Commit("new", new TestFile("a.txt", "new"));
        harness.Effects.Refresh(harness.TabId);
        await harness.Pump.RunUntilAsync(() => replaced == 1);

        Assert.Equal(newest, harness.Session.Graph[harness.Graph.SelectedItem!.Value].Id);
        Assert.Equal(newest, harness.Host.Workspace.FindTab(harness.TabId)!.View.SelectedCommit);
    }

    // The repositories are built with git once per process and copied (TestRepository.FromTemplate, #1409).
    // Commits "one", "two", "three" rewriting a.txt.
    private static TestRepository WordCommits(int count) => TestRepository.FromTemplate(
        $"graph-tab-binder-words-{count}",
        () => BuildWords(count));

    // Commits "commit 0" and on, rewriting a.txt; a detachedBy above 0 checks out that many commits below the tip.
    private static TestRepository NumberedCommits(int count, int detachedBy = 0) => TestRepository.FromTemplate(
        $"graph-tab-binder-numbered-{count}-{detachedBy}",
        () => BuildNumbered(count, "commit", "a.txt", detachedBy));

    private static TestRepository BuildWords(int count)
    {
        // Only the first three counts have a word.
        string[] words = ["one", "two", "three"];
        var repository = TestRepository.Create();
        for (var index = 0; index < count; index++)
        {
            repository.Commit(words[index], new TestFile("a.txt", (index + 1).ToString()));
        }

        return repository;
    }

    private static TestRepository BuildNumbered(int count, string subject, string file, int detachedBy = 0)
    {
        var repository = TestRepository.Create();
        for (var index = 0; index < count; index++)
        {
            repository.Commit($"{subject} {index}", new TestFile(file, index.ToString()));
        }

        if (detachedBy > 0)
        {
            repository.Git("checkout", "--detach", $"HEAD~{detachedBy}");
        }

        return repository;
    }

    private sealed class Harness : IDisposable
    {
        private Harness(
            Dispatcher host,
            EffectRunner<TerminalTabSession> effects,
            TabId tabId,
            ListView graph,
            UiPump pump,
            GraphTabBinder binder)
        {
            Pump = pump;
            Host = host;
            Effects = effects;
            TabId = tabId;
            Graph = graph;
            Binder = binder;
        }

        public UiPump Pump { get; }

        public Dispatcher Host { get; }

        public EffectRunner<TerminalTabSession> Effects { get; }

        public TabId TabId { get; }

        public ListView Graph { get; }

        public GraphTabBinder Binder { get; }

        public TerminalTabSession Session => Effects.SessionOf(TabId)!;

        public static Task<Harness> LoadAsync(TestRepository repository) => LoadAsync(repository, null, 0);

        public static async Task<Harness> LoadAsync(TestRepository repository, string? savedCommit, int savedScroll)
        {
            var location = await TestGit.Services.Discovery.DiscoverAsync(repository.WorkingTreePath, CancellationToken.None);
            var update = WorkspaceReducer.Reduce(Workspace.Empty, new OpenRepositoryCommand(location));
            var tabId = update.Workspace.Tabs[0].Id;
            var pump = new UiPump(TestContext.Current.CancellationToken);
            var host = new Dispatcher(AppState.Empty);
            var registry = new TabSessionRegistry<TerminalTabSession>();
            var statuses = new StatusReporter(new Dispatcher(AppState.Empty));
            var effects = new EffectRunner<TerminalTabSession>(
                TestGit.Services,
                host,
                pump,
                new TerminalTabSessionFactory(GraphGlyphSet.Unicode),
                new EffectRunnerOptions<TerminalTabSession>
                {
                    Statuses = statuses,
                    Sessions = registry,
                    // Only the refreshes a test asks for: a poll that reloads first would take the new commits unnoticed.
                    Poll = new PollOptions(TimeSpan.FromHours(1), TimeSpan.FromHours(1), TimeSpan.FromHours(1), 1),
                });
            var graph = new ListView { Width = 40, Height = 10 };
            var binder = new GraphTabBinder(
                host,
                registry,
                new FakePaneLists(graph),
                new GraphListSource(new CommitGraph(), GraphGlyphSet.Unicode),
                new FakePaneChrome(new ScreenSize(80, 24)));
            host.Changed += binder.Sync;
            host.Restore(update);
            if (savedCommit is not null && ObjectId.TryParse(savedCommit, out var saved))
            {
                host.Dispatch(new TabCommand(tabId, new SelectCommitCommand(saved)));
                host.Dispatch(new TabCommand(tabId, new ScrollToCommand(savedScroll)));
            }

            binder.Sync();
            var harness = new Harness(host, effects, tabId, graph, pump, binder);
            await pump.RunUntilAsync(() => !harness.Session.IsLoading);

            // The load has already set the status, so that does not say whether the tab's baseline refresh has run: it may still
            // read the repository, and a commit made meanwhile would be reloaded by it without the fetch's scroll. A manual
            // refresh queues behind it, so its "refreshed" message means no refresh is in flight any more.
            Assert.True(harness.Effects.Refresh(tabId));
            await pump.RunUntilAsync(() => statuses.Log.Latest?.Text.Contains("refreshed", StringComparison.Ordinal) == true);

            return harness;
        }

        public async Task RefreshUntilAsync(Func<bool> condition)
        {
            Effects.Refresh(TabId);
            await Pump.RunUntilAsync(condition);
        }

        public void Dispose() => Effects.Dispose();
    }
}
