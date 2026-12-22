using Gitunia.Core.Graph;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;
using Xunit;
using static Gitunia.Tui.Tests.Rendering.WorkingTree.WorkingTreeEntries;

namespace Gitunia.Core.Tests.Graph;

[Trait("Os", "Independent")]
public class GraphLeadingRowsTests
{
    [Fact]
    public void GivenOnlyConflicts_WhenListingTheRows_ThenThereIsNoUncommittedRow()
    {
        var rows = Rows(true, Conflict("c.txt"), Conflict("d.txt"));

        Assert.Equal((2, 1), (rows.Conflicted, rows.Count));
        Assert.Equal(LeadingRowKind.Conflicts, rows.KindAt(0));
        Assert.Null(rows.KindAt(1));
        Assert.Equal(-1, rows.ItemOf(LeadingRowKind.Uncommitted));
    }

    [Fact]
    public void GivenConflictsAndOtherChanges_WhenListingTheRows_ThenTheConflictsRowIsOnTop()
    {
        var rows = Rows(true, Conflict("c.txt"), Modified("a.txt"));

        Assert.Equal(LeadingRowKind.Conflicts, rows.KindAt(0));
        Assert.Equal(LeadingRowKind.Uncommitted, rows.KindAt(1));
        Assert.Equal((0, 1), (rows.ItemOf(LeadingRowKind.Conflicts), rows.ItemOf(LeadingRowKind.Uncommitted)));
    }

    [Fact]
    public void GivenTheUncommittedRowTurnedOff_WhenListingTheRows_ThenTheConflictsRowStays()
    {
        var rows = Rows(false, Conflict("c.txt"), Modified("a.txt"));

        Assert.Equal((1, LeadingRowKind.Conflicts), (rows.Count, rows.KindAt(0)!.Value));
    }

    [Fact]
    public void GivenOtherChangesOnly_WhenListingTheRows_ThenThereIsNoConflictsRow()
    {
        var rows = Rows(true, Modified("a.txt"));

        Assert.Equal((1, LeadingRowKind.Uncommitted), (rows.Count, rows.KindAt(0)!.Value));
        Assert.Equal(-1, rows.ItemOf(LeadingRowKind.Conflicts));
    }

    [Fact]
    public void GivenACleanTree_WhenListingTheRows_ThenThereIsNone() =>
        Assert.Equal(GraphLeadingRows.None, Rows(true));

    [Theory]
    [InlineData(LeadingRowKind.Conflicts, "The conflicts row is not a commit: select a commit first")]
    [InlineData(LeadingRowKind.Uncommitted, "Uncommitted changes is not a commit: select a commit first")]
    public void GivenARow_WhenACommitActionIsRefused_ThenTheTextNamesTheRow(LeadingRowKind kind, string expected) =>
        Assert.Equal(expected, LeadingRow.Refusal(kind));

    private static GraphLeadingRows Rows(bool showsUncommitted, params StatusEntry[] entries)
    {
        var location = new RepositoryLocation("root", "git", "git", false, false);
        var tab = RepositoryState.Create(new TabId(1), location) with { WorkingTree = Tree(entries) };

        return GraphLeadingRows.Of(tab, showsUncommitted);
    }
}
