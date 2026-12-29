using Gitunia.Core.Prompts;
using Gitunia.Core.Staging;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Status.Models;

namespace Gitunia.Core.Conflicts;

/// <summary>The answer of the keep-or-delete dialog.</summary>
/// <param name="TabId">The tab.</param>
/// <param name="Entry">The file the dialog named.</param>
public sealed record ConflictSettleAnswer(TabId TabId, StatusEntry Entry) : IPromptResult
{
    /// <inheritdoc />
    public AppCommand Answered(PromptAnswer answer) =>
        new SettleConflictRequested(TabId, Entry, answer.Choice == ConflictSettlement.Keep);
}
