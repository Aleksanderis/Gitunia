using Gitunia.Git.Execution;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;

namespace Gitunia.Git.Conflicts;

/// <summary>Reads and drops the conflicts left in the working tree; paths are taken literally.</summary>
public sealed class ConflictLeftovers(GitRunner runner) : IConflictLeftovers
{
    private const string LiteralPathspecs = "--literal-pathspecs";
    private const string Head = "HEAD";
    private const string FirstParent = "^1";
    private const int StashesLookedAt = 10;
    private const int TheirsStage = 3;

    private static readonly TimeSpan WriteTimeout = TimeSpan.FromMinutes(1);
    private static readonly string[] StashHashArguments = ["stash", "list", "--format=%H"];

    public async Task<bool> IsStashKeptAsync(
        RepositoryLocation location,
        IReadOnlyList<StatusEntry> conflicts,
        CancellationToken cancellationToken)
    {
        if (conflicts.Count == 0)
        {
            return false;
        }

        List<string> paths = [.. conflicts.Select(entry => entry.Path)];
        var stashed = await StashedBlobsAsync(location, paths, cancellationToken).ConfigureAwait(false);
        var hashes = (await ReadAsync(location, StashHashArguments, cancellationToken).ConfigureAwait(false))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Take(StashesLookedAt);

        foreach (var hash in hashes)
        {
            var tree = await TreeAsync(location, hash, paths, cancellationToken).ConfigureAwait(false);
            var before = await TreeAsync(location, hash + FirstParent, paths, cancellationToken)
                .ConfigureAwait(false);

            if (paths.All(path => Holds(tree, before, stashed, path)))
            {
                return true;
            }
        }

        return false;
    }

    public async Task RestoreCommittedAsync(
        RepositoryLocation location,
        string path,
        CancellationToken cancellationToken)
    {
        var inHead = await TreeAsync(location, Head, [path], cancellationToken).ConfigureAwait(false);
        string[] arguments = inHead.Count > 0
            ? [LiteralPathspecs, "restore", "--source=HEAD", "--staged", "--worktree", GitOptions.EndOfOptions, path]
            : [LiteralPathspecs, "rm", "--force", "--quiet", GitOptions.EndOfOptions, path];
        var options = new GitRunOptions(Timeout: WriteTimeout);
        await runner.RunAsync(location.CommandPath, arguments, options, cancellationToken).ConfigureAwait(false);
    }

    // The stash holds the file when it has the conflict's stashed version, or, for a deletion, dropped it.
    private static bool Holds(
        Dictionary<string, string> tree,
        Dictionary<string, string> before,
        Dictionary<string, string> stashed,
        string path)
    {
        if (stashed.TryGetValue(path, out var blob))
        {
            return tree.TryGetValue(path, out var held) && held == blob;
        }

        return before.ContainsKey(path) && !tree.ContainsKey(path);
    }

    // "<mode> <object> <stage>\t<path>" per unmerged stage.
    private async Task<Dictionary<string, string>> StashedBlobsAsync(
        RepositoryLocation location,
        List<string> paths,
        CancellationToken cancellationToken)
    {
        string[] arguments =
            [LiteralPathspecs, "ls-files", "--unmerged", GitOptions.NulTerminated, GitOptions.EndOfOptions, .. paths];
        var listing = await ReadAsync(location, arguments, cancellationToken).ConfigureAwait(false);
        var blobs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var record in listing.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var tab = record.IndexOf('\t', StringComparison.Ordinal);
            var fields = record[..tab].Split(' ');
            if (fields[2] == $"{TheirsStage}")
            {
                blobs[record[(tab + 1)..]] = fields[1];
            }
        }

        return blobs;
    }

    // "<mode> <type> <object>\t<path>" per file.
    private async Task<Dictionary<string, string>> TreeAsync(
        RepositoryLocation location,
        string revision,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken)
    {
        string[] arguments =
            [LiteralPathspecs, "ls-tree", "-r", GitOptions.NulTerminated, revision, "--", .. paths];
        var listing = await ReadAsync(location, arguments, cancellationToken).ConfigureAwait(false);
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var record in listing.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var tab = record.IndexOf('\t', StringComparison.Ordinal);
            files[record[(tab + 1)..]] = record[..tab].Split(' ')[2];
        }

        return files;
    }

    private async Task<string> ReadAsync(
        RepositoryLocation location,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var options = new GitRunOptions(ReadOnly: true);
        var result = await runner.RunAsync(location.CommandPath, arguments, options, cancellationToken)
            .ConfigureAwait(false);

        return GitPathText.Decode(result.StandardOutput);
    }
}
