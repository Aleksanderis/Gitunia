using System.Collections.Immutable;
using Gitunia.Core.Clipboard;
using Gitunia.Core.Effects;
using Gitunia.Core.Prompts;
using Gitunia.Core.Sidebar;
using Gitunia.Core.Text;
using Gitunia.Git.Refs.Models;

namespace Gitunia.Core.Branches;

/// <summary>
/// The copy-name action of <see cref="BranchReducer"/>: read-only, so a running operation does not stop it.
/// </summary>
internal static class BranchCopies
{
    private static readonly string NoMatch = UiTexts.NoMatch("branch");

    // One name is copied at once; a graph commit with several opens a list of them.
    public static ImmutableArray<AppEffect> Request(BranchTarget target, BranchContext context)
    {
        if (target.RowKind is SidebarRowKind.LocalBranch or SidebarRowKind.RemoteBranch && target.Name is { } name)
        {
            return [Copy(name)];
        }

        if (target.RowKind is not null || target.CommitHash is not { } hash)
        {
            return [BranchReducer.Post($"Select a branch or a graph commit: {UiTexts.NothingWas("copied")}")];
        }

        var names = NamesAt(context.Refs, hash);
        if (names.Count == 0)
        {
            return [BranchReducer.Post($"No branch on this commit: {UiTexts.NothingWas("copied")}")];
        }

        if (names.Count == 1)
        {
            return [Copy(names[0])];
        }

        var request = new PromptRequest(
            "Copy branch name",
            "Branch to copy",
            "copy",
            new BranchCopyNameAnswer(context.TabId),
            Choices: [.. names.Select(choice => new PromptChoice(choice, choice, choice))],
            NoMatch: NoMatch,
            Owner: context.TabId);

        return [new ShowPromptEffect(request)];
    }

    public static ImmutableArray<AppEffect> Chosen(string name) =>
        [name.Length == 0 ? BranchReducer.Post(NoMatch) : Copy(name)];

    // The labels the graph row shows: local branches first, then the remote branches that are not folded into one.
    private static List<string> NamesAt(ImmutableArray<GitRef> refs, string commitHash)
    {
        var here = refs
            .Where(reference => reference.CommitHash == commitHash && reference.SymbolicTarget is null)
            .ToList();
        var locals = here.Where(reference => reference.Kind == RefKind.LocalBranch)
            .Select(reference => reference.Name)
            .ToList();
        var remotes = here
            .Where(reference => reference.Kind == RefKind.RemoteBranch
                && !locals.Contains(SwitchCandidates.LocalNameOf(reference.Name)))
            .Select(reference => reference.Name);

        return [.. locals, .. remotes];
    }

    private static CopyToClipboardEffect Copy(string name) => new(name, $"branch name {name}");
}
