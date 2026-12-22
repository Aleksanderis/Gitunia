using Gitunia.Core.Editing;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Text;
using Xunit;

namespace Gitunia.Core.Tests.Editing;

[Trait("Os", "Independent")]
public class TextFieldTests
{
    private const string Smile = "\U0001F600";

    [Fact]
    public void GivenPrintableKeyInTheMiddle_WhenApplying_ThenItIsInsertedAtTheCaret()
    {
        var edit = new TextField("fix", 1).Apply(new KeyEvent(":"));

        Assert.Equal(new TextField("f:ix", 2), edit);
    }

    [Fact]
    public void GivenCaretAtEnd_WhenTyping_ThenTheTextIsAppended()
    {
        Assert.Equal(new TextField("fix:", 4), new TextField("fix", PromptCaret.End).Apply(new KeyEvent(":")));
        Assert.Equal(new TextField("a", 1), new TextField(string.Empty, 0).Apply(new KeyEvent("a")));
    }

    [Fact]
    public void GivenBackspaceAndDelete_WhenApplying_ThenTheElementBeforeOrAfterTheCaretGoes()
    {
        Assert.Equal(new TextField("fx", 1), new TextField("fix", 2).Apply(new KeyEvent(KeyNames.Backspace)));
        Assert.Equal(new TextField("fx", 1), new TextField("fix", 1).Apply(new KeyEvent(KeyNames.Delete)));
        Assert.Equal(new TextField("a", 1), new TextField($"a{Smile}", PromptCaret.End).Apply(new KeyEvent(KeyNames.Backspace)));
        Assert.Equal(new TextField("a", 1), new TextField($"a{Smile}", 1).Apply(new KeyEvent(KeyNames.Delete)));
    }

    [Fact]
    public void GivenCaretAtTheEdges_WhenDeletingOutward_ThenNothingChanges()
    {
        Assert.Null(new TextField("fix", 0).Apply(new KeyEvent(KeyNames.Backspace)));
        Assert.Null(new TextField("fix", PromptCaret.End).Apply(new KeyEvent(KeyNames.Delete)));
        Assert.Null(new TextField(string.Empty, 0).Apply(new KeyEvent(KeyNames.Backspace)));
        Assert.Null(new TextField(string.Empty, 0).Apply(new KeyEvent(KeyNames.Left)));
        Assert.Null(new TextField(string.Empty, 0).Apply(new KeyEvent(KeyNames.Right)));
    }

    [Fact]
    public void GivenArrowsAndHomeEnd_WhenApplying_ThenTheCaretMovesByTextElement()
    {
        var text = $"a{Smile}b";

        Assert.Equal(new TextField(text, 1), new TextField(text, 3).Apply(new KeyEvent(KeyNames.Left)));
        Assert.Equal(new TextField(text, 0), new TextField(text, 1).Apply(new KeyEvent(KeyNames.Left)));
        Assert.Equal(new TextField(text, 3), new TextField(text, 1).Apply(new KeyEvent(KeyNames.Right)));
        Assert.Equal(new TextField(text, 0), new TextField(text, 3).Apply(new KeyEvent(KeyNames.Home)));
        Assert.Equal(new TextField(text, 4), new TextField(text, 0).Apply(new KeyEvent(KeyNames.End)));
        Assert.Equal(new TextField(text, 4, 0), new TextField(text, 3).Apply(new KeyEvent("a", KeyModifiers.Ctrl)));
        Assert.Equal(new TextField(text, 4), new TextField(text, 0).Apply(new KeyEvent("e", KeyModifiers.Ctrl)));
    }

    [Fact]
    public void GivenCaretInsideASurrogatePair_WhenApplying_ThenItSnapsToTheElementStart()
    {
        var edit = new TextField($"a{Smile}", 2).Apply(new KeyEvent("x"));

        Assert.Equal(new TextField($"ax{Smile}", 2), edit);
    }

    [Fact]
    public void GivenWordKeys_WhenApplying_ThenTheCaretAndDeletionFollowTheWordRules()
    {
        const string text = "foo.bar baz";

        Assert.Equal(new TextField(text, 8), new TextField(text, PromptCaret.End).Apply(new KeyEvent("Left", KeyModifiers.Ctrl)));
        Assert.Equal(new TextField(text, 3), new TextField(text, 0).Apply(new KeyEvent("Right", KeyModifiers.Ctrl)));
        Assert.Equal(new TextField(text, 4), new TextField(text, 8).Apply(new KeyEvent("b", KeyModifiers.Alt)));
        Assert.Equal(new TextField(text, 7), new TextField(text, 4).Apply(new KeyEvent("f", KeyModifiers.Alt)));
        Assert.Equal(new TextField("foo.bar ", 8), new TextField(text, PromptCaret.End).Apply(new KeyEvent("w", KeyModifiers.Ctrl)));
        Assert.Equal(new TextField("foo. baz", 4), new TextField(text, 4).Apply(new KeyEvent("d", KeyModifiers.Alt)));
    }

