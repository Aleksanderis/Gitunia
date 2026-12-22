using Gitunia.Core.Operations;
using Gitunia.Core.Text;
using Gitunia.Git.Conflicts.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Conflicts;

/// <summary>What the two conflict dialogs say.</summary>
public static class ConflictOfferTexts
{
    /// <summary>The dialog after an action.</summary>
    public static string Left(int count, bool isStashKept)
    {
        var text = $"Your local changes conflict with the new version in {CountText.Plural(count, "file")}.";

        if (!isStashKept)
        {
            return text;
        }

        return $"{text} They are also still in the stash.";
    }

    /// <summary>The discard dialog, one paragraph per line: what goes and what stays.</summary>
    public static string Discard(StatusEntry file, RepositoryOperation? operation, ConflictDiscardChecked found)
    {
        var name = PrintableText.Of(file.Path);
        var text = $"{name} has conflicts.";

        if (operation is { } running)
        {
            return $"{text}\nA {OperationBannerBuilder.NameOf(running)} is in progress: it is not discarded from here; "
                + $"{OperationKeys.Abort} gives it all up.";
        }

        text = $"{text}\n{Lost(found.Ours, found.Stash is not null)}";
        if (found.Stash is { } stash)
        {
            return $"{text}\nYour stashed changes stay in {stash.Name}.";
        }

        return found.IsSquash ? $"{text}\nThe merged commits still hold the incoming changes." : text;
    }

    /// <summary>The warning of the discard dialog, only when no copy is left.</summary>
    public static string? NoCopy(RepositoryOperation? operation, ConflictDiscardChecked found)
    {
        if (operation is not null || found.Stash is not null || found.IsSquash)
        {
            return null;
        }

        return "No stash holds the incoming changes: they cannot be got back.";
    }

    // Our side comes back: what was committed or staged before, or no file. Only a stash that holds the incoming
    // changes shows that they are the user's own.
    private static string Lost(ConflictOurs ours, bool isStashed) => ours switch
    {
        ConflictOurs.Absent => "Discarding deletes the file, which the commit does not have, with any edits in it.",
        ConflictOurs.StagedDeletion => "Discarding deletes the file, as you had staged, with any edits in it.",
        ConflictOurs.Staged =>
            "Discarding puts back the version you had staged: the incoming changes, the conflict markers and any "
                + "edits since are removed from the file.",
        _ => $"Discarding puts the committed version back: {(isStashed ? "your" : "the incoming")} changes, the "
            + "conflict markers and any edits since are removed from the file.",
    };
}
