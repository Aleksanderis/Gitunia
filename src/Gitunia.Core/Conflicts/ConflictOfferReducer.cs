using System.Collections.Immutable;
using Gitunia.Core.Discard;
using Gitunia.Core.Effects;
using Gitunia.Core.Input;
using Gitunia.Core.Keymap;
using Gitunia.Core.Overlays;
using Gitunia.Core.Prompts;
using Gitunia.Core.Status;
using Gitunia.Core.Text;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Conflicts;

/// <summary>The two dialogs that lead to the resolver (after an action, and on discard), as pure transitions.</summary>
public static class ConflictOfferReducer
{
    /// <summary>The choice that opens the resolver.</summary>
    public const string Resolve = "resolve";

    /// <summary>The choice that asks to discard the local changes.</summary>
    public const string Discard = "discard";

    private const string Title = "Conflicts";

    private static readonly string OperationStarted =
        $"An operation is in progress now: {UiTexts.NothingWas("discarded")}";
    private const string DiscardKey = "d";
    private const string DiscardLabel = "discard my changes";

    /// <summary>Applies a command to its tab.</summary>
    public static AppUpdate Reduce(AppState state, RepositoryState tab, ConflictOfferCommand command) => command switch
    {
        ConflictsLeft left => new AppUpdate(state, Offer(state, tab, left)),
        ConflictDiscardChecked discard => new AppUpdate(state, Offer(state, tab, discard)),
        ConflictOfferAnswered answered => Answer(state, tab, answered),
        _ => throw new UnhandledCommandException(command),
    };

    private static ImmutableArray<AppEffect> Offer(AppState state, RepositoryState tab, ConflictsLeft left)
    {
        if (left.Count == 0 || !CanAsk(state, tab))
        {
            return [];
        }

        var request = new PromptRequest(
            Title,
            ConflictOfferTexts.Left(left.Count, left.IsStashKept),
            string.Empty,
            new ConflictAnswer(tab.Id, null),
            Owner: tab.Id,
            KeyChoices: [new PromptKeyChoice(KeyNames.Enter, ResolveLabel(tab, null), Resolve)],
            CancelLabel: HintVerb.Later);

        return [new ShowPromptEffect(request)];
    }

    private static ImmutableArray<AppEffect> Offer(
        AppState state,
        RepositoryState tab,
        ConflictDiscardChecked checkedFile)
    {
        // The stashes were read in the background: the user may be elsewhere by now.
        if (!CanAsk(state, tab))
        {
            return [];
        }

        var file = checkedFile.File;
        var operation = tab.Operation?.Kind;
        List<PromptKeyChoice> choices = [new(KeyNames.Enter, ResolveLabel(tab, file), Resolve)];
        if (operation is null)
        {
            choices.Add(new(DiscardKey, DiscardLabel, Discard, IsDestructive: true));
        }

        var request = new PromptRequest(
            Title,
            ConflictOfferTexts.Discard(file, operation, checkedFile),
            string.Empty,
            new ConflictAnswer(tab.Id, file, checkedFile.Stash, checkedFile.EndsRange),
            Owner: tab.Id,
            KeyChoices: [.. choices],
            Warning: ConflictOfferTexts.NoCopy(operation, checkedFile));

        return [new ShowPromptEffect(request)];
    }

    // A dialog about a tab opens over that tab only, and on top of nothing.
    private static bool CanAsk(AppState state, RepositoryState tab) =>
        state.Workspace.ActiveTabId == tab.Id && !state.Shell.HasOverlay;

    // The dialog was the question: the d key discards. An operation started meanwhile keeps the file.
    private static AppUpdate Answer(AppState state, RepositoryState tab, ConflictOfferAnswered answered)
    {
        if (answered is { Choice: Discard, File: { } file })
        {
            if (tab.Operation is not null)
            {
                return new AppUpdate(state, [new PostStatusEffect(OperationStarted, StatusSeverity.Warning)]);
            }

            var target = new DiscardConflictFile(file, answered.Stash);

            return AppReducer.Reduce(state, new DiscardConfirmed(tab.Id, target, answered.EndsRange));
        }

        var action = CanResolve(tab, answered.File) ? ActionIds.ConflictOpen : ActionIds.ToolMergetool;
        var invoked = new ActionInvoked(action, null, new InputFocus(OverlayKind.None, false));

        return InputReducer.Reduce(state, invoked);
    }

    private static bool CanResolve(RepositoryState tab, StatusEntry? file) =>
        file is null
            ? ConflictEditorSupport.AnyCanOpen(tab.WorkingTree)
            : ConflictEditorSupport.CanOpen(file.Conflict);

    // Where the editor cannot take the file (one side deleted it), the mergetool is what works.
    private static string ResolveLabel(RepositoryState tab, StatusEntry? file) =>
        CanResolve(tab, file) ? HintVerb.Resolve : "mergetool";
}
