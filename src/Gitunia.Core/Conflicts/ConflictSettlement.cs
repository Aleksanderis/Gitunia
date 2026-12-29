using System.Collections.Immutable;
using Gitunia.Core.Effects;
using Gitunia.Core.Prompts;
using Gitunia.Core.Text;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Conflicts;

/// <summary>The dialog for a conflicted file that at least one side does not have (delete/modify and the like, #1632):
/// there are no two versions to merge, only a file to keep or to delete.</summary>
public static class ConflictSettlement
{
    /// <summary>The choice that keeps the file.</summary>
    public const string Keep = "keep";

    /// <summary>The choice that deletes the file.</summary>
    public const string Delete = "delete";

    private const string Title = "Resolve conflict";
    private const string KeepKey = "k";
    private const string DeleteKey = "d";

    /// <summary>The effect that asks what to do with the file.</summary>
    /// <param name="tabId">The tab.</param>
    /// <param name="entry">A file <see cref="ConflictEditorSupport.CanSettle"/> takes.</param>
    public static ShowPromptEffect Ask(TabId tabId, StatusEntry entry)
    {
        var delete = new PromptKeyChoice(DeleteKey, "delete the file", Delete, IsDestructive: true);
        ImmutableArray<PromptKeyChoice> choices = [new(KeepKey, "keep the file", Keep), delete];
        if (entry.Conflict == ConflictKind.BothDeleted)
        {
            choices = [delete];
        }

        return new ShowPromptEffect(new PromptRequest(
            Title,
            Text(entry),
            string.Empty,
            new ConflictSettleAnswer(tabId, entry),
            Owner: tabId,
            KeyChoices: choices));
    }

    private static string Text(StatusEntry entry)
    {
        var name = PrintableText.Of(entry.Path);
        if (entry.Conflict == ConflictKind.BothDeleted)
        {
            return $"{name} was deleted or renamed on both sides.\nOnly the deletion is left to confirm.";
        }

        var happened = entry.Conflict switch
        {
            ConflictKind.DeletedByUs => "was deleted on our side and changed on theirs",
            ConflictKind.DeletedByThem => "was changed on our side and deleted on theirs",
            ConflictKind.AddedByUs => "is only on our side",
            _ => "is only on their side",
        };

        var text = $"{name} {happened}.\n"
            + "Keeping stages the file as it is on disk; deleting removes it with any edits in it.";

        // Renamed differently on both sides and changed on both: git writes the markers into each new file.
        return entry.Conflict is ConflictKind.AddedByUs or ConflictKind.AddedByThem
            ? $"{text}\nConflict markers in it are not removed or checked: they are staged as they are."
            : text;
    }
}
