using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Xunit;

namespace Gitunia.Core.Tests.Keymap;

[Trait("Os", "Independent")]
public class KeymapEngineTests
{
    private static readonly string[] TypedKeys = ["j", "g", "<space>", "q", "5", "?", "G"];

    private static KeyFeeder CreateFeeder(string view = DefaultKeymap.GraphView) => new(new KeymapEngine(DefaultKeymap.Create()), view);

    [Theory]
    [InlineData(DefaultKeymap.DetailChangesView)]
    [InlineData(DefaultKeymap.DetailFilesView)]
    [InlineData(DefaultKeymap.WorkingUnstagedView)]
    [InlineData(DefaultKeymap.WorkingStagedView)]
    public void GivenFileList_WhenPressingPageKeys_ThenCtrlPagesTheListAndShiftPagesTheDiff(string view)
    {
        var feeder = CreateFeeder(view);

        Assert.Equal(ActionIds.ListHalfPageDown, feeder.Feed("Ctrl-d").Action);
        Assert.Equal(ActionIds.ListHalfPageUp, feeder.Feed("Ctrl-u").Action);
        Assert.Equal(ActionIds.DiffScrollHalfPageDown, feeder.Feed("D").Action);
        Assert.Equal(ActionIds.DiffScrollHalfPageUp, feeder.Feed("U").Action);
    }

    [Fact]
    public void GivenNormalMode_WhenPressingASingleKeyBinding_ThenTheActionFiresWithoutCount()
    {
        var feeder = CreateFeeder();

        var result = feeder.Feed("j");

        Assert.Equal(KeyOutcome.Action, result.Outcome);
        Assert.Equal(ActionIds.ListDown, result.Action);
        Assert.Null(result.Count);
    }

    [Fact]
    public void GivenChord_WhenPressingFirstKey_ThenItIsPendingAndSecondKeyCompletesIt()
    {
        var feeder = CreateFeeder();

        var first = feeder.Feed("g");
        var second = feeder.Feed("g");

        Assert.Equal(KeyOutcome.Pending, first.Outcome);
        Assert.True(first.State.HasPending);
        Assert.Equal(KeyOutcome.Action, second.Outcome);
        Assert.Equal(ActionIds.ListTop, second.Action);
        Assert.False(second.State.HasPending);
    }

    [Fact]
    public void GivenPendingChord_WhenContinuingLater_ThenItStillCompletesBecauseThereIsNoTimeout()
    {
        var feeder = CreateFeeder();
        feeder.Feed("g");

        var continued = feeder.Feed("t");

        Assert.Equal(ActionIds.TabNext, continued.Action);
    }

    [Fact]
    public void GivenPendingChord_WhenPressingEsc_ThenItIsCancelledAndNothingFires()
    {
        var feeder = CreateFeeder();
        feeder.Feed("g");

        var result = feeder.Feed(new KeyEvent(KeyNames.Escape));

        Assert.Equal(KeyOutcome.Cancelled, result.Outcome);
        Assert.False(result.State.HasPending);
        Assert.Equal(ActionIds.ListDown, feeder.Feed("j").Action);
    }

    [Fact]
    public void GivenPendingChord_WhenPressingAKeyThatContinuesNothing_ThenTheChordIsDiscarded()
    {
        var feeder = CreateFeeder();
        feeder.Feed("g");

        var result = feeder.Feed("x");

        Assert.Equal(KeyOutcome.Discarded, result.Outcome);
        Assert.False(result.State.HasPending);
    }

    [Fact]
    public void GivenNoPending_WhenPressingAnUnboundKey_ThenItIsUnbound()
    {
        var feeder = CreateFeeder();

        Assert.Equal(KeyOutcome.Unbound, feeder.Feed("x").Outcome);
    }

    [Fact]
    public void GivenACountPrefix_WhenPressingJ_ThenTheActionCarriesTheCount()
    {
        var feeder = CreateFeeder();

        var result = feeder.Feed("5j");

        Assert.Equal(ActionIds.ListDown, result.Action);
        Assert.Equal(5, result.Count);
        Assert.Null(feeder.State.Count);
    }

