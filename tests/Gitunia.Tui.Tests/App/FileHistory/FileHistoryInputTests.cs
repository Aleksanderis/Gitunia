using Gitunia.App;
using Gitunia.Core;
using Gitunia.Core.Diff;
using Gitunia.Core.DiffPane;
using Gitunia.Core.FileHistory;
using Gitunia.Core.Keymap;
using Gitunia.Core.Mouse;
using Gitunia.Core.Shell;
using Gitunia.Core.Workspaces;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.History.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Tui.App.FileHistory;
using Gitunia.Tui.App.Panes;
using Gitunia.Tui.Tests.Fakes;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Terminal.Gui.Views;
using Xunit;

namespace Gitunia.Tui.Tests.App.FileHistory;

[Trait("Os", "Independent")]
public sealed class FileHistoryInputTests : IDisposable
{
    private ListView? _list;
    private readonly Dispatcher _host = new(AppState.Empty);
    private readonly List<AppEffect> _effects = [];

    public FileHistoryInputTests()
    {
        _host.EffectRaised += _effects.Add;
        _host.Dispatch(new OpenRepositoryCommand(Location()));
        _host.Dispatch(new ScreenResizedCommand(new ScreenExtent(100, 24), _host.Clock.GetUtcNow()));
        _effects.Clear();
    }

    public void Dispose() => _list?.Dispose();

    [Fact]
    public void GivenAFileUnderTheCursor_WhenTheOpenActionRuns_ThenTheHistoryOfThatFileIsRequestedFromItsRevision()
    {
        var opener = NewOpener(new FixedTarget(new FileHistoryTarget("dir/a b.txt", "abc")));

        var taken = opener.TryExecute(ActionIds.FileHistoryOpen, null);

        Assert.True(taken);
        var read = Assert.IsType<ReadFileHistoryEffect>(Assert.Single(_effects));
        Assert.Equal(("dir/a b.txt", "abc"), (read.Path, read.Revision));
        Assert.Equal(string.Empty, opener.Notice);
    }

    [Fact]
    public void GivenNoFileUnderTheCursor_WhenTheOpenActionRuns_ThenNothingStartsAndTheNoticeSaysWhy()
    {
        var opener = NewOpener(new FixedTarget(null));

        var taken = opener.TryExecute(ActionIds.FileHistoryOpen, null);

        Assert.True(taken);
        Assert.Empty(_effects);
        Assert.Equal(FileHistoryOpener.NoFileNotice, opener.Notice);
    }

    [Fact]
    public void GivenAnotherAction_WhenOfferedToTheOpener_ThenItIsNotTaken()
    {
        var opener = NewOpener(new FixedTarget(new FileHistoryTarget("a.txt", "HEAD")));

        Assert.False(opener.TryExecute(ActionIds.ListDown, null));
        Assert.Empty(_effects);
    }

    [Fact]
    public void GivenSelectedLines_WhenTheLineHistoryActionRuns_ThenTheRangeIsRequestedFromTheTargetRevision()
    {
        var lines = new FixedLines(new LineHistoryTarget("src/a.txt", "abc", new LineRange(4, 9), string.Empty));
        var opener = NewOpener(new FixedTarget(null), lines);

        var taken = opener.TryExecute(ActionIds.LineHistoryOpen, null);

        Assert.True(taken);
        var read = Assert.IsType<ReadFileHistoryEffect>(Assert.Single(_effects));
        Assert.Equal(("src/a.txt", "abc", new LineRange(4, 9)), (read.Path, read.Revision, read.Range!.Value));
    }

    [Fact]
    public void GivenNoUsableLines_WhenTheLineHistoryActionRuns_ThenNothingStartsAndTheNoticeSaysWhy()
    {
        var lines = new FixedLines(LineHistoryTarget.Refused(DiffLineRanges.UncommittedNotice));
        var opener = NewOpener(new FixedTarget(null), lines);

        var taken = opener.TryExecute(ActionIds.LineHistoryOpen, null);

        Assert.True(taken);
        Assert.Empty(_effects);
        Assert.Equal(DiffLineRanges.UncommittedNotice, opener.Notice);
    }

    [Fact]
    public void GivenAClosedHistory_WhenAnyActionIsOffered_ThenTheInputTakesNothingAndDrawsNothing()
    {
        var input = new FileHistoryInput(_host, GraphGlyphSet.Unicode);

        Assert.False(input.TryExecute(ActionIds.ListDown, null));
        Assert.False(input.IsOpen);
        Assert.Null(input.CurrentFrame());
    }

