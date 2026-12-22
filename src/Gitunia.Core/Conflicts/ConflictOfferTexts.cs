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
    public static string Discard(StatusEntry file, RepositoryOperation? operation, StashHolder? stash)
    {
        var name = PrintableText.Of(file.Path);
        var text = $"{name} has conflicts.";

        if (operation is { } running)
        {
            return $"{text}\nA {OperationBannerBuilder.NameOf(running)} is in progress: it is not discarded from here; "
                + $"{OperationKeys.Abort} gives it all up.";
        }

        text = $"{text}\n{Lost(file)}";
        if (stash is null)
        {
            return text;
        }

        return $"{text}\nYour stashed changes stay in {stash.Name}.";
    }

    /// <summary>The warning of the discard dialog, only when no copy is left.</summary>
    public static string? NoCopy(RepositoryOperation? operation, StashHolder? stash)
    {
        if (operation is not null || stash is not null)
        {
            return null;
        }

        return "No stash holds your changes: they cannot be got back.";
    }

    // A file the commit does not have goes away; any other goes back to the committed version.
    private static string Lost(StatusEntry file)
    {
        if (file.Conflict is ConflictKind.DeletedByUs or ConflictKind.BothDeleted)
        {
            return "Discarding deletes the file, which the commit does not have, with any edits in it.";
        }

        return "Discarding puts the committed version back: your changes, the conflict markers and any edits since "
            + "are removed from the file.";
    }
}