    [Fact]
    public void GivenMultiDigitCount_WhenPressingJ_ThenDigitsAreCombinedAndZeroContinuesTheCount()
    {
        var feeder = CreateFeeder();

        Assert.Equal(12, feeder.Feed("12j").Count);
        Assert.Equal(10, feeder.Feed("10j").Count);
    }

    [Fact]
    public void GivenCountBeforeAChord_WhenCompletingTheChord_ThenTheCountIsKept()
    {
        var feeder = CreateFeeder();

        var result = feeder.Feed("3gt");

        Assert.Equal(ActionIds.TabNext, result.Action);
        Assert.Equal(3, result.Count);
    }

    [Theory]
    [InlineData("L", true)]
    [InlineData("H", false)]
    [InlineData("gt", true)]
    [InlineData("gT", false)]
    public void GivenTabKey_WhenPressed_ThenItRunsTheTabAction(string keys, bool next)
    {
        var feeder = CreateFeeder();

        var result = feeder.Feed(keys);

        Assert.Equal(next ? ActionIds.TabNext : ActionIds.TabPrevious, result.Action);
    }

    [Theory]
    [InlineData("H", "tab.previous")]
    [InlineData("L", "tab.next")]
    public void GivenShiftTabKey_WhenResolvedInEveryNormalModeView_ThenOnlyTheGlobalRowUsesIt(string keys, string action)
    {
        var table = DefaultKeymap.Create();

        foreach (var view in table.Views)
        {
            var matches = table.EffectiveBindings(KeyMode.Normal, view)
                .Where(binding => binding.Sequence.ToString() == keys)
                .ToList();

            var single = Assert.Single(matches);
            Assert.Equal(action, single.Action.ToString());
            Assert.Equal(KeyBindingTable.GlobalView, single.View);
        }
    }

    [Fact]
    public void GivenCountInProgress_WhenPressingEsc_ThenTheCountIsDropped()
    {
        var feeder = CreateFeeder();
        feeder.Feed("4");

        var cancelled = feeder.Feed(new KeyEvent(KeyNames.Escape));

        Assert.Equal(KeyOutcome.Cancelled, cancelled.Outcome);
        Assert.Null(feeder.Feed("j").Count);
    }

    [Fact]
    public void GivenALeadingZero_WhenNoCountIsPending_ThenItIsNotACount()
    {
        var feeder = CreateFeeder();

        var result = feeder.Feed("0");

        Assert.Equal(KeyOutcome.Unbound, result.Outcome);
        Assert.Null(feeder.State.Count);
    }

    [Fact]
    public void GivenAnAbsurdlyLongCount_WhenTyped_ThenItIsClamped()
    {
        var feeder = CreateFeeder();

        var result = feeder.Feed("99999999999j");

        Assert.Equal(999_999, result.Count);
    }

    [Fact]
    public void GivenAltDigit_WhenPressed_ThenItIsATabBindingNotACount()
    {
        var feeder = CreateFeeder();

        var result = feeder.Feed("Alt-3");

        Assert.Equal(ActionIds.TabGoTo(3), result.Action);
        Assert.Null(result.Count);
    }

    [Fact]
    public void GivenControlWChord_WhenPressingDirection_ThenFocusActionFires()
    {
        var feeder = CreateFeeder();

        var result = feeder.Feed("Ctrl-w h");

        Assert.Equal(ActionIds.PaneFocusLeft, result.Action);
    }

    [Theory]
    [InlineData("Ctrl-h", "pane.focus-left")]
    [InlineData("Ctrl-j", "pane.focus-down")]
    [InlineData("Ctrl-k", "pane.focus-up")]
    [InlineData("Ctrl-l", "pane.focus-right")]
    public void GivenAltDirection_WhenPressed_ThenSameFocusActionAsControlWFires(string key, string action)
    {
        foreach (var view in new[] { DefaultKeymap.GraphView, KeyBindingTable.GlobalView })
        {
            var result = CreateFeeder(view).Feed(key);

            Assert.Equal(KeyOutcome.Action, result.Outcome);
            Assert.Equal(new ActionId(action), result.Action);
        }
    }

