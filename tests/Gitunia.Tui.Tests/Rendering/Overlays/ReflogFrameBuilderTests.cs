using Gitunia.Core.Editing;
using Gitunia.Core.Mouse;
using Gitunia.Core.Reflog;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Reflog.Models;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Overlays;

[Trait("Os", "Independent")]
public class ReflogFrameBuilderTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GivenEntries_WhenRenderingAt80x24_ThenEachRowShowsHashSelectorActionAndDate()
    {
        var frame = ReflogFrameBuilder.Build(State(3), 80, 24, GraphGlyphSet.Unicode, Now);

        Assert.NotNull(frame);
        var lines = frame.Lines.Select(line => line.Text).ToList();
        Assert.Contains("Reflog: HEAD", lines[0], StringComparison.Ordinal);
        Assert.Contains("aaaaaaa  HEAD@{0}  commit: message 0", lines[1], StringComparison.Ordinal);
        Assert.EndsWith("now │", lines[1], StringComparison.Ordinal);
        Assert.Contains("HEAD@{2}", lines[3], StringComparison.Ordinal);
        Assert.Contains("1/3", lines[^2], StringComparison.Ordinal);
        Assert.True(frame.Lines[1].IsSelected);
        Assert.False(frame.Lines[2].IsSelected);
    }

    [Fact]
    public void GivenEntriesAcrossTheTenthSelector_WhenRendering_ThenTheMessageColumnStaysInOnePlace()
    {
        var frame = ReflogFrameBuilder.Build(State(12), 100, 24, GraphGlyphSet.Unicode, Now)!;

        var rows = frame.Lines.Skip(1).Take(12).Select(line => line.Text).ToList();
        var columns = rows.Select(row => row.IndexOf("commit:", StringComparison.Ordinal)).Distinct().ToList();
        Assert.Single(columns);
        Assert.Contains("HEAD@{9}   commit", rows[9], StringComparison.Ordinal);
        Assert.Contains("HEAD@{10}  commit", rows[10], StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAnEntryWithoutMessage_WhenRendering_ThenOnlyTheActionShows()
    {
        var entries = new[] { new ReflogEntry(0, new string('b', 40), "branch created", string.Empty, Now) };
        var state = new ReflogState(new TabId(1), "refs/heads/x", "x", entries);

        var frame = ReflogFrameBuilder.Build(state, 80, 24, GraphGlyphSet.Unicode, Now);

        Assert.Contains("bbbbbbb  x@{0}  branch created", frame!.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenNoEntries_WhenRendering_ThenItSaysSo()
    {
        var frame = ReflogFrameBuilder.Build(State(0), 80, 24, GraphGlyphSet.Unicode, Now);

        Assert.Contains("no reflog entries", frame!.Lines[1].Text, StringComparison.Ordinal);
        Assert.Contains("0/0", frame.Lines[^2].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenMoreEntriesThanRows_WhenTheSelectionIsFarDown_ThenTheWindowScrollsToIt()
    {
        var state = State(100).MoveTo(60);

        var frame = ReflogFrameBuilder.Build(state, 80, 12, GraphGlyphSet.Unicode, Now);

        Assert.Equal(6, ReflogFrameBuilder.VisibleRows(state, 80, 12));
        Assert.Single(frame!.Lines, line => line.IsSelected);
        Assert.Contains("HEAD@{60}", frame.Lines.Single(line => line.IsSelected).Text, StringComparison.Ordinal);
        var selectedLine = Array.FindIndex([.. frame.Lines], line => line.IsSelected);
        Assert.Equal(60, ReflogFrameBuilder.EntryIndexAt(state, selectedLine, 80, 12));
    }

    [Theory]
    [InlineData(10, 24)]
    [InlineData(80, 5)]
    [InlineData(80, 4)]
    public void GivenATinyScreen_WhenRendering_ThenNoFrameIsDrawnAndNothingThrows(int width, int height)
    {
        Assert.Null(ReflogFrameBuilder.Build(State(5), width, height, GraphGlyphSet.Unicode, Now));
    }

    [Fact]
    public void GivenAnAsciiTerminal_WhenRendering_ThenTheFrameUsesAsciiGlyphs()
    {
        var frame = ReflogFrameBuilder.Build(State(2), 80, 24, GraphGlyphSet.Ascii, Now);

        Assert.All(frame!.Lines, line => Assert.True(line.Text.All(character => character < 128)));
    }

    [Fact]
    public void GivenAChromeLine_WhenAskingForTheEntry_ThenThereIsNone()
    {
        var state = State(3);

        Assert.Null(ReflogFrameBuilder.EntryIndexAt(state, 0, 80, 24));
        Assert.Null(ReflogFrameBuilder.EntryIndexAt(state, 4, 80, 24));
        Assert.Equal(2, ReflogFrameBuilder.EntryIndexAt(state, 3, 80, 24));
    }

    [Theory]
    [InlineData(110, 1)]
    [InlineData(78, 1)]
    [InlineData(40, 2)]
    [InlineData(24, 4)]
    public void GivenAWidth_WhenDrawingTheChips_ThenEachKeyStandsByItsLabelAndAClickOnItNamesItsView(int width, int rows)
    {
        var state = State(3);

        var frame = ReflogFrameBuilder.Build(state, width + 2, 24, GraphGlyphSet.Unicode, Now)!;

        var chipLines = frame.Lines.Skip(4).SkipLast(2).ToList();
        Assert.Equal(rows, chipLines.Count);
        var expected = new[]
        {
            ("Enter select", DefaultMouseMap.ReflogSelectButton),
            ("<space>bx reset", DefaultMouseMap.ReflogResetButton),
            ("<space>bc branch", DefaultMouseMap.ReflogBranchButton),
            ("<space>bs checkout", DefaultMouseMap.ReflogCheckoutButton),
        };
        foreach (var (chip, view) in expected)
        {
            var line = Enumerable.Range(4, rows).Single(index => frame.Lines[index].Text.Contains(chip, StringComparison.Ordinal));
            var column = frame.Lines[line].Text.IndexOf(chip, StringComparison.Ordinal);

            Assert.Equal(view, ReflogFrameBuilder.ActionAt(state, line, column, width + 2, 24));
            Assert.Equal(view, ReflogFrameBuilder.ActionAt(state, line, column + chip.Length - 1, width + 2, 24));
        }

        Assert.Null(ReflogFrameBuilder.ActionAt(state, 3, 2, width + 2, 24));
        Assert.Null(ReflogFrameBuilder.ActionAt(state, 4 + rows, 2, width + 2, 24));
    }

    [Fact]
    public void GivenAnActiveSearch_WhenRendering_ThenTheFooterShowsTheBoxAndTheMatchCount()
    {
        var state = State(5).OpenSearch().EditSearch("message 3");

        var editing = ReflogFrameBuilder.Build(state, 80, 24, GraphGlyphSet.Unicode, Now)!;
        var accepted = ReflogFrameBuilder.Build(state.AcceptSearch(), 80, 24, GraphGlyphSet.Unicode, Now)!;

        Assert.Contains("/message 3   1/1 matches", editing.Lines[^2].Text, StringComparison.Ordinal);
        Assert.Equal(" ", CursorCell.Of(editing.Lines[^2]));
        Assert.Contains("/message 3  1/1 matches", accepted.Lines[^2].Text, StringComparison.Ordinal);
        Assert.Contains("Esc clear", accepted.Lines[^2].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenCaretsInsideTheTexts_WhenRendering_ThenTheCursorCellCoversTheCharacterUnderIt()
    {
        var searching = State(5).OpenSearch().EditSearch(new TextField("message 3", 4));
        var picking = State(3) with { Picker = new ReflogRefPicker(["HEAD", "main"], new TextField("mn", 1)) };

        var search = ReflogFrameBuilder.Build(searching, 80, 24, GraphGlyphSet.Unicode, Now)!;
        var picker = ReflogFrameBuilder.Build(picking, 80, 24, GraphGlyphSet.Unicode, Now)!;

        Assert.Contains("/message 3", search.Lines[^2].Text, StringComparison.Ordinal);
        Assert.Equal("a", CursorCell.Of(search.Lines[^2]));
        Assert.Contains("› mn", picker.Lines[^2].Text, StringComparison.Ordinal);
        Assert.Equal("n", CursorCell.Of(picker.Lines[^2]));
    }

    [Fact]
    public void GivenTheRefPicker_WhenRendering_ThenItListsTheChoicesAndMapsClicksToThem()
    {
        var picker = new ReflogRefPicker(["HEAD", "main"]);
        var state = State(3) with { Picker = picker };

        var frame = ReflogFrameBuilder.Build(state, 80, 24, GraphGlyphSet.Unicode, Now)!;

        Assert.Contains("choose a ref", frame.Lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("main", frame.Lines[2].Text, StringComparison.Ordinal);
        Assert.Contains("›  ", frame.Lines[^2].Text, StringComparison.Ordinal);
        Assert.Equal(" ", CursorCell.Of(frame.Lines[^2]));
        Assert.Equal(1, ReflogFrameBuilder.PickerIndexAt(picker, 2, 80, 24));
        Assert.Null(ReflogFrameBuilder.PickerIndexAt(picker, 3, 80, 24));
        Assert.Null(ReflogFrameBuilder.ActionAt(state, 4, 2, 80, 24));
    }

    private static ReflogState State(int count) => new(
        new TabId(1),
        "HEAD",
        "HEAD",
        [.. Enumerable.Range(0, count).Select(Entry)]);

    private static ReflogEntry Entry(int index) =>
        new(index, new string('a', 40), "commit", $"message {index}", Now.AddHours(-index));
}
