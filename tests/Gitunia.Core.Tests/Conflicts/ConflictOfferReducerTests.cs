using Gitunia.Core.Conflicts;
using Gitunia.Core.Discard;
using Gitunia.Core.Effects;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Operations;
using Gitunia.Core.Prompts;
using Gitunia.Core.Running;
using Gitunia.Core.Shell;
using Gitunia.Core.Status;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Conflicts.Models;
using Gitunia.Git.Operations.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;
using Xunit;
using static Gitunia.Tui.Tests.Rendering.WorkingTree.WorkingTreeEntries;

namespace Gitunia.Core.Tests.Conflicts;

// The dialog after an action that left conflicts, and the dialog of the discard key on a conflicted file.
[Trait("Os", "Independent")]
public class ConflictOfferReducerTests
{
    private static readonly StashHolder Stash = new("stash@{0}", "0123456789abcdef0123456789abcdef01234567");

    [Theory]
    [InlineData(1, false, "Your local changes conflict with the new version in 1 file.")]
    [InlineData(
        2,
        true,
        "Your local changes conflict with the new version in 2 files. They are also still in the stash.")]
    public void GivenConflictsLeftByAnAction_WhenReducing_ThenTheDialogOffersEnterToResolve(
        int count,
        bool isStashKept,
        string expected)
    {
        var (state, tab) = Opened(Conflict("c.txt"));

        var update = Reduce(state, new ConflictsLeft(tab, count, isStashKept));

        var request = Assert.IsType<ShowPromptEffect>(Assert.Single(update.Effects)).Request;
        Assert.Equal(expected, request.Context);
        Assert.Equal("later", request.CancelLabel);
        Assert.Null(request.Warning);
        var choice = Assert.Single(request.KeyChoices!.Value);
        Assert.Equal((KeyNames.Enter, "resolve", false), (choice.Key, choice.Text, choice.IsDestructive));
    }

    [Fact]
    public void GivenAnotherDialogIsOpen_WhenConflictsAreLeft_ThenNothingIsPutOnTop()
    {
        var (state, tab) = Opened(Conflict("c.txt"));
        var asked = AppReducer.Reduce(state, new PromptRequestedCommand(Ask(state, tab).Request)).State;
        Assert.True(asked.Shell.HasOverlay);

        var update = Reduce(asked, new ConflictsLeft(tab, 1, false));

        Assert.Empty(update.Effects);
    }

    [Fact]
    public void GivenTheActionsTabIsNotTheActiveOne_WhenConflictsAreLeft_ThenNoDialogOpens()
    {
        var (state, tab) = Opened(Conflict("c.txt"));
        var other = state with { Workspace = state.Workspace with { ActiveTabId = new TabId(99) } };

        var update = Reduce(other, new ConflictsLeft(tab, 1, false));

        Assert.Empty(update.Effects);
    }

    [Fact]
    public void GivenNoOperationAndAStash_WhenTheDiscardIsChecked_ThenBothChoicesAndTheStashAreNamed()
    {
        var (state, tab) = Opened(Conflict("c.txt"));

        var request = Ask(state, tab, Conflict("c.txt"), Stash).Request;

        Assert.Equal(
            [("resolve", false), ("discard my changes", true)],
            request.KeyChoices!.Value.Select(choice => (choice.Text, choice.IsDestructive)));
        Assert.Equal("d", request.KeyChoices.Value[1].Key);
        Assert.Contains("puts the committed version back", request.Context, StringComparison.Ordinal);
        Assert.EndsWith("Your stashed changes stay in stash@{0}.", request.Context, StringComparison.Ordinal);
        Assert.Null(request.Warning);
    }