    [Theory]
    [InlineData("Ctrl-h", KeyMode.Insert)]
    [InlineData("Ctrl-j", KeyMode.Insert)]
    [InlineData("Ctrl-k", KeyMode.Insert)]
    [InlineData("Ctrl-l", KeyMode.Insert)]
    [InlineData("Ctrl-h", KeyMode.Visual)]
    [InlineData("Ctrl-l", KeyMode.Visual)]
    public void GivenTextEntryOrVisualMode_WhenPressingAltDirection_ThenNoFocusActionFires(string key, KeyMode mode)
    {
        var feeder = CreateFeeder();
        feeder.State = feeder.State.WithMode(mode);

        Assert.NotEqual(KeyOutcome.Action, feeder.Feed(key).Outcome);
    }

    [Fact]
    public void GivenLeaderChord_WhenPressingSpaceThenOO_ThenPickerOpens()
    {
        var feeder = CreateFeeder();

        Assert.Equal(ActionIds.PickerOpen, feeder.Feed("<space>oo").Action);
    }

    [Fact]
    public void GivenViewSpecificBinding_WhenPressedInAnotherView_ThenItDoesNotFire()
    {
        var feeder = CreateFeeder(DefaultKeymap.SidebarView);

        Assert.Equal(KeyOutcome.Unbound, feeder.Feed("@").Outcome);
        Assert.Equal(ActionIds.SidebarFilter, feeder.Feed("/").Action);
    }

    [Fact]
    public void GivenViewBindingShadowingAParent_WhenPressed_ThenTheMoreSpecificOneWins()
    {
        var graph = CreateFeeder();
        var detail = CreateFeeder(DefaultKeymap.DetailView);

        Assert.Equal(ActionIds.Cancel, graph.Feed(new KeyEvent(KeyNames.Escape)).Action);
        Assert.Equal(ActionIds.NavigateBack, detail.Feed(new KeyEvent(KeyNames.Escape)).Action);
    }

    [Theory]
    [InlineData(DefaultKeymap.GraphView)]
    [InlineData(DefaultKeymap.DetailView)]
    public void GivenAViewWithoutAChangedFileList_WhenPressingThePathStyleKeys_ThenNothingIsBound(string view)
    {
        Assert.NotEqual(ActionIds.FilesTogglePathStyle, CreateFeeder(view).Feed("<space>vn").Action);
        Assert.NotEqual(ActionIds.DiffMergeParent, CreateFeeder(view).Feed("<space>vp").Action);
    }

    [Fact]
    public void GivenTheDetailChangesView_WhenPressingThePathStyleKeys_ThenTheyActAndDetailKeysStillWork()
    {
        var feeder = CreateFeeder(DefaultKeymap.DetailChangesView);

        Assert.Equal(ActionIds.FilesTogglePathStyle, feeder.Feed("<space>vn").Action);
        Assert.Equal(ActionIds.DiffMergeParent, feeder.Feed("<space>vp").Action);
        Assert.Equal(ActionIds.DetailCollapse, CreateFeeder(DefaultKeymap.DetailChangesView).Feed("h").Action);
    }

    [Theory]
    [InlineData(DefaultKeymap.GraphView)]
    [InlineData(DefaultKeymap.DetailView)]
    [InlineData(DefaultKeymap.DetailChangesView)]
    [InlineData(DefaultKeymap.DetailFilesView)]
    [InlineData(DefaultKeymap.SidebarView)]
    [InlineData(DefaultKeymap.DiffView)]
    [InlineData(DefaultKeymap.WorkingUnstagedView)]
    [InlineData(DefaultKeymap.WorkingStagedView)]
    [InlineData(DefaultKeymap.WorkingUnstagedDiffView)]
    [InlineData(DefaultKeymap.WorkingStagedDiffView)]
    public void GivenAnyPane_WhenPressingBareHOrL_ThenNoPaneFocusActionRuns(string view)
    {
        List<ActionId?> crossing =
        [
            ActionIds.NavigateBack,
            ActionIds.DetailOpenDiff,
            ActionIds.WorkingTreeOpenDiff,
            ActionIds.GraphOpenDetails,
            ActionIds.PaneFocusLeft,
            ActionIds.PaneFocusRight,
        ];

        Assert.DoesNotContain(CreateFeeder(view).Feed("h").Action, crossing);
        Assert.DoesNotContain(CreateFeeder(view).Feed("l").Action, crossing);
    }