    [Fact]
    public void GivenCtrlUAndCtrlK_WhenApplying_ThenTheTextBeforeOrAfterTheCaretGoes()
    {
        Assert.Equal(new TextField("bug", 0), new TextField("fix bug", 4).Apply(new KeyEvent("u", KeyModifiers.Ctrl)));
        Assert.Equal(new TextField("fix ", 4), new TextField("fix bug", 4).Apply(new KeyEvent("k", KeyModifiers.Ctrl)));
        Assert.Null(new TextField(string.Empty, 0).Apply(new KeyEvent("u", KeyModifiers.Ctrl)));
        Assert.Null(new TextField("fix", PromptCaret.End).Apply(new KeyEvent("k", KeyModifiers.Ctrl)));
    }

    [Fact]
    public void GivenOtherKeys_WhenApplying_ThenTheyDoNotEdit()
    {
        Assert.Null(new TextField("fix", 1).Apply(new KeyEvent(KeyNames.Up)));
        Assert.Null(new TextField("fix", 1).Apply(new KeyEvent("x", KeyModifiers.Alt)));
    }

    [Fact]
    public void GivenCaretPastTheText_WhenClamping_ThenItIsTheTextLength()
    {
        Assert.Equal(3, PromptCaret.Clamp("fix", 99));
        Assert.Equal(0, PromptCaret.Clamp("fix", -4));
        Assert.Equal(0, PromptCaret.Clamp(string.Empty, PromptCaret.End));
    }

    [Fact]
    public void GivenCaret_WhenSplitting_ThenTheCellIsTheCharacterUnderItOrABlankAtTheEnd()
    {
        Assert.Equal(new CaretText("f", "i", "x"), PromptCaret.Split("fix", 1));
        Assert.Equal(new CaretText(string.Empty, "f", "ix"), PromptCaret.Split("fix", 0));
        Assert.Equal(new CaretText("fix", " ", string.Empty), PromptCaret.Split("fix", PromptCaret.End));
        Assert.Equal(new CaretText(string.Empty, " ", string.Empty), PromptCaret.Split(string.Empty, 0));
    }

    [Fact]
    public void GivenNarrowRoom_WhenSplitting_ThenTheCaretStaysVisibleAndTheTotalFits()
    {
        Assert.Equal(new CaretText("cdef", " ", string.Empty), PromptCaret.Split("abcdef", PromptCaret.End, 5));
        Assert.Equal(new CaretText("cd", "e", "fg"), PromptCaret.Split("abcdefgh", 4, 5));
        Assert.Equal(new CaretText(string.Empty, "a", "bcde"), PromptCaret.Split("abcdefgh", 0, 5));
    }

    [Fact]
    public void GivenWideCharacters_WhenSplitting_ThenNoneIsCutInHalf()
    {
        var split = PromptCaret.Split("\u4e2d\u6587\u5b57ab", 2, 5);

        Assert.Equal("\u5b57", split.Cell);
        Assert.True(DisplayWidth.Of(split.Before) + DisplayWidth.Of(split.Cell) + DisplayWidth.Of(split.After) <= 5);
    }

    [Fact]
    public void GivenShiftArrows_WhenApplying_ThenTheSelectionGrowsAndTypingReplacesIt()
    {
        var field = new TextField("fix bug", 4);

        var selected = field.Apply(new KeyEvent(KeyNames.End, KeyModifiers.Shift))!;

        Assert.Equal("bug", selected.SelectedText);
        Assert.Equal(new TextField("fix typo", 8), selected.Insert("typo"));
        Assert.Equal(new TextField("fix x", 5), selected.Apply(new KeyEvent("x")));
        Assert.Equal(new TextField("fix ", 4), selected.Apply(new KeyEvent(KeyNames.Backspace)));
    }

    [Fact]
    public void GivenASelection_WhenMovingWithoutShift_ThenItEndsAtThatEdge()
    {
        var selected = new TextField("fix bug", 7, 4);

        var moved = selected.Apply(new KeyEvent(KeyNames.Left));

        Assert.Equal(new TextField("fix bug", 4), moved);
    }

    [Fact]
    public void GivenTheKeysOfTheOwner_WhenApplying_ThenTheFieldLeavesThemAlone()
    {
        var field = new TextField("fix", 3, 0);

        Assert.Null(field.Apply(new KeyEvent(KeyNames.Enter)));
        Assert.Null(field.Apply(new KeyEvent("c", KeyModifiers.Ctrl)));
        Assert.Null(field.Apply(new KeyEvent("v", KeyModifiers.Ctrl)));
    }
}
