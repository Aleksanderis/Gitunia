using Gitunia.Core.Keymap;
using Gitunia.Core.Operations;
using Gitunia.Core.Text;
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

    /// <summary>The discard dialog, one paragraph per line.</summary>
    public static string Discard(StatusEntry file, RepositoryOperation? operation, bool isStashKept)
    {
        var name = PrintableText.Of(file.Path);
        var text = $"{name} has conflicts.";

        if (operation is { } running)
        {
            var abort = KeyTokens.Of(ActionIds.OperationAbort, "abort");

            return $"{text}\nA {OperationBannerBuilder.NameOf(running)} is in progress: it is not discarded from "
                + $"here; {abort} gives it all up.";
        }

        return $"{text}\nDiscarding keeps the committed version of the file. {Stash(isStashKept)}";
    }

    /// <summary>The y/n question before the local changes go.</summary>
    public static string Lost(StatusEntry file) =>
        $"Discard your local changes to {PrintableText.Of(file.Path)} and keep the committed version?";

    /// <summary>Whether the changes survive the discard.</summary>
    public static string Stash(bool isStashKept) =>
        isStashKept ? "A stash still holds your changes." : "No stash holds your changes: they are lost.";
}
