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

    // The balance may be off by about one hint (and a gap).
    private static readonly int LongestHint = HintSet.For(PaneKind.Graph)
        .Max(hint => hint.Keys.Length + hint.Description.Length + 3) + 2;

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
    public void GivenTheGraphHintsAt150x46_WhenDrawingTheStatusBar_ThenTheBottomRowKeepsTheModeAndPositionAndTheUpperOneHoldsHints()
    {
        var lines = ChromeBuilder.StatusLines(Model(), 150, 46, Glyphs);

        Assert.Contains(" NORMAL ", lines[1].Text, StringComparison.Ordinal);
        Assert.Contains("1/24", lines[1].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("NORMAL", lines[0].Text, StringComparison.Ordinal);
        Assert.NotEmpty(lines[0].Text.Trim());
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
    public void GivenAShortHintSet_WhenDrawingTwoRows_ThenAllHintsAreInTheUpperRowRightAlignedAndTheBottomRowHasNone()
    {
        var lines = ChromeBuilder.StatusLines(Model(HintSet.ForConfirm()), 150, 46, Glyphs);

        Assert.Equal(2, lines.Count);
        Assert.Equal(149, lines[0].Text.TrimEnd().Length);
        Assert.StartsWith(new string(' ', 10), lines[0].Text, StringComparison.Ordinal);
        foreach (var hint in HintSet.ForConfirm())
        {
            Assert.Contains(hint.Description, lines[0].Text, StringComparison.Ordinal);
            Assert.DoesNotContain(hint.Description, lines[1].Text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(150, 46)]
    [InlineData(120, 30)]
    public void GivenHintsThatDoNotFitOneRow_WhenDrawingTwoRows_ThenBothRowsAreRightAlignedAndCarryAboutTheSameWidth(int width, int height)
    {
        var lines = ChromeBuilder.StatusLines(Model(), width, height, Glyphs);
        var upper = lines[0].Text.Trim().Length;
        var lower = lines[1].Text[(lines[1].Text.IndexOf("1/24", StringComparison.Ordinal) + 4)..].Trim().Length;

        Assert.Equal(width - 1, lines[0].Text.TrimEnd().Length);
        Assert.Equal(width - 1, lines[1].Text.TrimEnd().Length);
        Assert.True(lower > 0 && Math.Abs(upper - lower) <= LongestHint, $"upper {upper}, lower {lower}");
    }

    [Fact]
    public void GivenTheHintsAreSplit_WhenReadingTopThenBottom_ThenTheyKeepTheDeclaredOrder()
    {
        var lines = ChromeBuilder.StatusLines(Model(), 120, 30, Glyphs);
        var text = lines[0].Text + lines[1].Text;
        var last = -1;
        foreach (var hint in HintSet.For(PaneKind.Graph))
        {
            var at = text.IndexOf($"{hint.Keys} {hint.Description}", last + 1, StringComparison.Ordinal);
            Assert.True(at > last, hint.Description);
            last = at;
        }
    }

    [Theory]
    [InlineData(150, 46, false)]
    [InlineData(150, 46, true)]
    public void GivenAnyContent_WhenDrawingTwoRows_ThenBothRowsFillTheFullWidthInTheBarBackground(int width, int height, bool shortHints)
    {
        var model = Model(shortHints ? HintSet.ForConfirm() : null);
        var lines = ChromeBuilder.StatusLines(model with { SearchLine = null }, width, height, Glyphs);

        Assert.All(lines, line =>
        {
            Assert.Equal(width, line.Segments.Sum(segment => TextWidth.Of(segment.Text)));
            Assert.All(line.Segments.Where(segment => segment.Text.Trim().Length == 0), segment => Assert.Equal(SegmentRole.Status, segment.Role));
        });
    }

    [Fact]
    public void GivenTheHintsAreSplit_WhenAskingForTargets_ThenEveryTargetLiesOnItsHint()
    {
        var model = Model();
        var lines = ChromeBuilder.StatusLines(model, 150, 46, Glyphs);
        var targets = ChromeBuilder.StatusTargets(model, 150, 46, Glyphs);

        Assert.Contains(targets, target => target.Line == 0);
        Assert.Contains(targets, target => target.Line == 1);
        Assert.All(targets, target => Assert.True(target.End <= 150));
        Assert.All(targets, target => Assert.NotEqual(string.Empty, lines[target.Line].Text.Substring(target.Start, 1).Trim()));
    }

    [Fact]
    public void GivenALongMessage_WhenDrawingTwoRows_ThenTheUpperRowStillHoldsTheHintsAndTheBottomRowTheMessage()
    {
        var lines = ChromeBuilder.StatusLines(Model() with { Message = new string('m', 140) }, 150, 46, Glyphs);

        Assert.Contains("? help", lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("mmmm", lines[1].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("? help", lines[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAPendingPrefixAndANarrowScreen_WhenDrawingTwoRows_ThenTheBottomRowKeepsThePrefixAndRowsAreCutNotOverflowing()
    {
        var model = Model() with { PendingKeys = "<space>" };
        var lines = ChromeBuilder.StatusLines(model, 60, 46, Glyphs);

        Assert.Contains("<space>", lines[1].Text, StringComparison.Ordinal);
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
    public void GivenAnUpdateNoticeAndTwoRows_WhenDrawingTheStatusBar_ThenTheNoticeEndsTheBottomRow()
    {
        var notice = new Gitunia.Core.Updates.UpdateNotice("0.9.0", "gitunia update");
        var lines = ChromeBuilder.StatusLines(Model() with { Update = notice }, 150, 46, Glyphs);

        Assert.EndsWith("Gitunia 0.9.0 available: gitunia update", lines[1].Text.TrimEnd(), StringComparison.Ordinal);
        Assert.Equal(150, TextWidth.Of(lines[1].Text));
    }

    [Theory]
    [InlineData(150, 46)]
    [InlineData(80, 24)]
    public void GivenAScreenSize_WhenComposingTheFrame_ThenItHasExactlyTheScreenRowsAndTheStatusBarEndsIt(int width, int height)
    {
        var graph = CommitFactory.Graph(CommitFactory.Commit(1, "root", []));
        var lines = ScreenComposer.Compose(Model(), graph, 0, 0, width, height, Glyphs);

        Assert.Equal(height, lines.Count);
        Assert.Contains("NORMAL", lines[height - 1].Text, StringComparison.Ordinal);
    }
}
