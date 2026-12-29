using Gitunia.App.Staging;
using Gitunia.Core;
using Gitunia.Core.Conflicts;
using Gitunia.Core.Discard;
using Gitunia.Core.Staging;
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
            inner => CheckAsync(effect, inner),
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

    /// <summary>Keeps or deletes a conflicted file that a side does not have.</summary>
    public void Handle(SettleConflictEffect effect, CancellationToken token) =>
        tasks.Run(() => EffectWork.RunAsync<AppCommand>(
            inner => SettleAsync(effect, inner),
            () => new StagingCancelled(effect.TabId),
            exception => new StagingFailed(effect.TabId, SettleFailure(effect, FailureText.Reason(exception))),
            result => refresher.RefreshThen(effect.TabId, () => host.Post(result)),
            token,
            host.Post));

    private static string SettleFailure(SettleConflictEffect effect, string reason) =>
        $"Could not {(effect.KeepsFile ? "keep" : "delete")} {PrintableText.Of(effect.File.Path)}: {reason}";

    private async Task<AppCommand> SettleAsync(SettleConflictEffect effect, CancellationToken token)
    {
        var file = effect.File;
        var name = PrintableText.Of(file.Path);
        var isSettled = await leftovers.SettleAsync(effect.Location, file.Path, effect.KeepsFile, token)
            .ConfigureAwait(false);
        if (!isSettled)
        {
            var notice = $"The conflict of {name} changed meanwhile: {UiTexts.NothingWas("changed")}";

            return new StagingSucceeded(effect.TabId, notice, StatusSeverity.Warning, StagingFollow.None);
        }

        var report = effect.KeepsFile ? $"Kept and staged {name}" : $"Deleted {name}";
        var follow = new StagingFollow(Resolved: new ResolvedFile(file.Path, name, report));

        return new StagingSucceeded(effect.TabId, report, StatusSeverity.Info, follow, UndoOf(effect, name));
    }

    // Not `checkout --merge`: git refuses it for a file that a side does not have.
    private static string UndoOf(SettleConflictEffect effect, string name)
    {
        var unresolve = $"git update-index --unresolve -- \"{name}\"";
        if (effect.KeepsFile || effect.File.Conflict == ConflictKind.BothDeleted)
        {
            return UndoNotes.Undo(unresolve);
        }

        var isOurs = effect.File.Conflict is ConflictKind.DeletedByThem or ConflictKind.AddedByUs;

        return UndoNotes.Undo($"{unresolve} && git checkout {(isOurs ? "--ours" : "--theirs")} -- \"{name}\"");
    }

    private async Task<AppCommand> CheckAsync(CheckConflictDiscardEffect effect, CancellationToken token)
    {
        var stash = await leftovers.FindStashAsync(effect.Location, [effect.File], token).ConfigureAwait(false);
        var ours = await leftovers.ReadOursAsync(effect.Location, effect.File.Path, token).ConfigureAwait(false);

        var squash = await leftovers.IsHeldBySquashAsync(effect.Location, [effect.File.Path], token)
            .ConfigureAwait(false);

        return new ConflictDiscardChecked(effect.TabId, effect.File, stash, ours, effect.EndsRange, squash);
    }

    private async Task<AppCommand> DiscardAsync(DiscardConflictEffect effect, CancellationToken token)
    {
        var path = effect.File.Path;
        var name = PrintableText.Of(path);
        var restored = await leftovers.RestoreOursAsync(effect.Location, path, token).ConfigureAwait(false);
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

        // Stashes that cannot be read do not take the way to resolve: the dialog just names none.
        tasks.Run(() => EffectWork.RunAsync(
            async inner =>
            {
                var stash = await leftovers.FindStashAsync(tab.Location, conflicts, inner).ConfigureAwait(false);

                // A squash merge's own conflicts are not local changes: its report says what to do.
                if (stash is null)
                {
                    List<string> paths = [.. conflicts.Select(entry => entry.Path)];
                    if (await leftovers.IsHeldBySquashAsync(tab.Location, paths, inner).ConfigureAwait(false))
                    {
                        return new ConflictsLeft(tabId, 0, false);
                    }
                }

                return new ConflictsLeft(tabId, conflicts.Count, stash is not null);
            },
            () => new ConflictsLeft(tabId, conflicts.Count, false),
            _ => new ConflictsLeft(tabId, conflicts.Count, false),
            host.Post,
            token,
            _ => { }));
    }
}
