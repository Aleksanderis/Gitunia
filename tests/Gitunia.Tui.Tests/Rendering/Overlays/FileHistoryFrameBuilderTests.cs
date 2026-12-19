using System.Text;
using Gitunia.Core.Diff;
using Gitunia.Core.FileHistory;
using Gitunia.Core.Mouse;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.History.Models;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Tests.Fakes;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Overlays;

[Trait("Os", "Independent")]
public class FileHistoryFrameBuilderTests
{
    [Fact]
    public void GivenCommitsAndADiff_WhenRenderingAt100x24_ThenTheListIsLeftTheDiffRightAndTheFooterShowsThePosition()
    {
        var state = State(3) with { Diff = Diff("+added line", "-removed line") };

        var frame = FileHistoryFrameBuilder.Build(state, 100, 24, GraphGlyphSet.Unicode);

        Assert.NotNull(frame);
        var lines = frame.Lines.Select(line => line.Text).ToList();
        Assert.Contains("File history: dir/a b.txt (from HEAD)", lines[0], StringComparison.Ordinal);
        Assert.Contains("aaaaaaa Ann       commit 0", lines[1], StringComparison.Ordinal);
        Assert.Contains("│ ", lines[1], StringComparison.Ordinal);
        Assert.Contains("added line", lines[1], StringComparison.Ordinal);
        Assert.Contains("removed line", lines[2], StringComparison.Ordinal);
        Assert.Contains("1/3", lines[^2], StringComparison.Ordinal);
        Assert.Contains("Enter select commit", lines[^3], StringComparison.Ordinal);
        Assert.All(frame.Lines, line => Assert.Equal(frame.Width, TextWidth.Of(line.Text)));
    }

