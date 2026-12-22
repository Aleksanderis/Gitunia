using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Xunit;

namespace Gitunia.Core.Tests.Keymap;

// Vim's rule (#1531): in a viewer or editor of file contents h and l scroll sideways and 0 returns to the first
// column; where h and l mean something else the view is not a content view.
[Trait("Os", "Independent")]
public sealed class SidewaysScrollKeysTests
{
    private static KeyFeeder Feeder(string view) => new(new KeymapEngine(DefaultKeymap.Create()), view);

    [Theory]
    [InlineData(DefaultKeymap.DiffView)]
    [InlineData(DefaultKeymap.WorkingUnstagedDiffView)]
    [InlineData(DefaultKeymap.WorkingStagedDiffView)]
    [InlineData(DefaultKeymap.FileHistoryView)]
    public void GivenADiffView_WhenPressingHLAndZero_ThenTheTextScrollsSidewaysAndZhZlAreAliases(string view)
    {
        Assert.Equal(ActionIds.DiffScrollLeft, Feeder(view).Feed("h").Action);
        Assert.Equal(ActionIds.DiffScrollRight, Feeder(view).Feed("l").Action);
        Assert.Equal(ActionIds.DiffScrollHome, Feeder(view).Feed("0").Action);
        Assert.Equal(ActionIds.DiffScrollLeft, Feeder(view).Feed("zh").Action);
        Assert.Equal(ActionIds.DiffScrollRight, Feeder(view).Feed("zl").Action);
    }

    [Fact]
    public void GivenTheBlameView_WhenPressingHLAndZero_ThenTheCodeScrollsAndHIsNoLongerBack()
    {
        Assert.Equal(ActionIds.BlameScrollLeft, Feeder(DefaultKeymap.BlameView).Feed("h").Action);
        Assert.Equal(ActionIds.BlameScrollRight, Feeder(DefaultKeymap.BlameView).Feed("l").Action);
        Assert.Equal(ActionIds.BlameScrollHome, Feeder(DefaultKeymap.BlameView).Feed("0").Action);
        Assert.Equal(ActionIds.BlameScrollLeft, Feeder(DefaultKeymap.BlameView).Feed("zh").Action);
        Assert.Equal(ActionIds.BlameScrollRight, Feeder(DefaultKeymap.BlameView).Feed("zl").Action);
    }

    [Theory]
    [InlineData(DefaultKeymap.BlameView)]
    [InlineData(DefaultKeymap.FileHistoryView)]
    public void GivenBlameOrFileHistory_WhenPressingEscAndH_ThenEscIsBackAndHIsNot(string view)
    {
        Assert.Equal(ActionIds.NavigateBack, Feeder(view).Feed(new KeyEvent(KeyNames.Escape)).Action);
        Assert.NotEqual(ActionIds.NavigateBack, Feeder(view).Feed("h").Action);
    }

    [Fact]
    public void GivenTheConflictVersionPanes_WhenPressingH_ThenItIsNotBack()
    {
        Assert.NotEqual(ActionIds.NavigateBack, Feeder(DefaultKeymap.ConflictSideView).Feed("h").Action);
    }

    [Fact]
    public void GivenTheConflictVersionPanes_WhenPressingHLAndZero_ThenThePanesScroll()
    {
        Assert.Equal(ActionIds.ConflictEditorScrollLeft, Feeder(DefaultKeymap.ConflictSideView).Feed("h").Action);
        Assert.Equal(ActionIds.ConflictEditorScrollRight, Feeder(DefaultKeymap.ConflictSideView).Feed("l").Action);
        Assert.Equal(ActionIds.ConflictEditorScrollHome, Feeder(DefaultKeymap.ConflictSideView).Feed("0").Action);
        Assert.Equal(ActionIds.ConflictEditorScrollLeft, Feeder(DefaultKeymap.ConflictSideView).Feed("zh").Action);
        Assert.Equal(ActionIds.ConflictEditorScrollRight, Feeder(DefaultKeymap.ConflictSideView).Feed("zl").Action);
    }

    [Fact]
    public void GivenTheConflictResult_WhenPressingHLAndZeroAndZhZl_ThenTheCursorMovesAndThePanesScroll()
    {
        Assert.Equal(ActionIds.WorkingTreeMessageLeft, Feeder(DefaultKeymap.ConflictResultView).Feed("h").Action);
        Assert.Equal(ActionIds.WorkingTreeMessageRight, Feeder(DefaultKeymap.ConflictResultView).Feed("l").Action);
        Assert.Equal(ActionIds.WorkingTreeMessageLineStart, Feeder(DefaultKeymap.ConflictResultView).Feed("0").Action);
        Assert.Equal(ActionIds.ConflictEditorScrollLeft, Feeder(DefaultKeymap.ConflictResultView).Feed("zh").Action);
        Assert.Equal(ActionIds.ConflictEditorScrollRight, Feeder(DefaultKeymap.ConflictResultView).Feed("zl").Action);
    }

    [Fact]
    public void GivenASelectionInTheConflictResult_WhenPressingIw_ThenItSelectsTheWord()
    {
        var feeder = Feeder(DefaultKeymap.ConflictResultView);
        feeder.State = feeder.State with { Mode = KeyMode.Visual };

        var match = feeder.Feed("iw");

        Assert.Equal(ActionIds.WorkingTreeMessageSelectWord, match.Action);
    }

    [Fact]
    public void GivenNonContentViews_WhenPressingHAndL_ThenTheyKeepTheirOwnMeaning()
    {
        Assert.Equal(ActionIds.SidebarCollapse, Feeder(DefaultKeymap.SidebarView).Feed("h").Action);
        Assert.Equal(ActionIds.SidebarExpand, Feeder(DefaultKeymap.SidebarView).Feed("l").Action);
        Assert.Equal(ActionIds.DetailCollapse, Feeder(DefaultKeymap.DetailView).Feed("h").Action);
        Assert.Equal(ActionIds.DetailExpand, Feeder(DefaultKeymap.DetailView).Feed("l").Action);
        Assert.Equal(ActionIds.NavigateBack, Feeder(DefaultKeymap.ReflogView).Feed("h").Action);
    }
}
