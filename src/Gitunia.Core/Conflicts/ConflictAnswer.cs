using Gitunia.Core.Prompts;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Conflicts;

/// <summary>The answer of a conflict dialog.</summary>
/// <param name="TabId">The tab.</param>
/// <param name="File">The file of the discard dialog, null for the dialog after an action.</param>
/// <param name="IsStashKept">A stash still holds the changes.</param>
public sealed record ConflictAnswer(TabId TabId, StatusEntry? File, bool IsStashKept) : IPromptResult
{
    /// <inheritdoc />
    public AppCommand Answered(PromptAnswer answer) =>
        new ConflictOfferAnswered(TabId, answer.Choice ?? ConflictOfferReducer.Resolve, File, IsStashKept);
}