    [Fact]
    public void GivenAnOpenHistory_WhenActionsAreOffered_ThenTheyAreConsumedMoveTheHighlightAndEscCloses()
    {
        var input = Open(3);

        Assert.True(input.TryExecute(ActionIds.ListDown, null));
        Assert.Equal(1, _host.State.Shell.FileHistory.History!.SelectedIndex);
        Assert.NotNull(input.CurrentFrame());
        Assert.True(input.TryExecute(ActionIds.NavigateBack, null));
        Assert.False(input.IsOpen);
        Assert.Null(input.CurrentFrame());
    }

    [Fact]
    public void GivenAnOpenHistory_WhenClickingACommitRow_ThenItIsHighlightedAndNoActionIsReturned()
    {
        var input = Open(3);

        var view = input.OnLineClicked(3, 0, out var handled);

        Assert.True(handled);
        Assert.Null(view);
        Assert.Equal(2, _host.State.Shell.FileHistory.History!.SelectedIndex);
    }

    [Fact]
    public void GivenAnOpenHistory_WhenClickingTheChip_ThenItsMouseViewIsReturnedAndTheHighlightStays()
    {
        var input = Open(3);
        var actionLine = FileHistoryFrameLines() - 3;

        var view = input.OnLineClicked(actionLine, HintChipRows.StartColumn, out var handled);

        Assert.True(handled);
        Assert.Equal(DefaultMouseMap.FileHistorySelectButton, view);
        Assert.Equal(0, _host.State.Shell.FileHistory.History!.SelectedIndex);
    }

    [Fact]
    public void GivenAnOpenHistory_WhenClickingTheTitleOrTheFooter_ThenTheClickIsNotHandled()
    {
        var input = Open(3);

        input.OnLineClicked(0, 0, out var onTitle);
        input.OnLineClicked(FileHistoryFrameLines() - 2, 0, out var onFooter);

        Assert.False(onTitle);
        Assert.False(onFooter);
    }

    [Fact]
    public void GivenAnOpenHistory_WhenItsTabIsClosed_ThenTheActionPassesOnAndTheHistoryCloses()
    {
        var input = Open(2);
        var tab = _host.Workspace.ActiveTabId!.Value;
        _host.Dispatch(new CloseTabCommand(tab));

        var taken = input.TryExecute(ActionIds.ListDown, null);

        Assert.False(taken);
        Assert.False(input.IsOpen);
    }

    [Fact]
    public void GivenALongDiffLine_WhenScrollingSideways_ThenTheTextMovesByTheStepStopsAtTheEndAndZeroReturns()
    {
        var input = Open(2);
        var read = Assert.IsType<ReadFileHistoryDiffEffect>(_effects.Last());
        var text = string.Concat(Enumerable.Range(0, 30).Select(index => $"w{index:00}_"));
        var document = new DiffDocument(
            [new DiffRow(DiffRowKind.Added, text, null, 1, 0)],
            [],
            [],
            [],
            1);
        _host.Dispatch(new FileHistoryDiffLoaded(read.Generation, document));

        Assert.Contains("w00_", DiffLine(input), StringComparison.Ordinal);

        Assert.True(input.TryExecute(ActionIds.DiffScrollRight, null));
        Assert.Equal(DiffPaneRules.SidewaysStep, Column());
        Assert.DoesNotContain("w00_", DiffLine(input), StringComparison.Ordinal);
        Assert.Contains("w02_", DiffLine(input), StringComparison.Ordinal);

        input.TryExecute(ActionIds.DiffScrollRight, 2);
        Assert.Equal(3 * DiffPaneRules.SidewaysStep, Column());

        input.TryExecute(ActionIds.DiffScrollLeft, null);
        Assert.Equal(2 * DiffPaneRules.SidewaysStep, Column());

        input.TryExecute(ActionIds.DiffScrollRight, 99);
        Assert.Equal(text.Length - 1, Column());

        input.TryExecute(ActionIds.DiffScrollHome, null);
        Assert.Equal(0, Column());
        Assert.Contains("w00_", DiffLine(input), StringComparison.Ordinal);

        input.TryExecute(ActionIds.DiffScrollLeft, null);
        Assert.Equal(0, Column());
        Assert.True(input.IsOpen);

        input.TryExecute(ActionIds.DiffScrollRight, null);
        input.TryExecute(ActionIds.ListDown, null);
        Assert.Equal(0, Column());
    }

