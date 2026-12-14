using System.Text.Json.Serialization;
using Gitunia.Git.Diff.Models;

namespace Gitunia.Core.DiffPane;

/// <summary>
/// What the user changed in the diff views of one repository: every member is null until it was changed, so a member
/// never changed keeps following the defaults of <c>config.json</c>.
/// </summary>
/// <param name="Wrap">Word wrap, null when never changed.</param>
/// <param name="Split">The side-by-side view, null when never changed.</param>
/// <param name="ShowWhitespace">The whitespace marks, null when never changed.</param>
/// <param name="ContextLines">The context lines, null when never changed.</param>
/// <param name="WholeFile">Whole files, null when never changed.</param>
/// <param name="IgnoreWhitespace">Whitespace changes left out, null when never changed.</param>
public sealed record RepoViewOverrides(
    bool? Wrap = null,
    bool? Split = null,
    bool? ShowWhitespace = null,
    int? ContextLines = null,
    bool? WholeFile = null,
    bool? IgnoreWhitespace = null)
{
    /// <summary>Nothing was changed.</summary>
    public static RepoViewOverrides None { get; } = new();

    /// <summary>The entry holds no override, so it need not be kept.</summary>
    [JsonIgnore]
    public bool IsEmpty => this == None;

    /// <summary>The defaults with every override laid over them.</summary>
    /// <param name="defaults">The defaults of the config file.</param>
    public DiffViewPrefs Over(DiffViewPrefs defaults)
    {
        var options = defaults.Options with
        {
            ContextLines = ContextLines ?? defaults.Options.ContextLines,
            WholeFile = WholeFile ?? defaults.Options.WholeFile,
            IgnoreWhitespace = IgnoreWhitespace ?? defaults.Options.IgnoreWhitespace,
        };

        return new DiffViewPrefs(
            options,
            Wrap ?? defaults.Wrap,
            Split ?? defaults.Split,
            ShowWhitespace ?? defaults.ShowWhitespace);
    }

    /// <summary>These overrides with the git-side options remembered.</summary>
    /// <param name="options">The options now in use.</param>
    public RepoViewOverrides WithOptions(DiffOptions options) => this with
    {
        ContextLines = options.ContextLines,
        WholeFile = options.WholeFile,
        IgnoreWhitespace = options.IgnoreWhitespace,
    };
}