    [Theory]
    [InlineData(DefaultKeymap.GraphView)]
    [InlineData(DefaultKeymap.DetailView)]
    [InlineData(DefaultKeymap.SidebarView)]
    [InlineData(DefaultKeymap.DiffView)]
    [InlineData(DefaultKeymap.WorkingUnstagedView)]
    [InlineData(DefaultKeymap.WorkingStagedDiffView)]
    public void GivenAnyPane_WhenPressingTheCtrlDirections_ThenPaneFocusActionsRun(string view)
    {
        Assert.Equal(ActionIds.PaneFocusLeft, CreateFeeder(view).Feed("Ctrl-h").Action);
        Assert.Equal(ActionIds.PaneFocusDown, CreateFeeder(view).Feed("Ctrl-j").Action);
        Assert.Equal(ActionIds.PaneFocusUp, CreateFeeder(view).Feed("Ctrl-k").Action);
        Assert.Equal(ActionIds.PaneFocusRight, CreateFeeder(view).Feed("Ctrl-l").Action);
    }

    [Theory]
    [InlineData(DefaultKeymap.GraphView)]
    [InlineData(DefaultKeymap.DetailView)]
    [InlineData(DefaultKeymap.SidebarView)]
    [InlineData(DefaultKeymap.DiffView)]
    public void GivenAnyPane_WhenQIsPressed_ThenItQuitsInsteadOfGoingBack(string view)
    {
        Assert.Equal(ActionIds.AppQuit, CreateFeeder(view).Feed(new KeyEvent("q")).Action);
    }

    [Fact]
    public void GivenInsertMode_WhenTypingPrintableKeys_ThenTheyAreTextAndNeverBindings()
    {
        var feeder = CreateFeeder(DefaultKeymap.PickerView);
        feeder.State = feeder.State.WithMode(KeyMode.Insert);

        var typed = TypedKeys.Select(feeder.Feed).ToList();

        Assert.All(typed, result => Assert.Equal(KeyOutcome.TextInput, result.Outcome));
        Assert.Equal("jg q5?G", string.Concat(typed.Select(result => result.Text)));
    }

    [Fact]
    public void GivenInsertMode_WhenPressingAltAndCtrlCombos_ThenTheyActLikeBindings()
    {
        var feeder = CreateFeeder(DefaultKeymap.PickerView);
        feeder.State = feeder.State.WithMode(KeyMode.Insert);

        Assert.Equal(ActionIds.PickerPin, feeder.Feed("Alt-p").Action);
        Assert.Equal(ActionIds.PickerOpen, feeder.Feed("Ctrl-t").Action);
        Assert.Equal(ActionIds.TabGoTo(2), feeder.Feed("Alt-2").Action);
        Assert.Equal(ActionIds.PickerNext, feeder.Feed("Ctrl-j").Action);
        Assert.Equal(ActionIds.PickerPrevious, feeder.Feed("Ctrl-k").Action);
        Assert.Equal(ActionIds.PickerAccept, feeder.Feed("Enter").Action);
        Assert.Equal(ActionIds.PickerAccept, feeder.Feed("Ctrl-l").Action);
        Assert.Equal(ActionIds.Cancel, feeder.Feed("Esc").Action);
    }

    [Fact]
    public void GivenInsertMode_WhenPressingUnboundEditingKey_ThenItIsPassedOn()
    {
        var feeder = CreateFeeder(DefaultKeymap.PickerView);
        feeder.State = feeder.State.WithMode(KeyMode.Insert);

        Assert.Equal(KeyOutcome.Unbound, feeder.Feed("Backspace").Outcome);
    }

