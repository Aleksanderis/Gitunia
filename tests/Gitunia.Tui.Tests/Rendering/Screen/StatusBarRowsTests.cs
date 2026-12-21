using Gitunia.Core.Hints;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Screen;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Tests.Rendering.Graph;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Screen;

[Trait("Os", "Independent")]
public class StatusBarRowsTests
{
    private static readonly GraphGlyphSet Glyphs = GraphGlyphSet.Unicode;

    private static ScreenModel Model(IReadOnlyList<KeyHint>? hints = null) =>
        new("repo", "main", 1, 1, "NORMAL", string.Empty, 1, 24, false, string.Empty, Hints: hints ?? HintSet.For(PaneKind.Graph));

    [Theory]
    [InlineData(150, 46, 2)]
    [InlineData(120, 30, 2)]
    [InlineData(150, 29, 1)]
    [InlineData(80, 24, 1)]
    [InlineData(PaneSizing.MinimumWidthForOneStatusRow, 46, 1)]
    public void GivenAScreenSize_WhenCountingStatusRows_ThenOnlyATallNotVeryWideScreenGetsTwo(int width, int height, int expected)
    {
        Assert.Equal(expected, PaneSizing.StatusRows(width, height));
        Assert.Equal(height - (expected - 1), PaneSizing.FrameHeight(width, height, false));
    }

