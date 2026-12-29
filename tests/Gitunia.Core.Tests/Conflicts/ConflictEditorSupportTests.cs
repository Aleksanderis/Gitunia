using Gitunia.Core.Conflicts;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.Refs.Models;
using Gitunia.Git.Status.Models;
using Xunit;

namespace Gitunia.Core.Tests.Conflicts;

[Trait("Os", "Independent")]
public class ConflictEditorSupportTests
{
    [Theory]
    [InlineData(ConflictKind.BothModified, true)]
    [InlineData(ConflictKind.BothAdded, true)]
    [InlineData(ConflictKind.DeletedByUs, false)]
    [InlineData(ConflictKind.DeletedByThem, false)]
    [InlineData(ConflictKind.BothDeleted, false)]
    [InlineData(ConflictKind.AddedByUs, false)]
    [InlineData(ConflictKind.AddedByThem, false)]
    public void GivenAConflictKind_WhenAsking_ThenOnlyBothModifiedAndBothAddedOpen(ConflictKind kind, bool opens)
    {
        Assert.Equal(opens, ConflictEditorSupport.CanOpen(kind));
    }

    [Fact]
    public void GivenOnlyDeleteModifyConflicts_WhenAskingIfAnyIsResolvedHere_ThenYes()
    {
        var tree = Tree(Entry("a.txt", ConflictKind.DeletedByThem), Entry("b.txt", ConflictKind.DeletedByUs));

        Assert.True(ConflictEditorSupport.AnyCanResolve(tree));
    }

    [Theory]
    [InlineData(ConflictKind.DeletedByUs, true)]
    [InlineData(ConflictKind.DeletedByThem, true)]
    [InlineData(ConflictKind.BothDeleted, true)]
    [InlineData(ConflictKind.AddedByUs, true)]
    [InlineData(ConflictKind.AddedByThem, true)]
    [InlineData(ConflictKind.BothModified, false)]
    [InlineData(ConflictKind.BothAdded, false)]
    public void GivenAConflictKind_WhenAskingIfItIsSettled_ThenOnlyFilesASideDoesNotHaveAre(
        ConflictKind kind,
        bool settles)
    {
        Assert.Equal(settles, ConflictEditorSupport.CanSettle(Entry("a.txt", kind)));
    }

    [Fact]
    public void GivenADeletedSubmodule_WhenAskingIfAnyIsResolvedHere_ThenNo()
    {
        var state = new SubmoduleState(false, false, false);
        var submodule = Entry("lib", ConflictKind.DeletedByUs) with { Submodule = state };

        Assert.False(ConflictEditorSupport.AnyCanResolve(Tree(submodule)));
    }

    [Fact]
    public void GivenNoWorkingTree_WhenAskingIfAnyIsResolvedHere_ThenNo()
    {
        Assert.False(ConflictEditorSupport.AnyCanResolve(null));
    }

    [Theory]
    [InlineData(ConflictKind.DeletedByUs, "delete/modify")]
    [InlineData(ConflictKind.DeletedByThem, "delete/modify")]
    public void GivenARefusedKind_WhenWordingTheRefusal_ThenItNamesTheKind(ConflictKind kind, string expected)
    {
        Assert.Contains(expected, ConflictEditorSupport.Refusal(kind), StringComparison.Ordinal);
    }

    private static StatusEntry Entry(string path, ConflictKind conflict) => new(
        StatusEntryKind.Unmerged,
        path,
        null,
        FileChangeKind.Unmodified,
        FileChangeKind.Modified,
        null,
        conflict,
        null);

    private static WorkingTreeState Tree(params StatusEntry[] entries)
    {
        var head = new HeadState(HeadKind.Branch, "main", null);
        var snapshot = new StatusSnapshot(new StatusBranch(head, null, null, null), entries, []);

        return new WorkingTreeState(snapshot, null);
    }
}