    [Fact]
    public void GivenNoStashHoldsTheChanges_WhenTheDiscardIsChecked_ThenTheWarningSaysTheyCannotBeGotBack()
    {
        var (state, tab) = Opened(Conflict("c.txt"));

        var request = Ask(state, tab, Conflict("c.txt"), null).Request;

        Assert.Equal("No stash holds the incoming changes: they cannot be got back.", request.Warning);
        Assert.DoesNotContain("stash@", request.Context, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAnOperationInProgress_WhenTheDiscardIsChecked_ThenOnlyResolveIsOfferedAndAbortIsNamed()
    {
        var (state, tab) = Opened(Conflict("c.txt"));
        state = WithOperation(state, tab, RepositoryOperation.Merge);

        var request = Ask(state, tab, Conflict("c.txt"), null).Request;

        Assert.Equal("resolve", Assert.Single(request.KeyChoices!.Value).Text);
        Assert.Contains("A merge is in progress", request.Context, StringComparison.Ordinal);
        Assert.Contains(OperationKeys.Abort, request.Context, StringComparison.Ordinal);
        Assert.Null(request.Warning);
    }

    [Theory]
    [InlineData(ConflictOurs.Committed, "puts the committed version back")]
    [InlineData(ConflictOurs.Staged, "puts back the version you had staged")]
    [InlineData(ConflictOurs.Absent, "deletes the file, which the commit does not have")]
    [InlineData(ConflictOurs.StagedDeletion, "deletes the file, as you had staged")]
    public void GivenOurSideOfTheFile_WhenTheDiscardIsChecked_ThenTheDialogSaysWhatComesBack(
        ConflictOurs ours,
        string lost)
    {
        var (state, tab) = Opened(Conflict("c.txt"));

        var request = Ask(state, tab, Conflict("c.txt"), Stash, ours).Request;

        Assert.Contains(lost, request.Context, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenOneSideDeletedTheFile_WhenTheDiscardIsChecked_ThenTheMergetoolIsOffered()
    {
        var file = Conflict("c.txt", ConflictKind.DeletedByThem);
        var (state, tab) = Opened(file);

        var request = Ask(state, tab, file, Stash).Request;

        Assert.Equal("mergetool", request.KeyChoices!.Value[0].Text);
    }

    [Fact]
    public void GivenTheUserMovedOnWhileTheStashesWereRead_WhenTheDiscardIsChecked_ThenNoDialogOpens()
    {
        var (state, tab) = Opened(Conflict("c.txt"));
        var check = new ConflictDiscardChecked(tab, Conflict("c.txt"), null, ConflictOurs.Committed);
        var elsewhere = state with { Workspace = state.Workspace with { ActiveTabId = new TabId(99) } };
        var covered = AppReducer.Reduce(state, new PromptRequestedCommand(Ask(state, tab).Request)).State;

        Assert.Empty(Reduce(elsewhere, check).Effects);
        Assert.Empty(Reduce(covered, check).Effects);
    }

    [Theory]
    [InlineData(false, false, "the incoming changes", true)]
    [InlineData(true, false, "your changes", false)]
    [InlineData(false, true, "The merged commits still hold the incoming changes", false)]
    public void GivenWhereTheIncomingChangesAreKept_WhenTheDiscardIsChecked_ThenTheDialogWarnsOnlyWithoutACopy(
        bool isStashed,
        bool isSquash,
        string said,
        bool isWarned)
    {
        var file = Conflict("c.txt");
        var (state, tab) = Opened(file);
        var check = new ConflictDiscardChecked(
            tab,
            file,
            isStashed ? Stash : null,
            ConflictOurs.Committed,
            IsSquash: isSquash);

        var request = Assert.IsType<ShowPromptEffect>(Assert.Single(Reduce(state, check).Effects)).Request;

        Assert.Contains(said, request.Context, StringComparison.Ordinal);
        Assert.Equal(isWarned, request.Warning is not null);
    }

    [Fact]
    public void GivenTheDiscardDialog_WhenDIsAnswered_ThenOnlyThatFileIsRestoredWithoutASecondQuestion()
    {
        var (state, tab) = Opened(Conflict("c.txt"), Conflict("d.txt"));
        var file = Conflict("c.txt");

        var update = Reduce(state, new ConflictOfferAnswered(tab, ConflictOfferReducer.Discard, file, Stash));

        var effect = Assert.IsType<DiscardConflictEffect>(Assert.Single(update.Effects));
        Assert.Equal((file, Stash), (effect.File, effect.Stash));
        Assert.True(update.State.Workspace.FindTab(tab)!.Running.IsRunning(RunningOperationKind.Discard));
        Assert.Null(update.State.Shell.Confirm);
    }

    [Fact]
    public void GivenAFilePickedByARange_WhenTheDialogIsAnswered_ThenTheRangeStillEndsWithTheDiscard()
    {
        var answer = new ConflictAnswer(new TabId(1), Conflict("c.txt"), null, EndsRange: true);

        var command = answer.Answered(new PromptAnswer(string.Empty, ConflictOfferReducer.Discard));

        Assert.True(Assert.IsType<ConflictOfferAnswered>(command).EndsRange);
    }

    [Fact]
    public void GivenAnOperationStartedWhileTheDialogWasOpen_WhenDIsAnswered_ThenNothingIsDiscarded()
    {
        var (state, tab) = Opened(Conflict("c.txt"));
        state = WithOperation(state, tab, RepositoryOperation.Rebase);

        var answer = new ConflictOfferAnswered(tab, ConflictOfferReducer.Discard, Conflict("c.txt"), null);
        var update = Reduce(state, answer);

        var post = Assert.IsType<PostStatusEffect>(Assert.Single(update.Effects));
        Assert.Equal(StatusSeverity.Warning, post.Severity);
        Assert.Contains("nothing was discarded", post.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GivenAScreenTooSmallToReadTheDialog_WhenDIsPressed_ThenNothingIsDiscarded()
    {
        var (state, tab) = Opened(Conflict("c.txt"));
        var tiny = new ScreenResizedCommand(new ScreenExtent(20, 5), DateTimeOffset.UnixEpoch);
        state = AppReducer.Reduce(state, tiny).State;
        var request = Ask(state, tab, Conflict("c.txt"), null).Request;
        state = AppReducer.Reduce(state, new PromptRequestedCommand(request)).State;

        var update = AppReducer.Reduce(state, new PromptKeyPressedCommand(new KeyEvent("d")));

        var post = Assert.IsType<PostStatusEffect>(Assert.Single(update.Effects));
        Assert.StartsWith("The screen is too small to ask", post.Text, StringComparison.Ordinal);
        Assert.Null(update.State.Shell.Prompt);
    }

    [Fact]
    public void GivenAConflictedFile_WhenDiscardingIt_ThenTheStashesAreReadFirst()
    {
        var (state, tab) = Opened(Conflict("c.txt"));
        state = AppReducer.Reduce(state, new TabCommand(tab, new OpenWorkingTreeCommand())).State;
        state = AppReducer.Reduce(state, new TabCommand(tab, new FocusPaneCommand(PaneKind.WorkingUnstaged))).State;

        var update = AppReducer.Reduce(state, new DiscardRequested(tab));

        var effect = Assert.IsType<CheckConflictDiscardEffect>(Assert.Single(update.Effects));
        Assert.Equal("c.txt", effect.File.Path);
    }

    private static AppUpdate Reduce(AppState state, ConflictOfferCommand command) =>
        ConflictOfferReducer.Reduce(state, state.Workspace.FindTab(command.TabId)!, command);

    private static ShowPromptEffect Ask(AppState state, TabId tab) =>
        Assert.IsType<ShowPromptEffect>(
            Assert.Single(Reduce(state, new ConflictsLeft(tab, 1, false)).Effects));

    private static ShowPromptEffect Ask(
        AppState state,
        TabId tab,
        StatusEntry file,
        StashHolder? stash,
        ConflictOurs ours = ConflictOurs.Committed) =>
        Assert.IsType<ShowPromptEffect>(
            Assert.Single(Reduce(state, new ConflictDiscardChecked(tab, file, stash, ours)).Effects));

    private static AppState WithOperation(AppState state, TabId tab, RepositoryOperation operation)
    {
        var info = new OperationInfo(operation, null, null, null, null, null, null, null);

        return AppReducer.Reduce(state, new TabCommand(tab, new OperationLoadedCommand(info))).State;
    }

    private static Opening Opened(params StatusEntry[] entries)
    {
        var root = Path.Combine(Path.GetTempPath(), "gitunia-conflict-offer-tests", "alpha");
        var gitDirectory = Path.Combine(root, ".git");
        var location = new RepositoryLocation(root, gitDirectory, gitDirectory, false, false);
        var state = AppReducer.Reduce(AppState.Empty, new OpenRepositoryCommand(location)).State;
        var tab = state.Workspace.Tabs[0].Id;
        state = AppReducer.Reduce(state, new TabCommand(tab, new WorkingTreeLoadedCommand(Snapshot(entries)))).State;

        return new Opening(state, tab);
    }

    private sealed record Opening(AppState State, TabId Tab);
}
