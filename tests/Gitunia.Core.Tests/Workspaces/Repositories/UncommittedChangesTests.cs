using Gitunia.Core.Graph;
using Gitunia.Core.Keymap;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.Refs.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;
using Xunit;

namespace Gitunia.Core.Tests.Workspaces.Repositories;

[Trait("Os", "Independent")]
public class UncommittedChangesTests
{
    [Fact]
    public void GivenStagedUnstagedUntrackedAndConflictedFiles_WhenCounting_ThenEachSideCountsItsFiles()
    {
        var tab = Loaded(
            Entry("both.txt", FileChangeKind.Modified, FileChangeKind.Modified),
            Entry("staged.txt", FileChangeKind.Added, FileChangeKind.Unmodified),
            Entry("u.txt", FileChangeKind.Unmodified, FileChangeKind.Unmodified, StatusEntryKind.Untracked),
            Entry("c.txt", FileChangeKind.Modified, FileChangeKind.Modified, StatusEntryKind.Unmerged));

        Assert.Equal(new UncommittedChanges(2, 2, 1), UncommittedChanges.Of(tab));
    }

    [Fact]
    public void GivenOnlyIgnoredFiles_WhenCounting_ThenThereIsNoRow()
    {
        var tab = Loaded(Entry("i.txt", FileChangeKind.Unmodified, FileChangeKind.Unmodified, StatusEntryKind.Ignored));

        Assert.Null(UncommittedChanges.Of(tab));
    }

    [Fact]
    public void GivenACleanOrUnreadTree_WhenCounting_ThenThereIsNoRow()
    {
        Assert.Null(UncommittedChanges.Of(Loaded()));
        Assert.Null(UncommittedChanges.Of(Tab()));
    }

    [Fact]
    public void GivenAMissingRepositoryOrANewerCleanSummary_WhenCounting_ThenThereIsNoRow()
    {
        var dirty = Loaded(Entry("a.txt", FileChangeKind.Unmodified, FileChangeKind.Modified));

        Assert.Null(UncommittedChanges.Of(dirty with { IsMissing = true }));
        Assert.Null(UncommittedChanges.Of(dirty with { Status = new RepositoryStatusSummary(false, 0, 0) }));
    }

    [Fact]
    public void GivenTheCursorOnTheRow_WhenACommitIsSelectedAgain_ThenTheTabForgetsTheRow()
    {
        var commit = Commit();
        var onRow = RepositoryReducer.Reduce(Tab(), new SelectLeadingRowCommand(LeadingRowKind.Uncommitted));

        var onCommit = RepositoryReducer.Reduce(onRow, new SelectCommitCommand(commit));

        Assert.Equal(LeadingRowKind.Uncommitted, onRow.View.SelectedLeadingRow);
        Assert.Null(onCommit.View.SelectedLeadingRow);
        Assert.Equal(commit, onCommit.View.SelectedCommit);
    }

    [Fact]
    public void GivenTheRow_WhenAskingWhatOpensIt_ThenEnterAndTheMouseDoubleClickDo()
    {
        Assert.True(LeadingRow.Opens(ActionIds.GraphOpenDetails));
        Assert.True(LeadingRow.Opens(ActionIds.MenuOpenForRow));
        Assert.False(LeadingRow.Opens(ActionIds.ListDown));
    }

    [Fact]
    public void GivenEveryActionOfACommitRowMenu_WhenOnTheRow_ThenItIsRefusedOrOpensTheChangesView()
    {
        var unhandled = Core.Overlays.RowActions.OfGraphRowFor(true, true)
            .Where(action => !LeadingRow.Refuses(action) && !LeadingRow.Opens(action));

        Assert.Empty(unhandled);
    }

    private static ObjectId Commit()
    {
        Assert.True(ObjectId.TryParse(new string('a', 40), out var commit));

        return commit;
    }

    private static StatusEntry Entry(
        string path,
        FileChangeKind index,
        FileChangeKind worktree,
        StatusEntryKind kind = StatusEntryKind.Ordinary) =>
        new(kind, path, null, index, worktree, null, ConflictKind.None, null);

    private static RepositoryState Tab() =>
        RepositoryState.Create(new TabId(1), new RepositoryLocation("root", "git", "git", false, false));

    private static RepositoryState Loaded(params StatusEntry[] entries)
    {
        var branch = new StatusBranch(new HeadState(HeadKind.Branch, "main", null), null, null, null);
        var snapshot = new StatusSnapshot(branch, [.. entries], []);

        return RepositoryReducer.Reduce(Tab(), new WorkingTreeLoadedCommand(snapshot));
    }
}
