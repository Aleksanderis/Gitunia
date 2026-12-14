using Gitunia.Git.Diff.Models;

namespace Gitunia.Core.DiffPane;

/// <summary>
/// How a diff is shown when it opens: how git reads it and the view choices of the pane. The defaults of
/// <c>config.json</c> (<c>diff</c> object) and what is remembered for a repository are both this shape.
/// </summary>
/// <param name="Options">Context lines, whole file and whitespace handling (git's side).</param>
/// <param name="Wrap">Long lines wrap instead of being cut.</param>
/// <param name="Split">The side-by-side view is on (it shows only while the pane is wide enough).</param>
/// <param name="ShowWhitespace">Tabs, spaces and carriage returns are drawn as marks.</param>
public sealed record DiffViewPrefs(
    DiffOptions Options,
    bool Wrap = false,
    bool Split = false,
    bool ShowWhitespace = false)
{
    /// <summary>What applies when nothing is configured or remembered.</summary>
    public static DiffViewPrefs Default { get; } = new(DiffOptions.Default);
}
