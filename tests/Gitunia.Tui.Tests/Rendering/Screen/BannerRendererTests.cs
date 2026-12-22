using Gitunia.Core.Graph;
using Gitunia.Core.Keymap;
using Gitunia.Core.Mouse;
using Gitunia.Core.Operations;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Tui.Rendering.WorkingTree;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Screen;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Tests.Rendering.Graph;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Screen;

[Trait("Os", "Independent")]
public class BannerRendererTests
{
    private static readonly OperationBanner Rebase = new(
        "REBASING feature/x",
        "step 2/5  3 conflicts",
        [
            new BannerChip("<space>gc", "continue", ActionIds.OperationContinue),
            new BannerChip("<space>ga", "abort", ActionIds.OperationAbort),
            new BannerChip("<space>gs", "skip", ActionIds.OperationSkip),
        ]);

    [Fact]
    public void GivenABannerAndATallScreen_WhenComposing_ThenItHasARowOfItsOwnBelowTheFrameAndKeepsTheStatusBar()
    {
        var lines = Compose(Model(Rebase), 100, 12);

        Assert.Equal(12, lines.Count);
        Assert.StartsWith(" REBASING feature/x   step 2/5  3 conflicts ", lines[^2].Text, StringComparison.Ordinal);
        Assert.EndsWith(
            "<space>gc continue  <space>ga abort  <space>gs skip ",
            lines[^2].Text,
            StringComparison.Ordinal);
        Assert.StartsWith("╰", lines[^3].Text, StringComparison.Ordinal);
        Assert.StartsWith(" NORMAL ", lines[^1].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("REBASING", lines[^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenALongBranchName_WhenBuildingAt80Columns_ThenTheTitleIsCutAndEveryChipStays()
    {
        var banner = Rebase with { Title = "REBASING feature/1588-a-rather-long-branch-name-for-a-banner" };

        var line = BannerRenderer.Build(banner, 80, GraphGlyphSet.Unicode);

        Assert.Equal(3, line.Chips.Count);
        Assert.StartsWith(" REBASING", line.Line.Text, StringComparison.Ordinal);
        Assert.Contains("<space>gs skip", line.Line.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenABanner_WhenBuilding_ThenTheTitleChipStartsAtColumnZeroInTheWarningRole()
    {
        var segments = BannerRenderer.Build(Rebase, 100, GraphGlyphSet.Unicode).Line.Segments;

        Assert.Equal(SegmentRole.StatusOperation, segments[0].Role);
        Assert.StartsWith(" REBASING", segments[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAnEditorHint_WhenBuilding_ThenItsKeyIsInTheKeyRoleAndItsLabelInTheStatusRole()
    {
        var banner = Rebase with { Hint = EditorHint("<space>gr") };

        var segments = BannerRenderer.Build(banner, 160, GraphGlyphSet.Unicode).Line.Segments;

        var key = segments.Single(segment => segment.Text == "<space>gr");
        Assert.Equal(SegmentRole.BarKeyLabel, key.Role);
        var label = segments[segments.ToList().IndexOf(key) + 1];
        Assert.Equal(SegmentRole.Status, label.Role);
        Assert.Equal(" open conflict editor", label.Text);
    }

    [Fact]
    public void GivenARemappedHintKeyWithASpace_WhenBuilding_ThenTheWholeKeyIsStyledAsOneKeyWithTheRightLabel()
    {
        var banner = Rebase with { Hint = EditorHint("Ctrl-w c") };

        var segments = BannerRenderer.Build(banner, 160, GraphGlyphSet.Unicode).Line.Segments;

        var key = segments.Single(segment => segment.Text == "Ctrl-w c");
        Assert.Equal(SegmentRole.BarKeyLabel, key.Role);
        var label = segments[segments.ToList().IndexOf(key) + 1];
        Assert.Equal(" open conflict editor", label.Text);
    }

    [Fact]
    public void GivenAHintAndNarrowWidth_WhenBuilding_ThenTheShortHintReplacesTheLongOneAndTheChipsStayWhole()
    {
        var banner = Rebase with
        {
            Detail = "3 conflicts",
            Chips = Rebase.Chips.RemoveAt(2),
            Hint = EditorHint("<space>gr"),
        };

        var tight = BannerRenderer.Build(banner, 100, GraphGlyphSet.Unicode);
        var narrow = BannerRenderer.Build(banner, 80, GraphGlyphSet.Unicode);
        var wide = BannerRenderer.Build(banner, 160, GraphGlyphSet.Unicode);

        Assert.Equal(2, narrow.Chips.Count);
        Assert.DoesNotContain("conflict editor", narrow.Line.Text, StringComparison.Ordinal);
        Assert.Contains("<space>ga abort", narrow.Line.Text, StringComparison.Ordinal);
        Assert.Contains("<space>gr conflict editor", tight.Line.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("<space>gr open", tight.Line.Text, StringComparison.Ordinal);
        Assert.Contains("<space>gr open", wide.Line.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenThreeChipsAndTheCountsAt80Columns_WhenBuilding_ThenTheCountsGoSoNoChipIsCut()
    {
        var line = BannerRenderer.Build(Rebase, 80, GraphGlyphSet.Unicode);

        Assert.Equal(3, line.Chips.Count);
        Assert.Contains("<space>gs skip", line.Line.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("step 2/5", line.Line.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(12)]
    [InlineData(24)]
    public void GivenABanner_WhenComposingTheHistoryView_ThenTheFrameIsOneRowShorterAndEndsInItsBottomEdge(int height)
    {
        var plain = Compose(Model(null), 100, height);
        var lines = Compose(Model(Rebase), 100, height);

        Assert.Equal(height, lines.Count);
        Assert.StartsWith("╰", lines[^3].Text, StringComparison.Ordinal);
        Assert.StartsWith("╰", plain[^2].Text, StringComparison.Ordinal);
        Assert.Equal(plain.Count(line => line.Text.StartsWith('│')) - 1, lines.Count(line => line.Text.StartsWith('│')));
    }

    [Fact]
    public void GivenABanner_WhenComposingTheChangesView_ThenTheBottomBorderIsDrawnAboveTheBanner()
    {
        var working = new WorkingTreeModel(null, PaneKind.WorkingUnstaged);

        var lines = ScreenComposer.ComposeWorkingTree(Model(Rebase), working, 100, 20, GraphGlyphSet.Unicode);

        Assert.Equal(20, lines.Count);
        Assert.Contains("╯", lines[^3].Text, StringComparison.Ordinal);
        Assert.Contains("REBASING feature/x", lines[^2].Text, StringComparison.Ordinal);
        Assert.StartsWith(" NORMAL ", lines[^1].Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 8)]
    [InlineData(9, 20)]
    [InlineData(9, 100)]
    [InlineData(10, 20)]
    [InlineData(11, 12)]
    [InlineData(14, 30)]
    [InlineData(15, 200)]
    public void GivenABannerAndATinyOrNarrowScreen_WhenComposingBothViews_ThenItKeepsItsSizeWithoutCrashing(int height, int width)
    {
        var history = Compose(Model(Rebase), width, height);
        var working = ScreenComposer.ComposeWorkingTree(
            Model(Rebase),
            new WorkingTreeModel(null, PaneKind.WorkingUnstaged),
            width,
            height,
            GraphGlyphSet.Unicode);

        Assert.Equal(height, history.Count);
        Assert.Equal(height, working.Count);
        if (height is > 1 and < ScreenLayout.MinimumHeightWithBanner && width >= 100)
        {
            Assert.DoesNotContain("REBASING", history[^2].Text, StringComparison.Ordinal);
            Assert.Contains("REBASING", history[^1].Text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void GivenNoBanner_WhenComposing_ThenTheBottomEdgeStaysTheFrame()
    {
        var lines = Compose(Model(null), 100, 12);

        Assert.StartsWith("╰", lines[^2].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAShortScreen_WhenComposing_ThenTheStatusBarCarriesTheTextAndTheEdgeStaysTheFrame()
    {
        var lines = Compose(Model(Rebase), 120, ScreenLayout.MinimumHeightWithBanner - 1);

        Assert.StartsWith("╰", lines[^2].Text, StringComparison.Ordinal);
        Assert.Contains(
            "REBASING feature/x  step 2/5  3 conflicts  <space>gc continue",
            lines[^1].Text,
            StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAShortScreenAndAMessage_WhenComposing_ThenTheMessageWinsTheStatusBar()
    {
        var model = Model(Rebase) with { Message = "Staged a.txt" };

        var lines = Compose(model, 100, ScreenLayout.MinimumHeightWithBanner - 1);

        Assert.Contains("Staged a.txt", lines[^1].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("REBASING", lines[^1].Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(40)]
    [InlineData(60)]
    [InlineData(100)]
    public void GivenAnyWidth_WhenBuilding_ThenTheLineIsExactlyAsWideAndChipsStayInside(int width)
    {
        var banner = BannerRenderer.Build(Rebase, width, GraphGlyphSet.Unicode);

        Assert.Equal(width, TextWidth.Of(banner.Line.Text));
        Assert.All(banner.Chips, area => Assert.True(area.Start + area.Width <= width));
    }

    [Fact]
    public void GivenTheDrawnBanner_WhenLookingUpColumns_ThenEachChipFindsItsMouseView()
    {
        var banner = BannerRenderer.Build(Rebase, 100, GraphGlyphSet.Unicode);

        foreach (var (key, view) in new[]
        {
            ("<space>gc", DefaultMouseMap.BannerContinueButton),
            ("<space>ga", DefaultMouseMap.BannerAbortButton),
            ("<space>gs", DefaultMouseMap.BannerSkipButton),
        })
        {
            var column = banner.Line.Text.IndexOf(key, StringComparison.Ordinal);
            Assert.Equal(view, banner.ViewAt(column));
            Assert.Equal(view, banner.ViewAt(column + key.Length + 2));
        }

        Assert.Null(banner.ViewAt(2));
        Assert.Null(banner.ViewAt(99));
    }

    [Fact]
    public void GivenAMerge_WhenBuilding_ThenThereIsNoSkipChip()
    {
        var merge = Rebase with { Chips = [.. Rebase.Chips.Take(2)] };

        var banner = BannerRenderer.Build(merge, 100, GraphGlyphSet.Unicode);

        Assert.Equal(2, banner.Chips.Count);
        Assert.DoesNotContain("skip", banner.Line.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheChipActions_WhenMappingToViews_ThenTheMouseMapRunsTheSameAction()
    {
        var map = DefaultMouseMap.CreateBindings();

        foreach (var chip in Rebase.Chips)
        {
            var view = BannerRenderer.ViewOf(chip.Action);
            Assert.Contains(map, binding => binding.View == view && binding.Action == chip.Action);
        }
    }

    [Fact]
    public void GivenTheAsciiGlyphSet_WhenComposing_ThenTheBannerStillHasItsOwnRow()
    {
        var lines = ScreenComposer.Compose(Model(Rebase), Graph(), 0, 0, 100, 12, GraphGlyphSet.Ascii);

        Assert.Contains("REBASING feature/x", lines[^2].Text, StringComparison.Ordinal);
        Assert.StartsWith("+", lines[^3].Text, StringComparison.Ordinal);
    }

    private static BannerHint EditorHint(string keys) => new(keys, "open conflict editor", "conflict editor", ActionIds.ConflictOpen);

    private static ScreenModel Model(OperationBanner? banner) =>
        new("repo", "main", 1, 1, "NORMAL", string.Empty, 1, 1, false, string.Empty, Banner: banner);

    private static IReadOnlyList<StyledLine> Compose(ScreenModel model, int width, int height) =>
        [.. ScreenComposer.Compose(model, Graph(), 0, 0, width, height, GraphGlyphSet.Unicode)];

    private static CommitGraph Graph() => CommitFactory.Graph(CommitFactory.Commit(1, "root", []));
}
