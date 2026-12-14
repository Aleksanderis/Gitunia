using Gitunia.Core.DiffPane;
using Gitunia.Git.Diff.Models;

namespace Gitunia.App.DiffPane;

/// <summary>
/// One tab's window on <see cref="RepoViewStore"/>: what its repository's diffs start with and the place to remember a
/// change. The history diff and the Changes view diff of the tab share it. UI thread only.
/// </summary>
/// <param name="store">The remembered choices.</param>
/// <param name="commonDirectory">The common git directory of the tab's repository.</param>
public sealed class DiffViewMemory(RepoViewStore store, string commonDirectory)
{
    /// <summary>What a diff of the repository starts with now.</summary>
    public DiffViewPrefs Current => store.Resolve(commonDirectory);

    /// <summary>Remembers word wrap for the repository.</summary>
    /// <param name="wrap">Whether wrap is on.</param>
    public void RememberWrap(bool wrap) => Remember(store.OverridesOf(commonDirectory) with { Wrap = wrap });

    /// <summary>Remembers the side-by-side view for the repository.</summary>
    /// <param name="split">Whether the side-by-side view is on.</param>
    public void RememberSplit(bool split) => Remember(store.OverridesOf(commonDirectory) with { Split = split });

    /// <summary>Remembers the whitespace marks for the repository.</summary>
    /// <param name="showWhitespace">Whether the marks are on.</param>
    public void RememberWhitespaceMarks(bool showWhitespace) =>
        Remember(store.OverridesOf(commonDirectory) with { ShowWhitespace = showWhitespace });

    /// <summary>Remembers the git-side options (context, whole file, ignore whitespace) for the repository.</summary>
    /// <param name="options">The options now.</param>
    public void RememberOptions(DiffOptions options) =>
        Remember(store.OverridesOf(commonDirectory).WithOptions(options));

    /// <summary>Forgets everything remembered for the repository: it follows the defaults again.</summary>
    public void Reset() => Remember(RepoViewOverrides.None);

    private void Remember(RepoViewOverrides overrides) => store.Remember(commonDirectory, overrides);
}
