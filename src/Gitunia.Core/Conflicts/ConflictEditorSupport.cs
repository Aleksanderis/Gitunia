using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Git.Execution;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Conflicts;

/// <summary>
/// Which conflicts Gitunia resolves itself, in one place so the keys, hints, banner and chips never advertise it for a
/// file it refuses (#742). Both-modified files (UU) and both-added files (AA, add/add: two sides against an empty base)
/// open the conflict editor; where a side has no file (delete/modify and the like, #1632) a dialog asks to keep or
/// delete it (<see cref="ConflictSettlement"/>). A submodule, or a name git cannot be given, goes to the mergetool
/// (<c>&lt;space&gt;em</c>). The reader can still refuse a particular file (binary, non-UTF-8, too large, markers gone)
/// after its kind passed.
/// </summary>
public static class ConflictEditorSupport
{
    /// <summary>Whether the editor takes a conflict of this kind.</summary>
    public static bool CanOpen(ConflictKind kind) => kind is ConflictKind.BothModified or ConflictKind.BothAdded;

    /// <summary>Whether the file is settled by keeping or deleting it: at least one side has no file, so there are no
    /// two versions to merge.</summary>
    public static bool CanSettle(StatusEntry entry) =>
        entry is { Kind: StatusEntryKind.Unmerged, Submodule: null }
        && entry.Conflict is ConflictKind.DeletedByUs or ConflictKind.DeletedByThem or ConflictKind.AddedByUs
            or ConflictKind.AddedByThem or ConflictKind.BothDeleted
        && !GitPathText.HasEscapedBytes(entry.Path);

    /// <summary>Whether the file is resolved without the mergetool: in the editor or by the keep-or-delete
    /// dialog.</summary>
    public static bool CanResolve(StatusEntry entry) => CanOpen(entry.Conflict) || CanSettle(entry);

    /// <summary>Whether any conflicted file of the working tree is resolved without the mergetool.</summary>
    /// <param name="tree">The working tree of the tab, null while the status is not loaded.</param>
    public static bool AnyCanResolve(WorkingTreeState? tree) =>
        tree?.Snapshot.Entries.Any(entry => entry.Kind == StatusEntryKind.Unmerged && CanResolve(entry)) ?? false;

    /// <summary>What the status line says about a kind the editor refuses.</summary>
    public static string Refusal(ConflictKind kind) => kind switch
    {
        ConflictKind.BothDeleted => "both sides deleted it",
        ConflictKind.AddedByUs => "only we added it",
        ConflictKind.AddedByThem => "only they added it",
        ConflictKind.DeletedByUs => "we deleted it (delete/modify)",
        ConflictKind.DeletedByThem => "they deleted it (delete/modify)",
        _ => "this conflict cannot be resolved in the conflict editor",
    };
}
