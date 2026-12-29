using Gitunia.Git.Conflicts.Models;
using Gitunia.Git.Execution;
using Gitunia.Git.Execution.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;

namespace Gitunia.Git.Conflicts;

/// <summary>Reads and drops the conflicts left in the working tree; paths are taken literally.</summary>
public sealed class ConflictLeftovers(GitRunner runner) : IConflictLeftovers
{
    private const string LiteralPathspecs = "--literal-pathspecs";
    private const string Head = "HEAD";
    private const string FirstParent = "^1";
    private const string OursStage = "2";
    private const string TheirsStage = "3";
    private const string SquashMessageFile = "SQUASH_MSG";
    private const string SquashedCommitPrefix = "commit ";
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

    public async Task<bool> IsHeldBySquashAsync(
        RepositoryLocation location,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken)
    {
        if (await SquashedTipAsync(location, cancellationToken).ConfigureAwait(false) is not { } tip)
        {
            return false;
        }

        var incoming = await StashedBlobsAsync(location, cancellationToken).ConfigureAwait(false);
        List<string> wanted = [.. paths];
        var held = await TreeAsync(location, tip, wanted, cancellationToken).ConfigureAwait(false);

        return wanted.All(path => held.GetValueOrDefault(path) == incoming.GetValueOrDefault(path));
    }

    public async Task<ConflictOurs> ReadOursAsync(
        RepositoryLocation location,
        string path,
        CancellationToken cancellationToken)
    {
        var unmerged = await UnmergedAsync(location, cancellationToken).ConfigureAwait(false);
        var inHead = await TreeAsync(location, Head, [path], cancellationToken).ConfigureAwait(false);
        var committed = inHead.GetValueOrDefault(path);
        if (unmerged.FirstOrDefault(record => record.Path == path && record.Stage == OursStage) is not { } ours)
        {
            return committed is null ? ConflictOurs.Absent : ConflictOurs.StagedDeletion;
        }

        return ours.BlobId == committed ? ConflictOurs.Committed : ConflictOurs.Staged;
    }

    public async Task<bool> RestoreOursAsync(
        RepositoryLocation location,
        string path,
        CancellationToken cancellationToken)
    {
        // The argument would reach git with other bytes and write a second file beside the conflicted one.
        if (GitPathText.HasEscapedBytes(path))
        {
            throw new ArgumentException("The name is not valid UTF-8: nothing was discarded", nameof(path));
        }

        var unmerged = await UnmergedAsync(location, cancellationToken).ConfigureAwait(false);
        var stages = unmerged.Where(record => record.Path == path).ToList();
        if (stages.Count == 0)
        {
            return false;
        }

        if (stages.FirstOrDefault(record => record.Stage == OursStage) is not { } ours)
        {
            await RemoveAsync(location, path, cancellationToken).ConfigureAwait(false);

            return true;
        }

        // Stage 2 and not HEAD: what was staged before the conflict is in no stash.
        string[] resolve = ["update-index", "--add", "--cacheinfo", $"{ours.Mode},{ours.BlobId},{path}"];
        await WriteAsync(location, resolve, cancellationToken).ConfigureAwait(false);
        string[] checkOut = ["checkout-index", "--force", "--", path];
        await WriteAsync(location, checkOut, cancellationToken).ConfigureAwait(false);

        return true;
    }

    public async Task<bool> SettleAsync(
        RepositoryLocation location,
        string path,
        bool keepsFile,
        CancellationToken cancellationToken)
    {
        if (GitPathText.HasEscapedBytes(path) || location.WorkingTreePath is not { } root)
        {
            throw new ArgumentException("The name is not valid UTF-8 or the repository is bare", nameof(path));
        }

        var unmerged = await UnmergedAsync(location, cancellationToken).ConfigureAwait(false);
        var stages = unmerged.Where(record => record.Path == path).ToList();
        var hasOurs = stages.Any(record => record.Stage == OursStage);
        var hasTheirs = stages.Any(record => record.Stage == TheirsStage);
        var hasNoVersion = !hasOurs && !hasTheirs;
        if (stages.Count == 0 || (hasOurs && hasTheirs) || (keepsFile && hasNoVersion))
        {
            return false;
        }

        if (!keepsFile)
        {
            await RemoveAsync(location, path, cancellationToken).ConfigureAwait(false);

            return true;
        }

        if (!File.Exists(Path.Combine(root, path)))
        {
            var side = hasOurs ? "--ours" : "--theirs";
            string[] checkOut = [LiteralPathspecs, "checkout", side, GitOptions.EndOfOptions, path];
            await WriteAsync(location, checkOut, cancellationToken).ConfigureAwait(false);
        }

        // Forced: the user asked for this very file, also when an ignore rule matches it.
        string[] add = [LiteralPathspecs, "add", "--force", GitOptions.EndOfOptions, path];
        await WriteAsync(location, add, cancellationToken).ConfigureAwait(false);

        return true;
    }

    private Task<GitResult> RemoveAsync(RepositoryLocation location, string path, CancellationToken cancellationToken)
    {
        string[] remove = [LiteralPathspecs, "rm", "--force", "--quiet", GitOptions.EndOfOptions, path];

        return WriteAsync(location, remove, cancellationToken);
    }

    // The stash holds a file when it changed it to the conflict's stashed version or, for a deletion, dropped it. A
    // stash tree is a full snapshot, so a file the stash never touched is in it too and does not count.
    private async Task<bool> HoldsAsync(
        RepositoryLocation location,
        string hash,
        List<string> paths,
        Dictionary<string, string> stashed,
        CancellationToken cancellationToken)
    {
        var tree = await TreeAsync(location, hash, paths, cancellationToken).ConfigureAwait(false);
        var before = await TreeAsync(location, hash + FirstParent, paths, cancellationToken).ConfigureAwait(false);

        return paths.All(path =>
        {
            var held = tree.GetValueOrDefault(path);

            return held == stashed.GetValueOrDefault(path) && held != before.GetValueOrDefault(path);
        });
    }

    // The newest commit of a pending squash merge. SQUASH_MSG outlives a restore of the files, so its presence alone
    // does not say that a conflict came from the squash.
    private static async Task<string?> SquashedTipAsync(
        RepositoryLocation location,
        CancellationToken cancellationToken)
    {
        var file = Path.Combine(location.GitDirectory, SquashMessageFile);
        if (!File.Exists(file))
        {
            return null;
        }

        var lines = await File.ReadAllLinesAsync(file, cancellationToken).ConfigureAwait(false);

        var squashed = lines.FirstOrDefault(line => line.StartsWith(SquashedCommitPrefix, StringComparison.Ordinal));
        if (squashed is null)
        {
            return null;
        }

        return squashed[SquashedCommitPrefix.Length..].Trim();
    }

    private Task<GitResult> WriteAsync(
        RepositoryLocation location,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var options = new GitRunOptions(Timeout: WriteTimeout);

        return runner.RunAsync(location.CommandPath, arguments, options, cancellationToken);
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
            records.Add(new UnmergedRecord(record[(tab + 1)..], fields[0], fields[1], fields[2]));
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
