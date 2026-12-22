using Gitunia.Core.Editing;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Overlays;
using Xunit;

namespace Gitunia.Core.Tests.Editing;

// ux-mouse.md: a click places the caret, a drag selects, a double-click selects a word in every one-line field.
[Trait("Os", "Independent")]
public sealed class TextFieldPointerTests
{
    private static TextField Point(TextField field, FieldPointerKind kind, int index) =>
        field.Apply(KeyEvent.Of(new FieldPointer(kind, index))) ?? field;

    [Fact]
    public void GivenASelection_WhenTheFieldIsClicked_ThenTheCaretMovesThereAndTheSelectionEnds()
    {
        var field = new TextField("fix the graph", 3, 0);

        var clicked = Point(field, FieldPointerKind.Place, 8);

        Assert.Equal(8, clicked.CaretColumn);
        Assert.Null(clicked.Selection);
    }

    [Fact]
    public void GivenACaret_WhenTheDragExtends_ThenTheSelectionKeepsItsOtherEnd()
    {
        var field = Point(new TextField("fix the graph"), FieldPointerKind.Place, 4);

        var forward = Point(field, FieldPointerKind.Extend, 7);
        var back = Point(forward, FieldPointerKind.Extend, 0);

        Assert.Equal("the", forward.SelectedText);
        Assert.Equal("fix ", back.SelectedText);
    }

    [Fact]
    public void GivenAWord_WhenItIsDoubleClicked_ThenTheWordIsSelected()
    {
        var field = Point(new TextField("fix the graph"), FieldPointerKind.Word, 5);

        Assert.Equal("the", field.SelectedText);
    }

    [Fact]
    public void GivenAPointerInAScrolledField_WhenAKeyFollows_ThenTheViewFollowsTheCaretAgain()
    {
        var clicked = new TextField("abcdef").Apply(KeyEvent.Of(new FieldPointer(FieldPointerKind.Place, 4, 2)))!;

        var typed = clicked.Apply(new KeyEvent("x"))!;

        Assert.Equal(2, clicked.First);
        Assert.Null(typed.First);
    }

    [Fact]
    public void GivenAHelpFilterNotBeingTyped_WhenItIsResumed_ThenItTakesTextWithWhatItHolds()
    {
        var accepted = OverlayState.OpenHelp("Graph", KeyMode.Normal)
            .OpenHelpFilter()
            .EditHelpFilter(new KeyEvent("q"))
            .AcceptHelpFilter();

        var resumed = accepted.ResumeHelpFilter();

        Assert.True(resumed.IsEditingHelpFilter);
        Assert.Equal("q", resumed.HelpFilter);
    }

    [Fact]
    public void GivenAnEmptyField_WhenItIsClickedOrDoubleClicked_ThenNothingChanges()
    {
        var field = new TextField();

        Assert.Null(field.Apply(KeyEvent.Of(new FieldPointer(FieldPointerKind.Place, 3))));
        Assert.Null(field.Apply(KeyEvent.Of(new FieldPointer(FieldPointerKind.Word, 0))));
    }
}
