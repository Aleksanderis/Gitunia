using Gitunia.Core.DiffPane;

namespace Gitunia.App.DiffPane;

/// <summary>The content of <c>repo-view.json</c>: the diff view overrides of each repository, by common git directory.</summary>
/// <param name="Version">The schema version; a file of another version is ignored and replaced on the next write.</param>
/// <param name="Repositories">The overrides by common git directory.</param>
public sealed record RepoViewDocument(int Version, Dictionary<string, RepoViewOverrides> Repositories)
{
    /// <summary>The schema version this build reads and writes.</summary>
    public const int CurrentVersion = 1;
}
