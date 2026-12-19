using System.Collections.Immutable;
using Gitunia.Core.Branches;
using Gitunia.Core.Clipboard;
using Gitunia.Core.Effects;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Tests.Keymap;
using Gitunia.Core.Prompts;
using Gitunia.Core.Sidebar;
using Xunit;
using static Gitunia.Core.Tests.Branches.BranchTestData;

namespace Gitunia.Core.Tests.Branches;

[Trait("Os", "Independent")]
public class BranchCopyNameReducerTests
{
    private static readonly BranchTarget OnMain = new(null, null, Main);

    [Fact]
    public void GivenOneBranchOnTheCommit_WhenCopyingItsName_ThenExactlyTheNameIsCopied()
    {
        var copy = Copied(Reduce(new BranchCopyNameRequested(Tab, OnMain), MainAndTopic()));

        Assert.Equal("main", copy.Text);
        Assert.Equal("branch name main", copy.Description);
    }

    [Fact]
    public void GivenALocalBranchAndItsRemoteTwin_WhenCopyingTheName_ThenTheLocalNameIsCopied()
    {
        var refs = Refs(Local("main", Main), Remote("origin/main", Main));

        Assert.Equal("main", Copied(Reduce(new BranchCopyNameRequested(Tab, OnMain), refs)).Text);
    }

    [Fact]
    public void GivenOnlyARemoteBranchWhoseLocalTwinIsElsewhere_WhenCopying_ThenTheRemoteNameIsCopied()
    {
        var refs = Refs(Local("main", Topic), Remote("origin/main", Main));

        Assert.Equal("origin/main", Copied(Reduce(new BranchCopyNameRequested(Tab, OnMain), refs)).Text);
    }

    [Fact]
    public void GivenSeveralBranchesOnTheCommit_WhenPickingOne_ThenThatNameIsCopied()
    {
        var refs = Refs(Local("main", Main), Remote("origin/other", Main), Local("fix", Main), Tag("v1", Main));

        var prompt = Assert.Single(Reduce(new BranchCopyNameRequested(Tab, OnMain), refs).OfType<ShowPromptEffect>());
        var answer = prompt.Request.OnAccepted.Answered(new PromptAnswer(string.Empty, "origin/other"));
        var copy = Copied(Reduce(Assert.IsType<BranchCopyNameChosen>(answer), refs));

        Assert.Equal(["main", "fix", "origin/other"], prompt.Request.Choices!.Value.Select(choice => choice.Value));
        Assert.Equal("origin/other", copy.Text);
    }

    [Fact]
    public void GivenNoBranchOnTheCommit_WhenCopying_ThenNothingIsCopiedAndTheStatusSaysWhy()
    {
        var refs = Refs(Local("main", Topic), Tag("v1", Main));

        var effects = Reduce(new BranchCopyNameRequested(Tab, OnMain), refs);

        Assert.StartsWith("No branch on this commit", Warning(effects), StringComparison.Ordinal);
    }

    [Fact]
    public void GivenARunningBranchOperation_WhenCopying_ThenTheNameIsStillCopied()
    {
        var copy = Copied(Reduce(new BranchCopyNameRequested(Tab, OnMain), MainAndTopic(), busy: true));

        Assert.Equal("main", copy.Text);
    }

    [Fact]
    public void GivenASidebarRemoteRow_WhenCopying_ThenItsNameIsCopied()
    {
        var target = new BranchTarget(SidebarRowKind.RemoteBranch, "origin/topic", Topic);

        Assert.Equal("origin/topic", Copied(Reduce(new BranchCopyNameRequested(Tab, target), MainAndTopic())).Text);
    }

    [Fact]
    public void GivenNoSelectedCommit_WhenCopying_ThenNothingIsCopied()
    {
        var target = new BranchTarget(null, null, null);

        var effects = Reduce(new BranchCopyNameRequested(Tab, target), MainAndTopic());

        Assert.StartsWith("Select a branch or a graph commit", Warning(effects), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<space>by", "branch.copy-name")]
    [InlineData("y", "graph.copy-hash")]
    public void GivenTheDefaultKeymap_WhenPressingACopyKeyInTheGraph_ThenItsActionRuns(string keys, string action)
    {
        var feeder = new KeyFeeder(new KeymapEngine(DefaultKeymap.Create()));

        Assert.Equal(new ActionId(action), feeder.Feed(keys).Action);
    }

    private static CopyToClipboardEffect Copied(ImmutableArray<AppEffect> effects) =>
        Assert.IsType<CopyToClipboardEffect>(Assert.Single(effects));
}
