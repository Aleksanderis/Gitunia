using Gitunia.App.Blame;
using Gitunia.Core.Blame;
using Gitunia.Core.Editing;
using Gitunia.Core.Mouse;
using Gitunia.Core.Visual;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Blame.Models;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Gitunia.Tui.Rendering.Styling;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Overlays;

[Trait("Os", "Independent")]
public sealed class BlameFrameBuilderTests
{
    private const int Width = 100;
    private const int Height = 30;

    [Fact]
    public void GivenTheSearchBoxWithTheCaretInside_WhenBuildingTheFrame_ThenTheFooterDrawsTheCaretThere()
    {
        var state = new BlameState(new TabId(1), "a.txt", "a.txt", LineCount: 4, Search: new TextField("todo", 2), IsEditingSearch: true);

        var data = new BlameData(1, ["a", "b", "c", "d"]);
        var built = BlameFrameBuilder.Build(state, data, DateTimeOffset.UnixEpoch, Width, Height, GraphGlyphSet.Unicode)!;

        Assert.Contains("/todo", string.Join('\n', built.Lines.Select(line => line.Text)), StringComparison.Ordinal);
        Assert.Equal("d", CursorCell.Of(built.Lines[^2]));
    }

    [Fact]
    public void GivenGitStillBlaming_WhenBuildingTheFrame_ThenTheFooterShowsTheProgressHint()
    {
        var state = new BlameState(new TabId(1), "big.txt", "big.txt", LineCount: 4, BlamedLines: 0);

        var frame = Frame(state);

        Assert.Contains("blaming 0%", frame, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenHalfTheLinesBlamed_WhenBuildingTheFrame_ThenTheFooterShowsFiftyPercent()
    {
        var state = new BlameState(new TabId(1), "big.txt", "big.txt", LineCount: 4, BlamedLines: 2);

        var frame = Frame(state);

        Assert.Contains("blaming 50%", frame, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenGitFinished_WhenBuildingTheFrame_ThenTheProgressHintIsGone()
    {
        var state = new BlameState(new TabId(1), "big.txt", "big.txt", LineCount: 4, BlamedLines: 4, IsComplete: true);

        var frame = Frame(state);

        Assert.DoesNotContain("blaming", frame, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenACharacterSelection_WhenBuildingTheFrame_ThenOnlyTheSelectedCharactersCarryTheRangeTint()
    {
        var selection = new BlameSelection(VisualKind.Chars, 0, 4, 6);
        var state = new BlameState(new TabId(1), "a.txt", "a.txt", LineCount: 2, Selection: selection);
        var data = new BlameData(1, ["foo bar baz", "next"]);

        var frame = BlameFrameBuilder.Build(state, data, DateTimeOffset.UnixEpoch, Width, Height, GraphGlyphSet.Unicode)!;

        var marked = frame.Lines[1].Segments.Where(segment => segment.Selection == SegmentSelection.Range).ToList();
        Assert.Equal("bar", Assert.Single(marked).Text);
        Assert.DoesNotContain(frame.Lines[2].Segments, segment => segment.Selection == SegmentSelection.Range);
        Assert.Contains("VISUAL chars, 1 line", frame.Lines[^2].Text);
    }

    [Fact]
    public void GivenATabInTheLine_WhenSelectingAfterIt_ThenTheTintStartsAtTheTabStopColumn()
    {
        var selection = new BlameSelection(VisualKind.Chars, 0, 2, 3);
        var state = new BlameState(new TabId(1), "a.txt", "a.txt", LineCount: 1, Selection: selection);
        var data = new BlameData(1, ["a\tbc"]);

        var frame = BlameFrameBuilder.Build(state, data, DateTimeOffset.UnixEpoch, Width, Height, GraphGlyphSet.Unicode)!;

        var marked = frame.Lines[1].Segments.Single(segment => segment.Selection == SegmentSelection.Range);
        Assert.Equal("bc", marked.Text);
        Assert.Contains("a   bc", frame.Lines[1].Text);
        Assert.Equal(BlameFrameBuilder.CodeStart(Width) + 4, frame.Lines[1].Text.IndexOf("bc", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenALineSelection_WhenBuildingTheFrame_ThenEverySegmentOfTheSelectedLinesCarriesTheRangeTint()
    {
        var selection = new BlameSelection(VisualKind.Lines, 1);
        var state = new BlameState(new TabId(1), "a.txt", "a.txt", LineCount: 4, Cursor: 2, Selection: selection);

        var frame = BlameFrameBuilder.Build(
            state,
            new BlameData(1, ["a", "b", "c", "d"]),
            DateTimeOffset.UnixEpoch,
            Width,
            Height,
            GraphGlyphSet.Unicode)!;

        Assert.DoesNotContain(frame.Lines[1].Segments, segment => segment.Selection == SegmentSelection.Range);
        Assert.All(frame.Lines[2].Segments.Skip(1).SkipLast(1), segment => Assert.Equal(SegmentSelection.Range, segment.Selection));
        Assert.All(frame.Lines[3].Segments.Skip(1).SkipLast(1), segment => Assert.Equal(SegmentSelection.Range, segment.Selection));
        Assert.Contains("VISUAL 2 lines", frame.Lines[^2].Text);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(100)]
    [InlineData(80)]
    [InlineData(60)]
    [InlineData(34)]
    public void GivenAWidth_WhenDrawingTheChips_ThenEveryActionReadsAsKeyAndLabelAndClicksOnIt(int width)
    {
        var state = new BlameState(new TabId(1), "a.txt", "a.txt", LineCount: 2);
        var expected = new[]
        {
            ("Enter select", DefaultMouseMap.BlameShowButton),
            ("Alt-p blame parent", DefaultMouseMap.BlameParentButton),
            ("<space>H history", DefaultMouseMap.BlameHistoryButton),
            ("<space>L line history", DefaultMouseMap.BlameLineHistoryButton),
        };

        var frame = BlameFrameBuilder.Build(state, null, DateTimeOffset.UnixEpoch, width, Height, GraphGlyphSet.Unicode)!;

        var first = BlameFrameBuilder.VisibleRows(width, Height) + 1;
        foreach (var (chip, view) in expected)
        {
            var line = Enumerable.Range(first, frame.Lines.Count - first - 2)
                .Single(index => frame.Lines[index].Text.Contains(chip, StringComparison.Ordinal));
            var column = frame.Lines[line].Text.IndexOf(chip, StringComparison.Ordinal);

            Assert.Equal(view, BlameFrameBuilder.ActionAt(line, column, width, Height));
            Assert.Equal(view, BlameFrameBuilder.ActionAt(line, column + chip.Length - 1, width, Height));
        }

        Assert.Equal(Height - Gitunia.Core.Workspaces.Panes.PaneSizing.StatusRows(width, Height), frame.Lines.Count);
    }

    [Fact]
    public void Given80Columns_WhenDrawingTheChips_ThenTheyTakeOneRow()
    {
        var frame = Drawn(BlameOptions.None, 80);

        Assert.Contains("Enter select", frame.Lines[^3].Text, StringComparison.Ordinal);
        Assert.Contains("<space>L line history", frame.Lines[^3].Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(80)]
    [InlineData(40)]
    public void GivenAWidth_WhenDrawingTheTitle_ThenTheViewButtonIsAtItsRightEndAndClicksOnIt(int width)
    {
        const string button = " <space>vv view ▾ ";

        var title = Drawn(BlameOptions.None, width).Lines[0].Text;

        var column = title.IndexOf(button, StringComparison.Ordinal);
        Assert.Equal(width - button.Length, column);
        Assert.Equal(DefaultMouseMap.BlameViewButton, BlameFrameBuilder.ActionAt(0, column, width, Height));
        Assert.Equal(DefaultMouseMap.BlameViewButton, BlameFrameBuilder.ActionAt(0, column + button.Length - 1, width, Height));
        Assert.Null(BlameFrameBuilder.ActionAt(0, column - 1, width, Height));
        Assert.DoesNotContain("on:", title, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(60)]
    public void GivenSwitchesOn_WhenDrawingTheTitle_ThenItNamesThem(int width)
    {
        var title = Drawn(new BlameOptions(true, false, true), width).Lines[0].Text;

        Assert.Contains("on: whitespace, copied  <space>vv view ▾", title, StringComparison.Ordinal);
        Assert.Equal(width, title.Length);
    }

    [Fact]
    public void GivenARowTooNarrowForTheSwitchNames_WhenDrawingTheTitle_ThenTheViewChipStaysWhole()
    {
        var title = Drawn(new BlameOptions(true, true, true), 34).Lines[0].Text;

        Assert.EndsWith(" <space>vv view ▾ ", title, StringComparison.Ordinal);
        Assert.DoesNotContain("on:", title, StringComparison.Ordinal);
        Assert.Equal(34, title.Length);
    }

    private static OverlayFrame Drawn(BlameOptions options, int width) =>
        BlameFrameBuilder.Build(
            new BlameState(new TabId(1), "a.txt", "a.txt", LineCount: 2, Options: options),
            null,
            DateTimeOffset.UnixEpoch,
            width,
            Height,
            GraphGlyphSet.Unicode)!;

    private static string Frame(BlameState state)
    {
        var data = new BlameData(1, ["a", "b", "c", "d"]);
        var frame = BlameFrameBuilder.Build(state, data, DateTimeOffset.UnixEpoch, Width, Height, GraphGlyphSet.Unicode)!;

        return string.Join('\n', frame.Lines.Select(line => line.Text));
    }
}
