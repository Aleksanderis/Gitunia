using Gitunia.Git.Commits.Models;
using Gitunia.Git.Diff;
using Gitunia.Git.History.Models;

namespace Gitunia.Git.History;

/// <summary>
/// Parses the output of <c>git log -L&lt;start&gt;,&lt;end&gt;:&lt;path&gt;</c> produced with
/// <see cref="FileHistoryParser.Format"/>: one record per commit, started by a record separator, the header closed by
/// a NUL and the commit's patch limited to the range. Each entry keeps its patch; the file's name in the commit is read
/// from the patch header, so a renamed file is followed under both names.
/// </summary>
public static class LineHistoryParser
{
    /// <summary>Parses the output.</summary>
    /// <param name="output">The git output.</param>
    /// <param name="followedPath">The path the log was asked for, used for a commit whose patch names no file.</param>
    public static ParseResult<FileHistoryEntry> Parse(string output, string followedPath)
    {
        var entries = new List<FileHistoryEntry>();
        var warnings = new List<string>();
        foreach (var record in output.Split(GitSeparators.RecordSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var headerEnd = record.IndexOf((char)GitSeparators.RecordTerminator, StringComparison.Ordinal);
            var header = headerEnd < 0 ? record : record[..headerEnd];
            var patch = headerEnd < 0 ? string.Empty : record[(headerEnd + 1)..].Trim('\n');
            if (FileHistoryParser.ParseHeader(header, followedPath, warnings) is { } entry)
            {
                entries.Add(WithPatch(entry, patch));
            }
        }

        return new ParseResult<FileHistoryEntry>(entries, warnings);
    }

    private static FileHistoryEntry WithPatch(FileHistoryEntry entry, string patch)
    {
        var files = patch.Length == 0 ? [] : DiffParser.Parse(patch).Items;
        var file = files.Count > 0 ? files[0] : null;
        var path = file is { Path.Length: > 0 } ? file.Path : entry.Path;
        var oldPath = file is { OldPath: { } old, NewPath: { } added } && old != added ? old : null;
        var kind = oldPath is null ? FileChangeKind.Modified : FileChangeKind.Renamed;

        return entry with { Path = path, OldPath = oldPath, Kind = kind, Patch = patch };
    }
}
