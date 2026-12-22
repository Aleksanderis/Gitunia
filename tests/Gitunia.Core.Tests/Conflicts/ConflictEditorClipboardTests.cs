using Gitunia.Core.Editing;
using Gitunia.Core.Clipboard;
using Gitunia.Core.Conflicts;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Conflicts;
using Xunit;

namespace Gitunia.Core.Tests.Conflicts;

[Trait("Os", "Independent")]
public class ConflictEditorClipboardTests
{
    private const string Single = "top\n<<<<<<< HEAD\nA1\n=======\nB1\n>>>>>>> other\nend\n";

    private const string LongHunk = "top\n<<<<<<< HEAD\na\nb\nc\n=======\nx\ny\n>>>>>>> other\nend\n";

    [Fact]
    public void GivenAVisualSelectionInAVersionPane_WhenYankingRows_ThenTheLinesOfThatPaneAreCopied()
    {
        var state = State(LongHunk).ToggleVisual().MoveCursor(1);

        var yank = state.YankSelectedRows();

        Assert.Equal(new ConflictYank("a\nb", true), yank);
    }

    [Fact]
    public void GivenAFillerRowOfAShorterVersion_WhenYankingTheLine_ThenNothingIsCopied()
    {
        var state = State(LongHunk).FocusPane(ConflictPane.Theirs).MoveCursor(2);

        Assert.Null(state.YankLine());
    }

    [Fact]
    public void GivenACharacterRangeSelectedInTheResult_WhenYanking_ThenExactlyThoseCharactersAreCopied()
    {
        var state = State(Single).FocusPane(ConflictPane.Result).MoveToTop().ClickResultLine(0);

        var selected = state.ExtendResultSelection(0, 2);

        Assert.Equal(new ConflictYank("top", false), selected.YankResultSelection());
    }

    [Fact]
    public void GivenTypingWithASelection_WhenCutting_ThenTheSelectionLeavesTheResultAsOneUndoStep()
    {
        var typing = State(Single).FocusPane(ConflictPane.Result).MoveToTop().BeginEdit();
        var selected = typing.ExtendResultSelection(0, 2);

        var cut = selected.ApplyText(new TextCommandRun(TextCommand.Cut)).Editor;

        Assert.Equal("p\n<<<<<<< HEAD\nA1\n=======\nB1\n>>>>>>> other\nend\n", cut.ToText());
        Assert.True(cut.IsEditing);
        Assert.Equal(Single, cut.EndEdit().Undo().ToText());
    }

    [Fact]
    public void GivenAPasteInNormalMode_WhenPasting_ThenTheTextIsInsertedAfterTheCursorCharacterWithLineBreaksAndUndoTakesItBack()
    {
        var state = State(Single).FocusPane(ConflictPane.Result).MoveToTop();

        var pasted = state.ApplyText(new TextPasted("x\ny")).Editor;

        Assert.Equal("tx\nyop\n<<<<<<< HEAD\nA1\n=======\nB1\n>>>>>>> other\nend\n", pasted.ToText());
        Assert.Equal(1, pasted.UnresolvedCount);
        Assert.Equal(Single, pasted.Undo().ToText());
    }

    [Fact]
    public void GivenASelectionInTheResult_WhenTakingASideAndUntakingIt_ThenNothingStaysSelectedToCopy()
    {
        var state = State(Single).FocusPane(ConflictPane.Result).MoveToTop();
        var selected = state.Take(ConflictPick.Ours)
            .ApplyText(new TextCommandRun(TextCommand.ToggleSelect)).Editor
            .ApplyText(new TextDragged(2, 0)).Editor;

        var copy = selected.Untake().ApplyText(new TextCommandRun(TextCommand.Copy));

        Assert.DoesNotContain(copy.Text!.Effects, effect => effect is CopyToClipboardEffect);
    }

    private static ConflictEditorState State(string text) =>
        ConflictEditorState.Create(new TabId(1), "file.txt", ConflictParser.Parse(text).Parts!);
}