    [Fact]
    public void GivenALongMessageStillWithoutADiff_WhenScrollingDown_ThenTheScrollStopsAtTheEndOfTheMessage()
    {
        var tab = _host.Workspace.ActiveTabId!.Value;
        _host.Dispatch(new FileHistoryOpenRequested(tab, "a.txt", "HEAD"));
        var read = Assert.IsType<ReadFileHistoryEffect>(_effects.Last());
        var message = string.Join('\n', Enumerable.Range(0, 40).Select(index => $"line {index}"));
        _host.Dispatch(new FileHistoryLoaded(
            read.TabId,
            read.Generation,
            read.Path,
            read.Revision,
            [HistoryCommits.Entry(message)]));
        var input = new FileHistoryInput(_host, GraphGlyphSet.Unicode);

        input.TryExecute(ActionIds.DiffScrollDown, 500);

        var scroll = _host.State.Shell.FileHistory.History!.DiffScroll;
        Assert.True(scroll > 0);
        var lines = input.CurrentFrame()!.Lines.Select(line => line.Text).ToList();
        Assert.Contains(lines, line => line.Contains("line 39", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("more line", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenALongMessageAndALongDiff_WhenHalfPagingDown_ThenEveryDiffLineIsShownOnTheWay()
    {
        var tab = _host.Workspace.ActiveTabId!.Value;
        _host.Dispatch(new FileHistoryOpenRequested(tab, "a.txt", "HEAD"));
        var read = Assert.IsType<ReadFileHistoryEffect>(_effects.Last());
        var message = string.Join('\n', Enumerable.Range(0, 40).Select(index => $"line {index}"));
        _host.Dispatch(new FileHistoryLoaded(
            read.TabId,
            read.Generation,
            read.Path,
            read.Revision,
            [HistoryCommits.Entry(message)]));
        var diff = Assert.IsType<ReadFileHistoryDiffEffect>(_effects.Last());
        var rows = Enumerable.Range(0, 60)
            .Select(index => new DiffRow(DiffRowKind.Added, $"added{index:00}", null, index, 0))
            .ToList();
        _host.Dispatch(new FileHistoryDiffLoaded(diff.Generation, new DiffDocument(rows, [], [], [], rows.Count)));
        var input = new FileHistoryInput(_host, GraphGlyphSet.Unicode);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var press = 0; press < 40; press++)
        {
            foreach (var line in input.CurrentFrame()!.Lines.Where(line => line.Text.Contains("+added", StringComparison.Ordinal)))
            {
                seen.Add(line.Text.Split("+")[1][..7]);
            }

            input.TryExecute(ActionIds.DiffScrollHalfPageDown, null);
        }

        Assert.Equal(60, seen.Count);
    }

    private int Column() => _host.State.Shell.FileHistory.History!.DiffColumn;

    private static string DiffLine(FileHistoryInput input) =>
        input.CurrentFrame()!.Lines.Select(line => line.Text).First(line => line.Contains('+'));

    private int FileHistoryFrameLines() =>
        new FileHistoryInput(_host, GraphGlyphSet.Unicode).CurrentFrame()!.Lines.Count;

    private FileHistoryInput Open(int count)
    {
        var tab = _host.Workspace.ActiveTabId!.Value;
        _host.Dispatch(new FileHistoryOpenRequested(tab, "a.txt", "HEAD"));
        var read = Assert.IsType<ReadFileHistoryEffect>(_effects.Last());
        var entries = Enumerable.Range(0, count)
            .Select(index => new FileHistoryEntry(
                new string((char)('a' + index), 40),
                "Ann",
                "2026-11-02",
                $"commit {index}",
                "a.txt",
                null,
                FileChangeKind.Modified))
            .ToList();
        _host.Dispatch(new FileHistoryLoaded(read.TabId, read.Generation, read.Path, read.Revision, entries));

        return new FileHistoryInput(_host, GraphGlyphSet.Unicode);
    }

    private static RepositoryLocation Location()
    {
        var root = Path.Combine(Path.GetTempPath(), "gitunia-file-history-input");
        var gitDirectory = Path.Combine(root, ".git");

        return new RepositoryLocation(root, gitDirectory, gitDirectory, false, false);
    }

    private FileHistoryOpener NewOpener(IFileHistoryTargetSource target, ILineHistorySource? lines = null)
    {
        _list = new ListView();
        var visual = new VisualRangeInput(_host, new FakePaneLists(_list));

        return new FileHistoryOpener(_host, target, lines ?? new FixedLines(LineHistoryTarget.Refused("none")), visual);
    }

    private sealed class FixedLines(LineHistoryTarget target) : ILineHistorySource
    {
        public LineHistoryTarget Resolve() => target;
    }

    private sealed class FixedTarget(FileHistoryTarget? target) : IFileHistoryTargetSource
    {
        public FileHistoryTarget? FileUnderCursor() => target;
    }
}
