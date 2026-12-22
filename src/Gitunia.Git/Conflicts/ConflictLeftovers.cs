using Gitunia.Git.Conflicts.Models;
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
    private const string TheirsStage = "3";
    private const char NulSeparator = '\0';
    private const char PathSeparator = '\t';
    private const char FieldSeparator = ' ';
    private const int StashesLookedAt = 10;
    private const int PathsPerCall = 64;

    private static readonly TimeSpan WriteTimeout = TimeSpan.FromMinutes(1);
    private static readonly string[] StashHashArguments = ["stash", "list", "--format=%H"];
    private static readonly string[] UnmergedArguments = ["ls-files", "--unmerged", GitOptions.NulTerminated];

    public async Task<StashHolder?> FindStashAsync(
        RepositoryLocation location,
        IReadOnlyList<StatusEntry> conflicts,
        CancellationToken cancellationToken)
    {
        if (conflicts.Count == 0)
        {
            return null;
        }

        List<string> paths = [.. conflicts.Select(entry => entry.Path)];
        var stashed = await StashedBlobsAsync(location, cancellationToken).ConfigureAwait(false);
        var listing = await ReadAsync(location, StashHashArguments, cancellationToken).ConfigureAwait(false);
        var hashes = listing.Split('\n', StringSplitOptions.RemoveEmptyEntries).Take(StashesLookedAt).ToList();

        for (var index = 0; index < hashes.Count; index++)
        {
            if (await HoldsAsync(location, hashes[index], paths, stashed, cancellationToken).ConfigureAwait(false))
            {
                return new StashHolder($"stash@{{{index}}}", hashes[index]);
            }
        }

        return null;
    }

    public async Task<bool> RestoreCommittedAsync(
        RepositoryLocation location,
        string path,
        CancellationToken cancellationToken)
    {
        var unmerged = await UnmergedAsync(location, cancellationToken).ConfigureAwait(false);
        if (!unmerged.Any(record => record.Path == path))
        {
            return false;
        }

        var inHead = await TreeAsync(location, Head, [path], cancellationToken).ConfigureAwait(false);
        string[] arguments = inHead.ContainsKey(path)
            ? [LiteralPathspecs, "restore", "--source=HEAD", "--staged", "--worktree", GitOptions.EndOfOptions, path]
            : [LiteralPathspecs, "rm", "--force", "--quiet", GitOptions.EndOfOptions, path];
        var options = new GitRunOptions(Timeout: WriteTimeout);
        await runner.RunAsync(location.CommandPath, arguments, options, cancellationToken).ConfigureAwait(false);

        return true;
    }

    // The stash holds a file when it has the conflict's stashed version or, for a deletion, dropped it.
    private async Task<bool> HoldsAsync(
        RepositoryLocation location,
        string hash,
        List<string> paths,
        Dictionary<string, string> stashed,
        CancellationToken cancellationToken)
    {
        var tree = await TreeAsync(location, hash, paths, cancellationToken).ConfigureAwait(false);
        List<string> deleted = [.. paths.Where(path => !stashed.ContainsKey(path))];
        if (paths.Except(deleted).Any(path => !tree.TryGetValue(path, out var held) || held != stashed[path]))
        {
            return false;
        }

        if (deleted.Count == 0)
        {
            return true;
        }

        var before = await TreeAsync(location, hash + FirstParent, deleted, cancellationToken).ConfigureAwait(false);

        return deleted.All(path => before.ContainsKey(path) && !tree.ContainsKey(path));
    }

    // The stashed (theirs) blob of each conflicted path.
    private async Task<Dictionary<string, string>> StashedBlobsAsync(
        RepositoryLocation location,
        CancellationToken cancellationToken)
    {
        var unmerged = await UnmergedAsync(location, cancellationToken).ConfigureAwait(false);

        return unmerged
            .Where(record => record.Stage == TheirsStage)
            .ToDictionary(record => record.Path, record => record.BlobId, StringComparer.Ordinal);
    }

    // "<mode> <object> <stage>\t<path>" per unmerged stage.
    private async Task<List<UnmergedRecord>> UnmergedAsync(
        RepositoryLocation location,
        CancellationToken cancellationToken)
    {
        var listing = await ReadAsync(location, UnmergedArguments, cancellationToken).ConfigureAwait(false);
        var records = new List<UnmergedRecord>();
        foreach (var record in listing.Split(NulSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var tab = record.IndexOf(PathSeparator, StringComparison.Ordinal);
            var fields = record[..tab].Split(FieldSeparator);
            records.Add(new UnmergedRecord(record[(tab + 1)..], fields[1], fields[2]));
        }

        return records;
    }

    // "<mode> <type> <object>\t<path>" per file.
    private async Task<Dictionary<string, string>> TreeAsync(
        RepositoryLocation location,
        string revision,
        List<string> paths,
        CancellationToken cancellationToken)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var batch in paths.Chunk(PathsPerCall))
        {
            string[] arguments =
                [LiteralPathspecs, "ls-tree", "-r", GitOptions.NulTerminated, revision, "--", .. batch];
            var listing = await ReadAsync(location, arguments, cancellationToken).ConfigureAwait(false);
            foreach (var record in listing.Split(NulSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var tab = record.IndexOf(PathSeparator, StringComparison.Ordinal);
                files[record[(tab + 1)..]] = record[..tab].Split(FieldSeparator)[2];
            }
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
