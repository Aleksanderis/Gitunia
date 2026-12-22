using Gitunia.Core.Integration;
using Gitunia.Git.Merge;
using Gitunia.Core.Conflicts;
using Gitunia.Core.Stash;
using Gitunia.Core.Status;
using Gitunia.Core.Sync;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;
using Xunit;
using static Gitunia.Tui.Tests.Rendering.WorkingTree.WorkingTreeEntries;

namespace Gitunia.Core.Tests.Conflicts;

// Which results ask for a look at the working tree, so the dialog is only raised for conflicts an action brought.
public class ConflictOfferWatchTests
{
    [Theory]
    [InlineData(MergeMode.Squash, false)]
    [InlineData(MergeMode.Default, true)]
    public void GivenAMerge_WhenItStarts_ThenOnlyASquashIsNotWatched(MergeMode mode, bool isWatched)
    {
        var (state, tab, location) = Opened();
        var merge = new MergeBranchEffect(tab, location, "main", new MergeTarget("t", "t"), mode);

        var started = ConflictOfferWatch.Apply(new StashPushRequested(tab, false), new AppUpdate(state, [merge]));

        Assert.Equal(isWatched, started.State.Workspace.FindTab(tab)!.MayLeaveConflicts is not null);
    }

    [Fact]
    public void GivenAPullOnACleanTab_WhenItsResultArrives_ThenTheConflictsAreChecked()
    {
        var (state, tab, location) = Opened();
        var started = ConflictOfferWatch.Apply(
            new StashPushRequested(tab, false),
            new AppUpdate(state, [new PullEffect(tab, location)]));

        var done = ConflictOfferWatch.Apply(Pulled(tab), new AppUpdate(started.State, []));

        Assert.Equal(new CheckConflictsLeftEffect(tab), Assert.Single(done.Effects));
        Assert.Null(done.State.Workspace.FindTab(tab)!.MayLeaveConflicts);
    }

    [Fact]
    public void GivenConflictsThatWereThereBefore_WhenAResultArrives_ThenNothingIsChecked()
    {
        var (state, tab, location) = Opened(Conflict("c.txt"));
        var started = ConflictOfferWatch.Apply(
            new StashPushRequested(tab, false),
            new AppUpdate(state, [new PullEffect(tab, location)]));

        var done = ConflictOfferWatch.Apply(Pulled(tab), new AppUpdate(started.State, []));

        Assert.Empty(done.Effects);
    }

    [Fact]
    public void GivenAPullThatStillRuns_WhenAnotherActionEnds_ThenTheMarkWaitsForThePull()
    {
        var (state, tab, location) = Opened();
        var started = ConflictOfferWatch.Apply(
            new StashPushRequested(tab, false),
            new AppUpdate(state, [new PullEffect(tab, location)]));

        var other = ConflictOfferWatch.Apply(Result(tab), new AppUpdate(started.State, []));
        var pulled = ConflictOfferWatch.Apply(Pulled(tab), new AppUpdate(other.State, []));

        Assert.Empty(other.Effects);
        Assert.Single(pulled.Effects);
    }

    [Fact]
    public void GivenAResultWithoutAStartedAction_WhenItArrives_ThenNothingIsChecked()
    {
        var (state, tab, _) = Opened();

        var done = ConflictOfferWatch.Apply(Result(tab), new AppUpdate(state, []));

        Assert.Empty(done.Effects);
    }

    private static SyncSucceeded Pulled(TabId tab) => new(tab, "done");

    private static StashOperationSucceeded Result(TabId tab) => new(tab, "done", StatusSeverity.Info);

    private static Opening Opened(params StatusEntry[] entries)
    {
        var root = Path.Combine(Path.GetTempPath(), "gitunia-conflict-watch-tests", "alpha");
        var gitDirectory = Path.Combine(root, ".git");
        var location = new RepositoryLocation(root, gitDirectory, gitDirectory, false, false);
        var state = AppReducer.Reduce(AppState.Empty, new OpenRepositoryCommand(location)).State;
        var tab = state.Workspace.Tabs[0].Id;
        state = AppReducer.Reduce(state, new TabCommand(tab, new WorkingTreeLoadedCommand(Snapshot(entries)))).State;

        return new Opening(state, tab, location);
    }

    private sealed record Opening(AppState State, TabId Tab, RepositoryLocation Location);
}
