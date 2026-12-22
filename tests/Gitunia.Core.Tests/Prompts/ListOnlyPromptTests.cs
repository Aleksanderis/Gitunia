using System.Collections.Immutable;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Prompts;
using Gitunia.Core.Shell;
using Xunit;

namespace Gitunia.Core.Tests.Prompts;

// A picker without a text field (the branch delete list): letters move instead of filtering.
[Trait("Os", "Independent")]
public class ListOnlyPromptTests
{
    [Theory]
    [InlineData("j", 1)]
    [InlineData("l", 1)]
    [InlineData("k", 0)]
    [InlineData("h", 0)]
    [InlineData("Right", 1)]
    [InlineData("Left", 0)]
    public void GivenTheList_WhenAMoveKeyIsPressed_ThenTheHighlightMovesAndStopsAtTheTop(string key, int expected)
    {
        var opened = Open();

        var update = PromptReducer.Reduce(opened, new PromptKeyPressedCommand(new KeyEvent(key)));

        Assert.Equal(expected, update.State.Prompt!.Picker!.Index);
        Assert.Equal(string.Empty, update.State.Prompt.Text);
    }

    [Theory]
    [InlineData("Right", 1)]
    [InlineData("Left", 0)]
    public void GivenTheSecondRowOrTheTop_WhenAnArrowIsPressed_ThenItMovesLikeItsLetter(string key, int expected)
    {
        var moved = PromptReducer.Reduce(Open(), new PromptKeyPressedCommand(new KeyEvent("j"))).State;
        var start = key == "Left" ? moved : Open();

        var update = PromptReducer.Reduce(start, new PromptKeyPressedCommand(new KeyEvent(key)));

        Assert.Equal(expected, update.State.Prompt!.Picker!.Index);
    }

    [Fact]
    public void GivenTheList_WhenAnotherLetterIsTyped_ThenNothingFiltersAndNothingChanges()
    {
        var opened = Open();

        var update = PromptReducer.Reduce(opened, new PromptKeyPressedCommand(new KeyEvent("x")));

        Assert.Same(opened, update.State);
    }

    [Fact]
    public void GivenTheList_WhenDrawn_ThenTheFirstRowIsHighlightedThePositionIsTheCountAndTheHintsNameTheLetters()
    {
        var popup = OpenPromptPopup.Of(Open().Prompt!);

        Assert.Equal("Delete branch", popup.Title);
        Assert.Equal("1/3", popup.Position);
        Assert.Equal(["Branch to delete at here"], popup.Lines);
        Assert.Null(popup.Input);
        Assert.Equal(["a", "b", "c"], popup.Details);
        Assert.Equal(0, popup.Highlight);
        var hints = popup.Hints.Select(hint => $"{hint.Keys} {hint.Label}");
        Assert.Equal(["Enter choose", "j/k/h/l/↓/↑/←/→ move", "Esc cancel"], hints);
    }

    private static ShellState Open()
    {
        ImmutableArray<PromptChoice> choices = [new("a", "a"), new("b", "b"), new("c", "c")];
        var request = new PromptRequest(
            "Delete branch",
            "Branch to delete at here",
            "choose",
            new Answer(),
            Choices: choices,
            ListOnly: true);

        return PromptReducer.Reduce(ShellState.Empty, new PromptRequestedCommand(request)).State;
    }

    private sealed record Answer : IPromptResult
    {
        public AppCommand Answered(PromptAnswer answer) => new SetKeyModeCommand(KeyMode.Normal);
    }
}