    [Fact]
    public void GivenCommandMode_WhenTyping_ThenPrintableKeysAreTextAndEnterExecutes()
    {
        var feeder = CreateFeeder();
        feeder.State = feeder.State.WithMode(KeyMode.Command);

        Assert.Equal(KeyOutcome.TextInput, feeder.Feed("t").Outcome);
        Assert.Equal(ActionIds.CommandExecute, feeder.Feed("Enter").Action);
    }

    [Fact]
    public void GivenConfirmMode_WhenPressing_ThenOnlyDialogKeysFire()
    {
        var feeder = CreateFeeder();
        feeder.State = feeder.State.WithMode(KeyMode.Confirm);

        Assert.Equal(KeyOutcome.Unbound, feeder.Feed("j").Outcome);
        Assert.Equal(ActionIds.ConfirmYes, feeder.Feed("y").Action);
        Assert.Equal(ActionIds.ConfirmNo, feeder.Feed("n").Action);
    }

    [Fact]
    public void GivenVisualMode_WhenMovingWithCounts_ThenMotionsWorkLikeNormal()
    {
        var feeder = CreateFeeder();
        feeder.State = feeder.State.WithMode(KeyMode.Visual);

        var result = feeder.Feed("3j");

        Assert.Equal(ActionIds.ListDown, result.Action);
        Assert.Equal(3, result.Count);
        Assert.Equal(KeyOutcome.Unbound, feeder.Feed("/").Outcome);
    }

    [Theory]
    [InlineData("h", "visual.char-left")]
    [InlineData("l", "visual.char-right")]
    [InlineData("w", "visual.word-next")]
    [InlineData("b", "visual.word-previous")]
    [InlineData("0", "visual.line-start")]
    [InlineData("$", "visual.line-end")]
    [InlineData("iw", "visual.select-word")]
    [InlineData("il", "visual.select-line")]
    [InlineData("Alt-v", "visual.toggle-chars")]
    public void GivenVisualMode_WhenPressingACharacterSelectionKey_ThenEveryDiffAndListViewRunsItsAction(string keys, string action)
    {
        var engine = new KeymapEngine(DefaultKeymap.Create());
        foreach (var view in new[] { DefaultKeymap.DiffView, DefaultKeymap.WorkingUnstagedDiffView, DefaultKeymap.WorkingStagedDiffView, DefaultKeymap.DetailView })
        {
            var feeder = new KeyFeeder(engine, view);
            feeder.State = feeder.State.WithMode(KeyMode.Visual);

            Assert.Equal(new ActionId(action), feeder.Feed(keys).Action);
        }
    }

    [Fact]
    public void GivenNormalMode_WhenPressingTheCharacterSelectionKeys_ThenOnlyAltVStartsItAndTheMotionKeysKeepTheirMeaning()
    {
        var feeder = new KeyFeeder(new KeymapEngine(DefaultKeymap.Create()), DefaultKeymap.DiffView);

        Assert.Equal(ActionIds.VisualToggleChars, feeder.Feed("Alt-v").Action);
        Assert.Equal(ActionIds.VisualToggle, feeder.Feed("v").Action);
        Assert.NotEqual(ActionIds.VisualCharRight, feeder.Feed("l").Action);
    }

    [Fact]
    public void GivenTheWorkingTreeDiffs_WhenPressingTheStagingChords_ThenEachSideHasItsOwnInNormalAndVisualMode()
    {
        var engine = new KeymapEngine(DefaultKeymap.Create());
        foreach (var mode in (KeyMode[])[KeyMode.Normal, KeyMode.Visual])
        {
            var unstaged = new KeyFeeder(engine, DefaultKeymap.WorkingUnstagedDiffView);
            unstaged.State = unstaged.State.WithMode(mode);
            var staged = new KeyFeeder(engine, DefaultKeymap.WorkingStagedDiffView);
            staged.State = staged.State.WithMode(mode);

            Assert.Equal(ActionIds.WorkingTreeStage, unstaged.Feed("<space>a").Action);
            Assert.Null(unstaged.Feed("<space>u").Action);
            Assert.Equal(ActionIds.WorkingTreeUnstage, staged.Feed("<space>u").Action);
            Assert.Null(staged.Feed("<space>a").Action);
        }
    }

