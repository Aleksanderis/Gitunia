using Gitunia.Core.Editing;
using Gitunia.Core.Effects;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Overlays;
using Gitunia.Core.Prompts;
using Gitunia.Core.Shell;
using Gitunia.Core.Status;
using Gitunia.Core.Tests.Fixtures;
using Gitunia.Core.Workspaces.Tabs;
using Xunit;

namespace Gitunia.Core.Tests.Prompts;

[Trait("Os", "Independent")]
public class PromptReducerTests
{
    private static readonly DateTimeOffset Start = new(2026, 10, 18, 12, 0, 0, TimeSpan.Zero);

    private static readonly ConfirmPrompt AskDelete = new("Delete", ["x"], "y", "Delete");

    [Fact]
    public void GivenCaretMovedLeft_WhenTyping_ThenTheTextIsInsertedAtTheCaret()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "ac")).State;
        Assert.Equal(PromptCaret.End, state.Prompt!.Field.Caret);

        state = Press(state, new KeyEvent(KeyNames.Left));
        state = Press(state, new KeyEvent("b"));

        Assert.Equal("abc", state.Prompt!.Text);
        Assert.Equal(2, state.Prompt.Field.Caret);
    }

    [Fact]
    public void GivenAPickerWithATypedFilter_WhenOnlyTheCaretMoves_ThenTheHighlightAndCandidatesStay()
    {
        var state = Reduce(ShellState.Empty, Picker("origin", "backup", "bak")).State;
        state = Press(state, new KeyEvent("b"));
        state = Reduce(state, new PromptMovedCommand(1)).State;
        var before = state.Prompt!.Picker!;

        state = Press(state, new KeyEvent(KeyNames.Home));

        Assert.Equal(0, state.Prompt!.Field.Caret);
        Assert.Equal(before.Index, state.Prompt.Picker!.Index);
        Assert.Equal(before.Candidates, state.Prompt.Picker.Candidates);
    }

    [Fact]
    public void GivenARequest_WhenOpening_ThenThePromptIsOpenInInsertModeWithTheStartingText()
    {
        var update = Reduce(ShellState.Empty, Request(initialText: "alpha"));

        var prompt = update.State.Prompt!;
        Assert.Equal("Rename", prompt.Title);
        Assert.Equal("alpha", prompt.Text);
        Assert.Null(prompt.Picker);
        Assert.Equal(KeyMode.Insert, update.State.Mode);
        Assert.Equal(1, update.State.ModeChanges);
        Assert.Empty(update.Effects);
    }

    [Fact]
    public void GivenAnOpenPrompt_WhenAnotherIsRequested_ThenTheOpenOneIsKept()
    {
        var opened = Reduce(ShellState.Empty, Request(initialText: "first")).State;

        var update = Reduce(opened, Request(initialText: "second"));

        Assert.Same(opened, update.State);
    }

    [Fact]
    public void GivenAnOpenConfirmDialog_WhenAPromptIsRequested_ThenItReplacesTheDialog()
    {
        var asked = ShellReducer.Reduce(
            ShellState.Empty,
            new ConfirmRequestedCommand(AskDelete, new SetKeyModeCommand(KeyMode.Normal), null)).State;

        var update = Reduce(asked, Request());

        Assert.Null(update.State.Confirm);
        Assert.NotNull(update.State.Prompt);
        Assert.Equal(KeyMode.Insert, update.State.Mode);
    }

    [Fact]
    public void GivenTypedKeys_WhenPressed_ThenTheTextFollowsAndTheCaretStaysAtTheEnd()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "ab")).State;

        state = Press(state, new KeyEvent("c"));
        state = Press(state, new KeyEvent(KeyNames.Backspace));
        state = Press(state, new KeyEvent("d"));

        Assert.Equal("abd", state.Prompt!.Text);
    }

    [Fact]
    public void GivenText_WhenCtrlWAndCtrlUArePressed_ThenTheLastWordAndThenEverythingGo()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "one two")).State;

        state = Press(state, new KeyEvent("w", KeyModifiers.Ctrl));
        Assert.Equal("one ", state.Prompt!.Text);

        state = Press(state, new KeyEvent("u", KeyModifiers.Ctrl));
        Assert.Equal(string.Empty, state.Prompt!.Text);
    }

    [Fact]
    public void GivenAKeyThatDoesNotEdit_WhenPressed_ThenTheStateIsTheSame()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "ab")).State;

        var update = Reduce(state, new PromptKeyPressedCommand(new KeyEvent(KeyNames.Down)));

        Assert.Same(state, update.State);
    }

    [Fact]
    public void GivenNoPrompt_WhenKeysAcceptAndCancelArrive_ThenNothingChanges()
    {
        PromptCommand[] commands =
        [
            new PromptKeyPressedCommand(new KeyEvent("a")),
            new PromptAcceptedCommand(),
            new PromptCancelledCommand(),
        ];

        foreach (var command in commands)
        {
            var update = Reduce(ShellState.Empty, command);

            Assert.Same(ShellState.Empty, update.State);
            Assert.Null(update.Next);
            Assert.Empty(update.Effects);
        }
    }

    [Fact]
    public void GivenTypedText_WhenAccepting_ThenThePromptClosesAndItsResultIsReducedNext()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "x")).State;
        state = Press(state, new KeyEvent("y"));

        var update = Reduce(state, new PromptAcceptedCommand());

        Assert.Null(update.State.Prompt);
        Assert.Equal(KeyMode.Normal, update.State.Mode);
        var next = Assert.IsType<StatusPostedCommand>(update.Next);
        Assert.Equal("xy|", next.Text);
    }

    [Fact]
    public void GivenAPromptOpenedFromVisualMode_WhenItCloses_ThenVisualModeIsBack()
    {
        var visual = ShellState.Empty.WithMode(KeyMode.Visual);
        var opened = Reduce(visual, Request()).State;

        var accepted = Reduce(opened, new PromptAcceptedCommand());
        var cancelled = Reduce(opened, new PromptCancelledCommand());

        Assert.Equal(KeyMode.Visual, accepted.State.Mode);
        Assert.Equal(KeyMode.Visual, cancelled.State.Mode);
    }

    [Fact]
    public void GivenAnOpenPrompt_WhenCancelling_ThenItClosesWithoutAResult()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "x")).State;

        var update = Reduce(state, new PromptCancelledCommand());

        Assert.Null(update.State.Prompt);
        Assert.Equal(KeyMode.Normal, update.State.Mode);
        Assert.Null(update.Next);
    }

    [Fact]
    public void GivenAPromptAndAConfirmDialog_WhenTheDialogIsAnswered_ThenTheModeGoesBackToInsertAndThePromptStays()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "x")).State;
        state = ShellReducer.Reduce(
            state,
            new ConfirmRequestedCommand(AskDelete, new SetKeyModeCommand(KeyMode.Normal), null)).State;
        Assert.Equal(KeyMode.Confirm, state.Mode);

        var answered = ShellReducer.Reduce(state, new ConfirmAnsweredCommand(ConfirmAnswer.No)).State;

        Assert.Equal(KeyMode.Insert, answered.Mode);
        Assert.Equal("x", answered.Prompt!.Text);
    }

    [Fact]
    public void GivenADialogOverThePrompt_WhenThePromptIsCancelled_ThenTheDialogKeepsItsModeAndReturnsToTheOldOne()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "x")).State;
        state = ShellReducer.Reduce(
            state,
            new ConfirmRequestedCommand(AskDelete, new SetKeyModeCommand(KeyMode.Normal), null)).State;

        var cancelled = Reduce(state, new PromptCancelledCommand()).State;
        Assert.Null(cancelled.Prompt);
        Assert.Equal(KeyMode.Confirm, cancelled.Mode);

        var answered = ShellReducer.Reduce(cancelled, new ConfirmAnsweredCommand(ConfirmAnswer.No)).State;
        Assert.Equal(KeyMode.Normal, answered.Mode);
    }

    [Fact]
    public void GivenAPicker_WhenOpening_ThenEveryChoiceIsACandidateAndTheFirstIsHighlighted()
    {
        var update = Reduce(ShellState.Empty, Picker("origin", "backup"));

        var picker = update.State.Prompt!.Picker!;
        Assert.Equal(["origin", "backup"], picker.Candidates.Select(choice => choice.Value));
        Assert.Equal(0, picker.Index);
    }

    [Fact]
    public void GivenAPicker_WhenTyping_ThenOnlyMatchingCandidatesRemainAndTheHighlightResets()
    {
        var state = Reduce(ShellState.Empty, Picker("origin", "backup", "bak")).State;
        state = Reduce(state, new PromptMovedCommand(1)).State;
        Assert.Equal(1, state.Prompt!.Picker!.Index);

        state = Press(state, new KeyEvent("b"));
        state = Press(state, new KeyEvent("a"));

        var picker = state.Prompt!.Picker!;
        Assert.Equal("ba", state.Prompt.Text);
        Assert.Equal(["backup", "bak"], picker.Candidates.Select(choice => choice.Value).Order());
        Assert.Equal(0, picker.Index);
    }

    [Fact]
    public void GivenAPicker_WhenMovingUpFromTheFirst_ThenTheHighlightStaysOnTheFirst()
    {
        var state = Reduce(ShellState.Empty, Picker("origin", "backup")).State;

        state = Reduce(state, new PromptMovedCommand(-1)).State;

        Assert.Equal(0, state.Prompt!.Picker!.Index);
        Assert.Equal(string.Empty, state.Prompt.Text);
    }

    [Fact]
    public void GivenAPicker_WhenTheFilterActionsMoveIt_ThenTheHighlightAdvancesAndStopsAtTheEnds()
    {
        var state = Reduce(ShellState.Empty, Picker("a", "b", "c")).State;

        state = Reduce(state, new PromptMovedCommand(1)).State;
        state = Reduce(state, new PromptMovedCommand(1)).State;
        state = Reduce(state, new PromptMovedCommand(1)).State;

        Assert.Equal(2, state.Prompt!.Picker!.Index);
        Assert.Equal(1, Reduce(state, new PromptMovedCommand(-1)).State.Prompt!.Picker!.Index);
    }

    [Theory]
    [InlineData(KeyNames.Down)]
    [InlineData(KeyNames.Up)]
    [InlineData(KeyNames.Tab)]
    public void GivenAPicker_WhenAMoveKeyIsTyped_ThenItIsNoTextAndMovesNothing(string name)
    {
        var state = Reduce(ShellState.Empty, Picker("a", "b", "c")).State;

        var typed = Press(state, new KeyEvent(name));

        Assert.Equal(0, typed.Prompt!.Picker!.Index);
        Assert.Equal(state.Prompt!.Text, typed.Prompt.Text);
    }

    [Fact]
    public void GivenNoPicker_WhenTheFilterActionsMove_ThenNothingChanges()
    {
        var state = Reduce(ShellState.Empty, Request()).State;

        Assert.Same(state, Reduce(state, new PromptMovedCommand(1)).State);
    }

    [Fact]
    public void GivenAHighlightedCandidate_WhenAccepting_ThenTheAnswerCarriesItsValueAndTheTypedFilter()
    {
        var state = Reduce(ShellState.Empty, Picker("origin", "backup")).State;
        state = Reduce(state, new PromptMovedCommand(1)).State;

        var update = Reduce(state, new PromptAcceptedCommand());

        var next = Assert.IsType<StatusPostedCommand>(update.Next);
        Assert.Equal("|backup", next.Text);
        Assert.Null(update.State.Prompt);
    }

    [Fact]
    public void GivenNoMatchingCandidate_WhenAccepting_ThenThePromptStaysOpenWithAWarning()
    {
        var state = Reduce(ShellState.Empty, Picker("origin")).State;
        state = Press(state, new KeyEvent("z"));

        var update = Reduce(state, new PromptAcceptedCommand());

        Assert.Same(state, update.State);
        Assert.Null(update.Next);
        var post = Assert.IsType<PostStatusEffect>(Assert.Single(update.Effects));
        Assert.Equal("No matching remote", post.Text);
        Assert.Equal(StatusSeverity.Warning, post.Severity);
    }

    [Fact]
    public void GivenATextPrompt_WhenDrawn_ThenThePopupShowsTheFieldAndTheAcceptLabel()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "alpha")).State;

        var popup = OpenPromptPopup.Of(state.Prompt!);

        Assert.Equal("Rename", popup.Title);
        Assert.Equal(["What for"], popup.Lines);
        Assert.Equal("alpha", popup.Input);
        Assert.Equal("Enter save   Esc cancel", popup.Hint);
    }

    [Fact]
    public void GivenAPicker_WhenDrawn_ThenThePopupListsTheCandidatesAndOffersSelectOnlyForSeveral()
    {
        var several = Reduce(ShellState.Empty, Picker("origin", "backup")).State.Prompt!;
        var single = Reduce(ShellState.Empty, Picker("origin")).State.Prompt!;
        var none = Press(Reduce(ShellState.Empty, Picker("origin")).State, new KeyEvent("z")).Prompt!;

        var severalPopup = OpenPromptPopup.Of(several);

        Assert.Equal(["origin", "backup"], severalPopup.Details);
        Assert.Equal(0, severalPopup.Highlight);
        Assert.Equal("1/2", severalPopup.Position);
        Assert.Contains("Ctrl-j/k/↑/↓ move", severalPopup.Hint, StringComparison.Ordinal);
        Assert.DoesNotContain("Ctrl-j/k/↑/↓", OpenPromptPopup.Of(single).Hint, StringComparison.Ordinal);
        var nonePopup = OpenPromptPopup.Of(none);
        Assert.Empty(nonePopup.Details);
        Assert.Equal("No matching remote", nonePopup.EmptyText);
        Assert.Equal(-1, nonePopup.Highlight);
        Assert.Null(nonePopup.Position);
    }

    [Fact]
    public void GivenEveryConcretePromptCommand_WhenReducing_ThenTheReducerHasACaseForIt()
    {
        var commands = ConcreteSubtypes.InstancesOf<PromptCommand>();
        Assert.NotEmpty(commands);

        foreach (var command in commands)
        {
            try
            {
                PromptReducer.Reduce(ShellState.Empty, command);
            }
            catch (UnhandledCommandException)
            {
                Assert.Fail($"{command.GetType().Name} has no case in PromptReducer");
            }
            catch (Exception)
            {
                // The empty command was handled by its case and tripped over its empty fields.
            }
        }
    }

    [Fact]
    public void GivenAOneKeyPrompt_WhenAListedKeyIsPressed_ThenItClosesAndAnswersWithThatChoice()
    {
        var opened = Reduce(ShellState.Empty, KeyRequest()).State;

        var update = Reduce(opened, new PromptKeyPressedCommand(new KeyEvent("h")));

        Assert.Null(update.State.Prompt);
        Assert.Equal(KeyMode.Normal, update.State.Mode);
        var answered = Assert.IsType<StatusPostedCommand>(update.Next);
        Assert.Equal("|hard", answered.Text);
    }

    [Fact]
    public void GivenAOneKeyPrompt_WhenAnOptionIsClicked_ThenItClosesAndAnswersLikeItsKey()
    {
        var opened = Reduce(ShellState.Empty, KeyRequest()).State;

        var update = Reduce(opened, new PromptChoiceSelectedCommand(1));

        Assert.Null(update.State.Prompt);
        Assert.Equal("|hard", Assert.IsType<StatusPostedCommand>(update.Next).Text);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void GivenAOneKeyPrompt_WhenAClickNamesNoOption_ThenThePromptStaysOpen(int index)
    {
        var opened = Reduce(ShellState.Empty, KeyRequest()).State;

        var update = Reduce(opened, new PromptChoiceSelectedCommand(index));

        Assert.Same(opened.Prompt, update.State.Prompt);
        Assert.Null(update.Next);
    }

    [Fact]
    public void GivenAPicker_WhenTheWheelOrARowClickMovesTheHighlight_ThenItStopsAtTheEndsAndTheTextStays()
    {
        var opened = Reduce(ShellState.Empty, Picker("origin", "backup", "bak")).State;

        var down = Reduce(opened, new PromptMovedCommand(2)).State;
        var past = Reduce(down, new PromptMovedCommand(5)).State;
        var up = Reduce(past, new PromptMovedCommand(-1)).State;

        Assert.Equal(2, down.Prompt!.Picker!.Index);
        Assert.Equal(2, past.Prompt!.Picker!.Index);
        Assert.Equal(1, up.Prompt!.Picker!.Index);
        Assert.Equal(opened.Prompt!.Text, up.Prompt.Text);
    }

    [Fact]
    public void GivenAPromptWithoutCandidates_WhenTheWheelMoves_ThenNothingChanges()
    {
        var opened = Reduce(ShellState.Empty, Request(initialText: "a")).State;

        var update = Reduce(opened, new PromptMovedCommand(1));

        Assert.Same(opened.Prompt, update.State.Prompt);
    }

    [Fact]
    public void GivenAOneKeyPrompt_WhenAnotherKeyOrAModifiedKeyIsPressed_ThenThePromptStaysOpenAndNothingIsTyped()
    {
        var opened = Reduce(ShellState.Empty, KeyRequest()).State;

        var other = Reduce(opened, new PromptKeyPressedCommand(new KeyEvent("x")));
        var modified = Reduce(opened, new PromptKeyPressedCommand(new KeyEvent("h", KeyModifiers.Ctrl)));

        Assert.Same(opened.Prompt, other.State.Prompt);
        Assert.Null(other.Next);
        Assert.Same(opened.Prompt, modified.State.Prompt);
        Assert.Null(modified.Next);
    }

    [Fact]
    public void GivenAOneKeyPrompt_WhenEnterIsPressed_ThenItDoesNothingAndEscCancels()
    {
        var opened = Reduce(ShellState.Empty, KeyRequest()).State;

        var accepted = Reduce(opened, new PromptAcceptedCommand());
        var cancelled = Reduce(opened, new PromptCancelledCommand());

        Assert.Same(opened.Prompt, accepted.State.Prompt);
        Assert.Null(accepted.Next);
        Assert.Null(cancelled.State.Prompt);
        Assert.Null(cancelled.Next);
    }

    [Fact]
    public void GivenAOneKeyPrompt_WhenDrawn_ThenEachOptionIsListedWithItsKeyAndOnlyCancelIsHinted()
    {
        var opened = Reduce(ShellState.Empty, KeyRequest()).State;

        var popup = OpenPromptPopup.Of(opened.Prompt!);

        Assert.Null(popup.Input);
        Assert.Equal(["s  soft", "h  hard"], popup.Details);
        Assert.Single(popup.Hints);
    }

    [Fact]
    public void GivenARejectedTextAnswer_WhenThePromptIsReopened_ThenItHoldsTheTypedTextWithTheCaretAtTheEndAndTheReasonShows()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "bad name")).State;
        state = Press(state, new KeyEvent(KeyNames.Left));
        state = Reduce(state, new PromptAcceptedCommand()).State;
        Assert.Null(state.Prompt);

        var update = Reduce(state, new PromptReopenedCommand("Name taken"));

        Assert.Equal("bad name", update.State.Prompt!.Text);
        Assert.Equal(PromptCaret.End, update.State.Prompt.Field.Caret);
        Assert.Equal(KeyMode.Insert, update.State.Mode);
        var warning = Assert.IsType<PostStatusEffect>(Assert.Single(update.Effects));
        Assert.Equal("Name taken", warning.Text);
        Assert.Equal(StatusSeverity.Warning, warning.Severity);
    }

    [Fact]
    public void GivenAnotherPromptIsOpen_WhenAnAnswerIsRejected_ThenOnlyTheReasonShows()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "one")).State;
        state = Reduce(state, new PromptAcceptedCommand()).State;
        state = Reduce(state, Request(initialText: "two")).State;

        var update = Reduce(state, new PromptReopenedCommand("Name taken"));

        Assert.Equal("two", update.State.Prompt!.Text);
        Assert.Single(update.Effects);
    }

    [Fact]
    public void GivenAPickerAnswer_WhenItIsRejected_ThenThePromptStaysClosed()
    {
        var state = Reduce(ShellState.Empty, Picker("origin")).State;
        state = Reduce(state, new PromptAcceptedCommand()).State;

        var update = Reduce(state, new PromptReopenedCommand("No such remote"));

        Assert.Null(update.State.Prompt);
        Assert.Single(update.Effects);
    }

    [Fact]
    public void GivenAReopenedPrompt_WhenItIsRejectedAgain_ThenItReopensWithTheLatestText()
    {
        var state = Reduce(ShellState.Empty, Request(initialText: "a")).State;
        state = Reduce(state, new PromptAcceptedCommand()).State;
        state = Reduce(state, new PromptReopenedCommand("No")).State;
        state = Press(state, new KeyEvent("b"));
        state = Reduce(state, new PromptAcceptedCommand()).State;

        var update = Reduce(state, new PromptReopenedCommand("Still no"));

        Assert.Equal("ab", update.State.Prompt!.Text);
    }

    private static PromptRequest KeyRequest() =>
        new(
            "Reset",
            "Move main",
            string.Empty,
            new EchoResult(),
            KeyChoices: [new PromptKeyChoice("s", "soft", "soft"), new PromptKeyChoice("h", "hard", "hard")]);

    private static ShellUpdate Reduce(ShellState state, PromptRequest request) =>
        PromptReducer.Reduce(state, new PromptRequestedCommand(request));

    private static ShellUpdate Reduce(ShellState state, PromptCommand command) =>
        PromptReducer.Reduce(state, command);

    private static ShellState Press(ShellState state, KeyEvent key) =>
        PromptReducer.Reduce(state, new PromptKeyPressedCommand(key)).State;

    private static PromptRequest Request(string initialText = "") =>
        new("Rename", "What for", "save", new EchoResult(), initialText);

    private static PromptRequest Picker(params string[] values) =>
        new(
            "Pick",
            "What for",
            "choose",
            new EchoResult(),
            Choices: [.. values.Select(value => new PromptChoice(value, value))],
            NoMatch: "No matching remote",
            Owner: new TabId(1));

    // A result that is easy to read back: the status text is "<typed text>|<chosen value>".
    private sealed record EchoResult : IPromptResult
    {
        public AppCommand Answered(PromptAnswer answer) =>
            new StatusPostedCommand($"{answer.Text}|{answer.Choice}", StatusSeverity.Info, Start);
    }
}
