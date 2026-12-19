using System.Text;
using Gitunia.Git.Commits;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.History.Models;

namespace Gitunia.Git.History;

/// <summary>
/// Parses the output of <c>git log --follow --name-status -z</c> produced with <see cref="Format"/>: one record per
/// commit, started by a record separator, then the header closed by a NUL (the message is the last field, so it may
/// hold line feeds), then the status letter and the path (two paths for a rename or copy), all NUL-separated.
/// </summary>
public static class FileHistoryParser
{
    /// <summary>
    /// The <c>--format</c> value the parser expects: the list date, then the fields of
    /// <see cref="CommitDetailsFormat"/> and a NUL.
    /// </summary>
    public const string Format =
        $"--format={GitSeparators.LogRecordSeparatorPlaceholder}%ad{Unit}{CommitDetailsFormat.Fields}{Nul}";

    /// <summary>
    /// The <c>--date</c> value that makes the date field the list format of the app (<c>2026-11-17 09:30</c>, in the
    /// author's zone), the same text as the graph column.
    /// </summary>
    public const string DateOption = "--date=format:%Y-%m-%d %H:%M";

    private const string Unit = GitSeparators.UnitSeparatorPlaceholder;
    private const string Nul = GitSeparators.LogNulPlaceholder;

    // The date and the commit's own fields, which the last part holds unsplit.
    private const int HeaderParts = 2;
    private const int DatePart = 0;
    private const int CommitPart = 1;

    // Token 0 of a record is the header; the status is followed by one path, or two for a rename or copy.
    private const int FirstTokenAfterHeader = 1;
    private const int PathOffset = 1;
    private const int NewPathOffset = 2;

    /// <summary>Parses the output.</summary>
    /// <param name="output">The git output.</param>
    /// <param name="followedPath">The path the log was asked for, used for a commit that prints no status line.</param>
    public static ParseResult<FileHistoryEntry> Parse(string output, string followedPath)
    {
        var entries = new List<FileHistoryEntry>();
        var warnings = new List<string>();
        var path = followedPath;
        foreach (var record in output.Split(GitSeparators.RecordSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var tokens = record.Split((char)GitSeparators.RecordTerminator);
            if (ParseHeader(tokens[0], path, warnings) is not { } header)
            {
                continue;
            }

            var entry = WithStatus(header, tokens);
            entries.Add(entry);

            // Older commits are followed under the name the file had before this one.
            path = entry.OldPath ?? entry.Path;
        }

        return new ParseResult<FileHistoryEntry>(entries, warnings);
    }

    /// <summary>The entry a header stands for, as a modification of <paramref name="path"/>; null (with a warning)
    /// when the header cannot be read.</summary>
    /// <param name="header">The text of a record up to its NUL.</param>
    /// <param name="path">The file the entry is about until the output says otherwise.</param>
    /// <param name="warnings">Receives a message when something could not be understood.</param>
    internal static FileHistoryEntry? ParseHeader(string header, string path, ICollection<string> warnings)
    {
        var parts = header.Split((char)GitSeparators.UnitSeparator, HeaderParts);
        if (parts.Length < HeaderParts)
        {
            warnings.Add($"Skipped history record with {parts.Length} fields: '{header}'");

            return null;
        }

        if (CommitDetailsParser.Parse(Encoding.UTF8.GetBytes(parts[CommitPart]), warnings) is not { } details)
        {
            return null;
        }

        return new FileHistoryEntry(
            details.Id.ToString(),
            details.AuthorName,
            parts[DatePart].Trim('\n'),
            SubjectOf(details.Message),
            path,
            null,
            FileChangeKind.Modified,
            Details: details);
    }

    // Git's %s: the lines of the first paragraph joined by spaces. Taken from the message, so no separator byte in a
    // subject can shift the fields.
    private static string SubjectOf(string message) =>
        string.Join(' ', message.TrimStart('\n', '\r').Split('\n')
            .Select(line => line.TrimEnd())
            .TakeWhile(line => line.Length > 0));

    // The status is the first token with text after the header; a merge prints none.
    private static FileHistoryEntry WithStatus(FileHistoryEntry entry, string[] tokens)
    {
        var at = Array.FindIndex(tokens, FirstTokenAfterHeader, token => token.Trim('\n').Length > 0);
        if (at < 0 || FileChangeLetters.KindOf(tokens[at].Trim('\n')[0], false) is not { } kind)
        {
            return entry;
        }

        var isTwoPaths = kind is FileChangeKind.Renamed or FileChangeKind.Copied;
        if (isTwoPaths && tokens.Length > at + NewPathOffset)
        {
            return entry with { Kind = kind, OldPath = tokens[at + PathOffset], Path = tokens[at + NewPathOffset] };
        }

        return tokens.Length > at + PathOffset
            ? entry with { Kind = kind, Path = tokens[at + PathOffset] }
            : entry with { Kind = kind };
    }
}