    [Fact]
    public void GivenALineRange_WhenRendering_ThenTheTitleNamesTheLinesAndNoCommitSaysSo()
    {
        var withRange = State(2) with { Range = new LineRange(4, 9) };
        var empty = State(0) with { Range = new LineRange(7, 7) };

        var frame = FileHistoryFrameBuilder.Build(withRange, 100, 24, GraphGlyphSet.Unicode);
        var none = FileHistoryFrameBuilder.Build(empty, 100, 24, GraphGlyphSet.Unicode);

        Assert.Contains("Line history: dir/a b.txt:4-9 (from HEAD)", frame!.Lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("Line history: dir/a b.txt:7 (from HEAD)", none!.Lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("No commit changed these", none.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheSelectedCommit_WhenRendering_ThenOnlyItsListCellCarriesTheCursorRole()
    {
        var state = State(3).MoveTo(1);

        var frame = FileHistoryFrameBuilder.Build(state, 100, 24, GraphGlyphSet.Unicode);

        var cursorLines = frame!.Lines
            .Where(line => line.Segments.Any(segment => segment.Role == SegmentRole.Cursor))
            .ToList();
        var line = Assert.Single(cursorLines);
        Assert.Contains("bbbbbbb", line.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenARenamedPath_WhenRendering_ThenTheTitleNamesTheShortRevision()
    {
        var state = State(1) with { Revision = new string('c', 40) };

        var frame = FileHistoryFrameBuilder.Build(state, 100, 24, GraphGlyphSet.Unicode);

        Assert.Contains("(from ccccccc)", frame!.Lines[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenNoCommits_WhenRendering_ThenItSaysTheFileHasNoHistory()
    {
        var frame = FileHistoryFrameBuilder.Build(State(0), 100, 24, GraphGlyphSet.Unicode);

        Assert.Contains("No history", frame!.Lines[1].Text, StringComparison.Ordinal);
        Assert.Contains("0/0", frame.Lines[^2].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenADiffStillLoadingOrFailed_WhenRendering_ThenTheRightCellSaysSo()
    {
        var loading = FileHistoryFrameBuilder.Build(State(2), 100, 24, GraphGlyphSet.Unicode);
        var failed = FileHistoryFrameBuilder.Build(
            State(2) with { DiffFailure = "Could not read the diff" },
            100,
            24,
            GraphGlyphSet.Unicode);

        Assert.Contains("Loading...", loading!.Lines[1].Text, StringComparison.Ordinal);
        Assert.Contains("Could not read the diff", failed!.Lines[1].Text, StringComparison.Ordinal);
        Assert.Contains(failed.Lines[1].Segments, segment => segment.Role == SegmentRole.Error);
    }

    [Fact]
    public void GivenWideCharactersInTheSubjectAndTheDiff_WhenRendering_ThenEveryLineKeepsTheFrameWidth()
    {
        var entry = Entry(0) with { Subject = "日本語の件名がとても長いコミットメッセージです", Path = "日本 ü.txt" };
        var state = new FileHistoryState(new TabId(1), "日本 ü.txt", "HEAD", [entry], 0, Diff("+日本語のとても長い行です日本語"));

        foreach (var width in new[] { 50, 80, 120 })
        {
            var frame = FileHistoryFrameBuilder.Build(state, width, 24, GraphGlyphSet.Unicode);

            Assert.All(frame!.Lines, line => Assert.Equal(frame.Width, TextWidth.Of(line.Text)));
        }
    }

    [Fact]
    public void GivenATabInTheDiffText_WhenRendering_ThenItIsReplacedSoColumnsStay()
    {
        var state = State(1) with { Diff = Diff("+a\tb") };

        var frame = FileHistoryFrameBuilder.Build(state, 100, 24, GraphGlyphSet.Unicode);

        Assert.DoesNotContain('\t', frame!.Lines[1].Text);
    }

    [Fact]
    public void GivenAnAsciiTerminal_WhenRendering_ThenTheFrameUsesAsciiGlyphs()
    {
        var frame = FileHistoryFrameBuilder.Build(State(2) with { Diff = Diff("+x") }, 100, 24, GraphGlyphSet.Ascii);

        Assert.All(frame!.Lines, line => Assert.True(line.Text.All(character => character < 128)));
    }

    [Theory]
    [InlineData(20, 24)]
    [InlineData(100, 6)]
    [InlineData(100, 3)]
    public void GivenATinyScreen_WhenRendering_ThenNoFrameIsDrawnAndNothingThrows(int width, int height)
    {
        Assert.Null(FileHistoryFrameBuilder.Build(State(5), width, height, GraphGlyphSet.Unicode));
    }

    [Fact]
    public void GivenMoreCommitsThanRows_WhenTheSelectionIsFarDown_ThenTheWindowScrollsToIt()
    {
        var state = State(100).MoveTo(60);

        var frame = FileHistoryFrameBuilder.Build(state, 100, 12, GraphGlyphSet.Unicode);

        Assert.Equal(6, FileHistoryFrameBuilder.VisibleRows(12));
        var selectedLine = Array.FindIndex([.. frame!.Lines], line => line.Text.Contains("commit 60", StringComparison.Ordinal));
        Assert.True(selectedLine > 0);
        Assert.Equal(60, FileHistoryFrameBuilder.EntryIndexAt(state, selectedLine, 12));
    }

    [Fact]
    public void GivenTheFrameLines_WhenAskingWhatIsAtThem_ThenOnlyRowsAndTheChipAnswer()
    {
        var state = State(2);
        var rows = FileHistoryFrameBuilder.VisibleRows(24);

        Assert.Null(FileHistoryFrameBuilder.EntryIndexAt(state, 0, 24));
        Assert.Equal(0, FileHistoryFrameBuilder.EntryIndexAt(state, 1, 24));
        Assert.Equal(1, FileHistoryFrameBuilder.EntryIndexAt(state, 2, 24));
        Assert.Null(FileHistoryFrameBuilder.EntryIndexAt(state, 3, 24));
        var column = HintChipRows.StartColumn;
        Assert.Null(FileHistoryFrameBuilder.ActionAt(rows, column, 100, 24));
        Assert.Equal(DefaultMouseMap.FileHistorySelectButton, FileHistoryFrameBuilder.ActionAt(rows + 1, column, 100, 24));
        Assert.Null(FileHistoryFrameBuilder.ActionAt(rows + 1, 60, 100, 24));
        Assert.Null(FileHistoryFrameBuilder.ActionAt(rows + 2, column, 100, 24));
    }

    [Theory]
    [InlineData(200, "aaaaaaa 2026-11-02 09:30 Ann Example      commit subject")]
    [InlineData(150, "aaaaaaa 2026-11-02 Ann Example      commit subject")]
    [InlineData(120, "aaaaaaa Ann Example      commit subject")]
    [InlineData(100, "aaaaaaa Ann Exam\u2026 commit subject")]
    [InlineData(80, "aaaaaaa commit subject")]
    public void GivenAScreenWidth_WhenRendering_ThenTheRowNamesTheAuthorUntilTheSubjectNeedsTheRoom(
        int width,
        string row)
    {
        var state = StateOf(HistoryCommits.Entry("commit subject"));

        var frame = FileHistoryFrameBuilder.Build(state, width, 24, GraphGlyphSet.Unicode);

        Assert.Contains(row, frame!.Lines[1].Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GivenAMultiLineMessage_WhenRendering_ThenTheDetailsOfTheDetailsTabStandAboveTheDiff(bool isLineHistory)
    {
        var state = StateOf(HistoryCommits.Entry("subject\n\nfirst body line\nsecond body line")) with
        {
            Range = isLineHistory ? new LineRange(1, 2) : null,
            Diff = Diff("+added line"),
        };

        var right = RightColumn(FileHistoryFrameBuilder.Build(state, 120, 40, GraphGlyphSet.Unicode)!);

        Assert.Equal(
            [
                $"commit    {new string('a', 40)}",
                "author    Ann Example <ann@example.com>  2026-11-02 09:30 +02:00",
                "parents   none (root commit)",
                string.Empty,
                "  subject",
                string.Empty,
                "  first body line",
                "  second body line",
            ],
            right.Take(8));
        Assert.StartsWith("───", right[8], StringComparison.Ordinal);
        Assert.Equal("+added line", right[9].TrimStart());
    }

    [Fact]
    public void GivenALongSubject_WhenRendering_ThenItWrapsAndNoWordIsLost()
    {
        var words = Enumerable.Range(0, 30).Select(index => $"word{index:00}").ToList();
        var state = StateOf(HistoryCommits.Entry(string.Join(' ', words)));

        var right = RightColumn(FileHistoryFrameBuilder.Build(state, 100, 40, GraphGlyphSet.Unicode)!);

        var shown = string.Join(' ', right).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(words, shown.Where(word => word.StartsWith("word", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(80, 12)]
    [InlineData(100, 9)]
    public void GivenASmallTerminalAndALongMessage_WhenScrolling_ThenTheDiffStaysOnScreenAndEveryLineCanBeRead(
        int width,
        int height)
    {
        var body = string.Join('\n', Enumerable.Range(0, 25).Select(index => $"body{index:00}"));
        var state = StateOf(HistoryCommits.Entry($"subject\n\n{body}")) with { Diff = Diff("+added line", "+more") };
        var overflow = FileHistoryFrameBuilder.RightSideOf(state, width, height, GraphGlyphSet.Unicode).DetailsOverflow;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var scroll = 0; scroll <= overflow; scroll++)
        {
            var frame = FileHistoryFrameBuilder.Build(state with { DiffScroll = scroll }, width, height, GraphGlyphSet.Unicode);

            var right = RightColumn(frame!);
            Assert.Contains(right, line => line.Contains("added line", StringComparison.Ordinal));
            Assert.All(frame!.Lines, line => Assert.Equal(frame.Width, TextWidth.Of(line.Text)));
            seen.UnionWith(right.Select(line => line.Trim()));
        }

        Assert.Contains("subject", seen);
        Assert.All(Enumerable.Range(0, 25), index => Assert.Contains($"body{index:00}", seen));
        var past = FileHistoryFrameBuilder.Build(state with { DiffScroll = overflow + 1 }, width, height, GraphGlyphSet.Unicode);
        Assert.DoesNotContain(RightColumn(past!), line => line.Contains("added line", StringComparison.Ordinal));
        Assert.Contains(RightColumn(past!), line => line.Contains("more", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenALongMessage_WhenRendering_ThenTheRuleSaysHowManyLinesAreBelow()
    {
        var body = string.Join('\n', Enumerable.Range(0, 30).Select(index => $"body{index}"));
        var state = StateOf(HistoryCommits.Entry($"subject\n\n{body}"));
        var overflow = FileHistoryFrameBuilder.RightSideOf(state, 100, 24, GraphGlyphSet.Unicode).DetailsOverflow;

        var right = RightColumn(FileHistoryFrameBuilder.Build(state, 100, 24, GraphGlyphSet.Unicode)!);

        Assert.Contains(right, line => line.Contains($"{overflow} more lines", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenAScrollPastTheDiff_WhenRendering_ThenTheLastDiffRowStaysShown()
    {
        var state = StateOf(HistoryCommits.Entry("subject")) with { Diff = Diff("+first", "+last"), DiffScroll = 40 };

        var right = RightColumn(FileHistoryFrameBuilder.Build(state, 120, 40, GraphGlyphSet.Unicode)!);

        Assert.Contains("+last", right.Select(line => line.TrimStart()));
    }

    [Fact]
    public void GivenAColumnTooNarrowForTheLabel_WhenRendering_ThenTheValueIsNotCutOff()
    {
        var state = StateOf(HistoryCommits.Entry("subject"));
        var seen = new StringBuilder();
        var overflow = FileHistoryFrameBuilder.RightSideOf(state, 46, 24, GraphGlyphSet.Unicode).DetailsOverflow;

        for (var scroll = 0; scroll <= overflow; scroll++)
        {
            var frame = FileHistoryFrameBuilder.Build(state with { DiffScroll = scroll }, 46, 24, GraphGlyphSet.Unicode);

            seen.Append(RightColumn(frame!)[0].Trim());
        }

        Assert.DoesNotContain('\u2026', seen.ToString());
    }

    private static FileHistoryState StateOf(FileHistoryEntry entry) =>
        new(new TabId(1), "a.txt", "HEAD", [entry]);

    // The rows right of the divider of the frame, without the action row, the hints and the edges.
    private static List<string> RightColumn(OverlayFrame frame) =>
        [.. frame.Lines
            .Skip(1)
            .SkipLast(3)
            .Select(line => line.Text.Split('│'))
            .Select(parts => parts[^2].TrimEnd())
            .Select(text => text.StartsWith(' ') ? text[1..] : text)];

    private static FileHistoryState State(int count) =>
        new(new TabId(1), "dir/a b.txt", "HEAD", [.. Enumerable.Range(0, count).Select(Entry)]);

    private static FileHistoryEntry Entry(int index) =>
        new(new string((char)('a' + (index % 20)), 40), "Ann", "2026-11-02", $"commit {index}", "dir/a b.txt", null, FileChangeKind.Modified);

    private static DiffDocument Diff(params string[] lines)
    {
        var rows = lines
            .Select(line => new DiffRow(
                line[0] == '+' ? DiffRowKind.Added : DiffRowKind.Removed,
                line[1..],
                null,
                null,
                0))
            .ToList();

        return new DiffDocument(rows, [], [], [], rows.Count);
    }
}