    [Fact]
    public void GivenTheGraphHintsAt150x46_WhenDrawingTheStatusBar_ThenEveryHintIsVisibleInTwoRows()
    {
        var lines = ChromeBuilder.StatusLines(Model(), 150, 46, Glyphs);
        var text = string.Concat(lines.Select(line => line.Text));

        Assert.Equal(2, lines.Count);
        Assert.All(lines, line => Assert.Equal(150, TextWidth.Of(line.Text)));
        foreach (var hint in HintSet.For(PaneKind.Graph))
        {
            Assert.Contains(hint.Description, text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("…", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheGraphHintsAt150x46_WhenDrawingTheStatusBar_ThenTheFirstRowKeepsTheModeAndPositionAndTheSecondContinuesTheHints()
    {
        var lines = ChromeBuilder.StatusLines(Model(), 150, 46, Glyphs);

        Assert.Contains(" NORMAL ", lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("1/24", lines[0].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("NORMAL", lines[1].Text, StringComparison.Ordinal);
        Assert.StartsWith(" ", lines[1].Text, StringComparison.Ordinal);
        Assert.NotEmpty(lines[1].Text.Trim());
    }

    [Fact]
    public void GivenTheGraphHintsAtTheOneRowWidth_WhenDrawingTheStatusBar_ThenEveryHintFitsInTheSingleRow()
    {
        var lines = ChromeBuilder.StatusLines(Model(), PaneSizing.MinimumWidthForOneStatusRow, 46, Glyphs);
        var text = string.Concat(lines.Select(line => line.Text));

        Assert.Single(lines);
        Assert.Contains("j/k/↑/↓ move", text, StringComparison.Ordinal);
        foreach (var hint in HintSet.For(PaneKind.Graph))
        {
            Assert.Contains(hint.Description, text, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("…", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAnAsciiGlyphSet_WhenDrawingTheStatusBar_ThenTheArrowKeysAreSpelledAsCaretAndV()
    {
        var text = ChromeBuilder.Status(Model(), 200, GraphGlyphSet.Ascii).Text;

        Assert.Contains("j/k/^/v move", text, StringComparison.Ordinal);
        Assert.DoesNotContain("↑", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAnEightyByTwentyFourScreen_WhenDrawingTheStatusBar_ThenItStaysOneRowCutFromTheRight()
    {
        var lines = ChromeBuilder.StatusLines(Model(), 80, 24, Glyphs);

        Assert.Single(lines);
        Assert.Equal(ChromeBuilder.Status(Model(), 80, Glyphs).Text, lines[0].Text);
    }

    [Fact]
    public void GivenAShortHintSet_WhenDrawingTwoRows_ThenTheSecondRowIsBlank()
    {
        var lines = ChromeBuilder.StatusLines(Model(HintSet.ForConfirm()), 150, 46, Glyphs);

        Assert.Equal(2, lines.Count);
        Assert.Equal(string.Empty, lines[1].Text.Trim());
    }

    [Fact]
    public void GivenTheSecondRowHoldsHints_WhenAskingForTargets_ThenThoseHintsClickOnLineOne()
    {
        var model = Model();
        var lines = ChromeBuilder.StatusLines(model, 150, 46, Glyphs);
        var targets = ChromeBuilder.StatusTargets(model, 150, 46, Glyphs);

        var second = targets.Where(target => target.Line == 1).ToList();
        Assert.NotEmpty(second);
        Assert.All(second, target => Assert.True(target.End <= 150));
        Assert.All(second, target => Assert.NotEqual(string.Empty, lines[1].Text.Substring(target.Start, 1).Trim()));
        Assert.Contains(targets, target => target.Line == 0);
    }

    [Fact]
    public void GivenALongMessage_WhenDrawingTwoRows_ThenRowOneHoldsNoHintAndRowTwoStartsWithTheFirstOne()
    {
        var lines = ChromeBuilder.StatusLines(Model() with { Message = new string('m', 140) }, 150, 46, Glyphs);

        Assert.DoesNotContain("? help", lines[0].Text, StringComparison.Ordinal);
        Assert.StartsWith(" ? help", lines[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAPendingPrefixAndANarrowScreen_WhenDrawingTwoRows_ThenRowTwoIsCutAtTheRightEdge()
    {
        var model = Model() with { PendingKeys = "<space>" };
        var lines = ChromeBuilder.StatusLines(model, 60, 46, Glyphs);

        Assert.Contains("<space>", lines[0].Text, StringComparison.Ordinal);
        Assert.All(lines, line => Assert.Equal(60, TextWidth.Of(line.Text)));
        Assert.DoesNotContain("Ctrl-h/j/k/l pane", string.Concat(lines.Select(line => line.Text)), StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTwoStatusRows_WhenSizingTheBlameView_ThenItLeavesBothRowsFree()
    {
        var wide = Gitunia.Tui.Rendering.Overlays.BlameFrameBuilder.VisibleRows(PaneSizing.MinimumWidthForOneStatusRow, 46);
        var narrow = Gitunia.Tui.Rendering.Overlays.BlameFrameBuilder.VisibleRows(PaneSizing.MinimumWidthForOneStatusRow - 1, 46);

        Assert.Equal(wide - 1, narrow);
    }

    [Fact]
    public void GivenAnUpdateNoticeAndTwoRows_WhenDrawingTheStatusBar_ThenTheNoticeEndsTheFirstRow()
    {
        var notice = new Gitunia.Core.Updates.UpdateNotice("0.9.0", "gitunia update");
        var lines = ChromeBuilder.StatusLines(Model() with { Update = notice }, 150, 46, Glyphs);

        Assert.EndsWith("Gitunia 0.9.0 available: gitunia update", lines[0].Text.TrimEnd(), StringComparison.Ordinal);
        Assert.Equal(150, TextWidth.Of(lines[0].Text));
    }

    [Theory]
    [InlineData(150, 46)]
    [InlineData(80, 24)]
    public void GivenAScreenSize_WhenComposingTheFrame_ThenItHasExactlyTheScreenRowsAndTheStatusBarEndsIt(int width, int height)
    {
        var graph = CommitFactory.Graph(CommitFactory.Commit(1, "root", []));
        var lines = ScreenComposer.Compose(Model(), graph, 0, 0, width, height, Glyphs);

        Assert.Equal(height, lines.Count);
        Assert.Contains("NORMAL", lines[height - PaneSizing.StatusRows(width, height)].Text, StringComparison.Ordinal);
    }
}
