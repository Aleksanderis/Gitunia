using Gitunia.Core.Prompts;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Conflicts.Models;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Conflicts;

/// <summary>The answer of a conflict dialog.</summary>
/// <param name="TabId">The tab.</param>
/// <param name="File">The file of the discard dialog, null for the dialog after an action.</param>
/// <param name="Stash">The stash that holds the changes to the file, null when none does.</param>
/// <param name="EndsRange">The file was picked by a Visual range.</param>
public sealed record ConflictAnswer(
    TabId TabId,
    StatusEntry? File,
    StashHolder? Stash = null,
    bool EndsRange = false) : IPromptResult
{
    /// <inheritdoc />
    public AppCommand Answered(PromptAnswer answer) =>
        new ConflictOfferAnswered(TabId, answer.Choice ?? ConflictOfferReducer.Resolve, File, Stash, EndsRange);
}