    [Fact]
    public void GivenModeSwitch_WhenChordWasPending_ThenPendingIsDropped()
    {
        var feeder = CreateFeeder();
        feeder.Feed("2g");

        var switched = feeder.State.WithMode(KeyMode.Insert);

        Assert.False(switched.HasPending);
        Assert.Null(switched.Count);
    }

    [Fact]
    public void GivenAPrefixThatIsAlsoABinding_WhenLongerChordsExist_ThenTheLongerChordWins()
    {
        var table = new KeyBindingTable(
        [
            new KeyBinding(KeyMode.Normal, "Global", KeySequenceParser.Parse("g"), new ActionId("short")),
            new KeyBinding(KeyMode.Normal, "Global", KeySequenceParser.Parse("gg"), new ActionId("long")),
        ]);
        var feeder = new KeyFeeder(new KeymapEngine(table), "Global");

        Assert.Equal(KeyOutcome.Pending, feeder.Feed("g").Outcome);
        Assert.Equal(new ActionId("long"), feeder.Feed("g").Action);
        Assert.Single(table.FindConflicts(), conflict => conflict.Kind == BindingConflictKind.PrefixShadow);
    }

    [Fact]
    public void GivenPendingPrefix_WhenAskingForContinuations_ThenAllNextKeysAreListed()
    {
        var engine = new KeymapEngine(DefaultKeymap.Create());
        var feeder = new KeyFeeder(engine);
        feeder.Feed("g");

        var continuations = engine.Continuations(feeder.State, DefaultKeymap.GraphView);

        Assert.Equal(["T", "c", "d", "f", "g", "t"], continuations.Select(continuation => continuation.Key.Name).Order(StringComparer.Ordinal));
        Assert.Equal(ActionIds.ListTop, continuations.Single(continuation => continuation.Key.Name == "g").Action);
        Assert.All(continuations, continuation => Assert.False(continuation.HasMore));
    }

    [Theory]
    [InlineData(DefaultKeymap.DetailFilesView, "H", "g")]
    [InlineData(DefaultKeymap.DetailChangesView, "H", "g")]
    [InlineData(DefaultKeymap.WorkingUnstagedView, "H", "g")]
    [InlineData(DefaultKeymap.WorkingStagedView, "H", "g")]
    [InlineData(DefaultKeymap.DiffView, "L", "")]
    [InlineData(DefaultKeymap.WorkingUnstagedDiffView, "L", "")]
    [InlineData(DefaultKeymap.WorkingStagedDiffView, "L", "")]
    public void GivenLeaderPressedAtDefaultLevel_WhenAskingForContinuations_ThenHistoryAndBlameKeysAreListed(
        string view,
        string key,
        string group)
    {
        var engine = new KeymapEngine(DefaultKeymap.Create());
        var feeder = new KeyFeeder(engine);
        feeder.Feed("<space>");

        var names = engine.Continuations(feeder.State, view, CommandLevels.Default)
            .Select(continuation => continuation.Key.Name)
            .ToList();

        Assert.Contains(key, names);
        if (group.Length > 0)
        {
            Assert.Contains(group, names);
            feeder.Feed(group);
            var inGroup = engine.Continuations(feeder.State, view, CommandLevels.Default);
            Assert.Contains(inGroup, continuation => continuation.Action == ActionIds.BlameOpen);
        }
    }

    [Fact]
    public void GivenCtrlWPending_WhenAskingForContinuations_ThenDirectionResizeAndTabKeysAreListed()
    {
        var engine = new KeymapEngine(DefaultKeymap.Create());
        var feeder = new KeyFeeder(engine);
        feeder.Feed("Ctrl-w");

        var names = engine.Continuations(feeder.State, DefaultKeymap.GraphView).Select(continuation => continuation.Key.Name).Order(StringComparer.Ordinal);

        Assert.Equal(
            ["+", "-", "<", "=", ">", "Down", "Left", "Right", "Up", "c", "h", "j", "k", "l", "r", "w"], names);
    }
}
