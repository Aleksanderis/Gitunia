using Gitunia.App.Staging;
using Gitunia.Core;
using Gitunia.Core.Conflicts;
using Gitunia.Core.Discard;
using Gitunia.Core.Status;
using Gitunia.Core.Text;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Conflicts;
using Gitunia.Git.Status.Models;

namespace Gitunia.App.Conflicts;

/// <summary>Runs the effects of the conflict dialogs off the UI thread.</summary>
/// <param name="leftovers">Reads the stashes and drops a conflict.</param>
/// <param name="refresher">Reads the status again.</param>
/// <param name="host">The state and where the results go.</param>
/// <param name="tasks">Remembers the running work so the shutdown can wait for it.</param>
public sealed class ConflictOfferHandler(
    IConflictLeftovers leftovers,
    IStatusRefresher refresher,
    Dispatcher host,
    ShutdownTasks tasks)
{
    /// <summary>Looks at the working tree after an action, once it was read again.</summary>
    public void Handle(CheckConflictsLeftEffect effect, CancellationToken token) =>
        refresher.RefreshThen(effect.TabId, () => Look(effect.TabId, token));

    /// <summary>Asks the stashes about one conflicted file.</summary>
    public void Handle(CheckConflictDiscardEffect effect, CancellationToken token) =>
        tasks.Run(() => EffectWork.RunAsync<AppCommand>(
            async inner => new ConflictDiscardChecked(
                effect.TabId,
                effect.File,
                await leftovers.FindStashAsync(effect.Location, [effect.File], inner).ConfigureAwait(false)),
            () => new DiscardCancelled(effect.TabId),
            exception => new DiscardFailed(effect.TabId, FailureText.Reason(exception)),
            host.Post,
            token,
            host.Post));

    /// <summary>Puts the file back as the commit has it.</summary>
    public void Handle(DiscardConflictEffect effect, CancellationToken token) =>
        tasks.Run(() => EffectWork.RunAsync<AppCommand>(
            inner => DiscardAsync(effect, inner),
            () => new DiscardCancelled(effect.TabId),
            exception => new DiscardFailed(effect.TabId, FailureText.Reason(exception)),
            result => refresher.RefreshThen(effect.TabId, () => host.Post(result)),
            token,
            host.Post));

    private async Task<AppCommand> DiscardAsync(DiscardConflictEffect effect, CancellationToken token)
    {
        var path = effect.File.Path;
        var name = PrintableText.Of(path);
        var restored = await leftovers.RestoreCommittedAsync(effect.Location, path, token).ConfigureAwait(false);
        if (!restored)
        {
            var notice = $"{name} is not conflicted any more: {UiTexts.NothingWas("discarded")}";

            return new DiscardSucceeded(effect.TabId, notice, StatusSeverity.Warning, null);
        }

        var detail = effect.Stash is { } stash
            ? UndoNotes.Restore($"git restore --source={stash.CommitHash} -- \"{name}\"")
            : null;
        var text = $"Discarded your local changes to {name}";

        return new DiscardSucceeded(effect.TabId, text, StatusSeverity.Info, null, detail);
    }

    private void Look(TabId tabId, CancellationToken token)
    {
        if (host.State.Workspace.FindTab(tabId) is not { Operation: null, WorkingTree: { } tree } tab)
        {
            return;
        }

        var conflicts = tree.Snapshot.Entries.Where(entry => entry.Kind == StatusEntryKind.Unmerged).ToList();
        if (conflicts.Count == 0)
        {
            return;
        }

        tasks.Run(async () =>
        {
            var stash = await leftovers.FindStashAsync(tab.Location, conflicts, token).ConfigureAwait(false);
            host.Post(new ConflictsLeft(tabId, conflicts.Count, stash is not null));
        });
    }
}
