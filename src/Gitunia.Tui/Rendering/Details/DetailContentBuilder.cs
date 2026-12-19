using System.Globalization;
using Gitunia.App.Loading.Commits;
using Gitunia.Core.Diff;
using Gitunia.Core.FileTree;
using Gitunia.Core.Graph;
using Gitunia.Core.IssueTracker;
using Gitunia.Core.Text;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.Refs.Models;
using Gitunia.Tui.Rendering.Files;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Details;

/// <summary>Turns the selected graph entry and its loaded details into the rows of the detail pane.</summary>
public static class DetailContentBuilder
{
    private const string Indent = "  ";
    private const string EmptyTree = "The commit has no files";
    private const string NoStashTree = "A stash has no file tree: use the Changes tab";
    private const string UntrackedMark = "?";
    private const string NoMatch = "No file matches the filter";
    internal const int TreeIndent = 1;
    private const int ChangesTreeIndent = 2;

    /// <param name="entry">The selected graph row, null when nothing is selected. Its subject and refs show before the details arrive.</param>
    /// <param name="state">The loading state of the commit's details.</param>
    /// <param name="tab">The tab to build the rows of.</param>
    /// <param name="tree">The file tree to list on the Files tab; null shows it as loading.</param>
    /// <param name="pathStyle">How the Changes tab shows the paths of the files.</param>
    /// <param name="links">The tracker rules of the repository; references in the message become links.</param>
    /// <param name="collapsedFolders">Folders of the tree style that are closed, null when all are open.</param>
    /// <param name="stashName">
    /// The stash name <paramref name="entry"/> stands for (shown read-only in place of a commit); null if a commit.
    /// </param>
    public static DetailContent Build(
        GraphEntry? entry,
        CommitDetailsState state,
        BottomTab tab,
        FileTreeView? tree = null,
        FilePathStyle pathStyle = FilePathStyle.FullPath,
        IssueTrackerLinks? links = null,
        IReadOnlySet<string>? collapsedFolders = null,
        string? stashName = null) =>
        BuildRows(entry, state, tab, tree, pathStyle, links ?? IssueTrackerLinks.None, collapsedFolders, stashName) with
        {
            PathStyle = pathStyle,
        };

    /// <summary>Mark and path of a file as plain text, for example <c>R old.txt -&gt; new.txt</c>.</summary>
    public static string DescribeFile(CommitFileChange file)
    {
        if (file.OldPath is { } oldPath)
        {
            return $"{Mark(file)} {ValueFormat.RenameText(oldPath, file.Path)}";
        }

        return $"{Mark(file)} {file.Path}";
    }

    private static DetailContent BuildRows(
        GraphEntry? entry,
        CommitDetailsState state,
        BottomTab tab,
        FileTreeView? tree,
        FilePathStyle pathStyle,
        IssueTrackerLinks links,
        IReadOnlySet<string>? collapsedFolders,
        string? stashName)
    {
        if (entry is null)
        {
            return DetailContent.EmptyFor(tab);
        }

        var details = state.Commit == entry.Id ? state.Details : null;
        var rows = tab switch
        {
            BottomTab.Details => BuildDetails(entry, state, details, links, stashName),
            BottomTab.Changes => BuildChanges(entry, state, details, pathStyle, collapsedFolders, stashName),
            _ when stashName is not null => [Faint(NoStashTree)],
            _ => BuildFiles(entry, tree),
        };
        var shownHash = stashName ?? HashOf(entry.Id);
        if (tab == BottomTab.Files && stashName is null)
        {
            var shown = tree is { State.Commit: { } commit } && commit == entry.Id ? tree : null;
            var treeRows = shown is { State.Status: CommitDetailsStatus.Loaded } ? shown.Rows : [];

            return new DetailContent(
                shownHash,
                rows,
                rows.Count,
                details?.Files ?? [],
                tab,
                shown?.State.Model?.FileCount)
            {
                Tree = treeRows,
            };
        }

        var firstFileRow = tab == BottomTab.Changes && details is not null ? FirstFileRowOf(rows) : rows.Count;
        return new DetailContent(shownHash, rows, firstFileRow, details?.Files ?? [], tab, details?.Files.Count);
    }

    private static List<DetailRow> BuildDetails(
        GraphEntry entry,
        CommitDetailsState state,
        CommitDetails? details,
        IssueTrackerLinks links,
        string? stashName)
    {
        var rows = new List<DetailRow>();
        if (stashName is not null)
        {
            rows.Add(Labelled("stash", new StyledSegment(stashName, SegmentRole.Hash)));
        }

        if (details is not null)
        {
            rows.AddRange(CommitRows(entry.Id, details, entry.Decorations, links));

            return rows;
        }

        rows.Add(CommitRow(entry.Id));
        AddRefs(rows, entry.Decorations);
        rows.Add(Blank());
        rows.Add(Plain(Indent + entry.Subject));
        rows.Add(Blank());
        rows.Add(Status(entry, state, stashName));
        return rows;
    }

    /// <summary>The rows of one commit as the Details tab shows them: hash, people, parents, refs and message.</summary>
    /// <param name="id">The commit.</param>
    /// <param name="details">Its details.</param>
    /// <param name="decorations">The refs that point at it.</param>
    /// <param name="links">The tracker rules; references in the message become links.</param>
    internal static List<DetailRow> CommitRows(
        ObjectId id,
        CommitDetails details,
        IReadOnlyList<CommitDecoration> decorations,
        IssueTrackerLinks links)
    {
        var rows = new List<DetailRow> { CommitRow(id) };
        AddPeople(rows, details);
        if (details.IsComparison)
        {
            rows.Add(Labelled("compare", new StyledSegment(CompareText(details), SegmentRole.Hash)));
        }
        else if (!details.IsStash)
        {
            // The parents of a stash commit are internal (base, index, untracked files): not listed.
            AddParents(rows, details);
        }

        AddRefs(rows, decorations);
        rows.Add(Blank());
        AddMessage(rows, details.Message, links);

        return rows;
    }

    private static DetailRow CommitRow(ObjectId id) =>
        Labelled("commit", new StyledSegment(id.ToString(), SegmentRole.Hash));

    // The tree style puts folder rows above the first file; the cursor lands on the first file.
    private static int FirstFileRowOf(List<DetailRow> rows)
    {
        var index = rows.FindIndex(row => row.FileIndex >= 0);

        return index < 0 ? Math.Min(1, rows.Count) : index;
    }

    private static List<DetailRow> BuildChanges(
        GraphEntry entry,
        CommitDetailsState state,
        CommitDetails? details,
        FilePathStyle pathStyle,
        IReadOnlySet<string>? collapsedFolders,
        string? stashName)
    {
        if (details is null)
        {
            return [Status(entry, state, stashName)];
        }

        var heading = $"{FilesHeading(details.Files.Count)}{MergeNote(details)}{CompareNote(details)}";
        if (stashName is not null)
        {
            heading = StashHeading(stashName, details);
        }

        var rows = new List<DetailRow> { new([new StyledSegment(heading, SegmentRole.Faint)]) };
        var untrackedFrom = details.Files.Count - details.UntrackedFileCount;
        if (pathStyle == FilePathStyle.Tree)
        {
            AddTree(rows, details.Files, collapsedFolders, untrackedFrom);
        }
        else
        {
            AddFiles(rows, details.Files, untrackedFrom);
        }

        return rows;
    }

    private static void AddTree(
        List<DetailRow> rows,
        IReadOnlyList<CommitFileChange> files,
        IReadOnlySet<string>? collapsed,
        int untrackedFrom)
    {
        foreach (var row in ChangesTree.Rows(files, collapsed))
        {
            var indent = new string(' ', row.Depth * ChangesTreeIndent);
            if (row.IsFolder)
            {
                var segments = new List<StyledSegment> { new($"{indent}{row.Name}/", SegmentRole.DirectoryName) };
                if (collapsed is not null && collapsed.Contains(row.FolderPath))
                {
                    var count = files.Count(file => FileTreePath.IsUnder(row.FolderPath, file.Path));
                    segments.Add(new StyledSegment($"  {FileCountText(count)}", SegmentRole.Faint));
                }

                rows.Add(new DetailRow(segments, Folder: row.FolderPath));
                continue;
            }

            var file = files[row.FileIndex];
            var mark = Mark(file, row.FileIndex >= untrackedFrom);
            rows.Add(new DetailRow(
                [
                    new StyledSegment($"{indent}{mark}", FileRole(file)),
                    new StyledSegment($" {TreeName(file, row.Name)}", SegmentRole.Plain),
                ],
                FileIndex: row.FileIndex));
        }
    }

    // A rename shows its old name when that sits in the same folder, else the whole old path.
    private static string TreeName(CommitFileChange file, string name) =>
        TreeRowText.FileName(file.Path, name, file.OldPath);

    private static SegmentRole FileRole(CommitFileChange file) => file.Kind switch
    {
        FileChangeKind.Added => SegmentRole.FileAdded,
        FileChangeKind.Deleted => SegmentRole.FileDeleted,
        _ => SegmentRole.FileChanged,
    };

    private static List<DetailRow> BuildFiles(GraphEntry entry, FileTreeView? tree)
    {
        if (tree is not { State: { Commit: { } commit } state }
            || commit != entry.Id
            || state.Status == CommitDetailsStatus.Loading)
        {
            return [new DetailRow([new StyledSegment(UiTexts.Loading, SegmentRole.Loading)])];
        }

        if (state.Status == CommitDetailsStatus.Failed)
        {
            return [Faint($"Could not load the tree (<space>od retries): {state.Error}")];
        }

        if (tree.Rows.Count == 0)
        {
            return [Faint(tree.Filter.Length > 0 ? NoMatch : EmptyTree)];
        }

        return [.. tree.Rows.Select(row => TreeRow(row, tree))];
    }

    private static DetailRow TreeRow(FileTreeRow row, FileTreeView tree)
    {
        var indent = new string(' ', row.Depth * TreeIndent);
        if (row.Kind == FileTreeRowKind.Directory)
        {
            var chevron = row.IsExpanded ? tree.Glyphs.Expanded : tree.Glyphs.Collapsed;
            var segments = new List<StyledSegment>
            {
                new($"{indent}{chevron} ", SegmentRole.Faint),
                new(row.Label, SegmentRole.Heading),
            };
            if (!row.IsExpanded)
            {
                segments.Add(new StyledSegment($"  {FileCountText(row.FileCount)}", SegmentRole.Faint));
            }

            return new DetailRow(segments, Tree: new FileTreeLine(row, chevron, string.Empty));
        }

        // Files line up with the names of directories, which start after their chevron.
        var suffix = row.Kind switch
        {
            FileTreeRowKind.Submodule => "  (submodule)",
            FileTreeRowKind.Symlink => $"  (symlink, {FileSizeText.Of(row.Size ?? 0)})",
            FileTreeRowKind.Executable => $"  (executable, {FileSizeText.Of(row.Size ?? 0)})",
            _ => $"  {FileSizeText.Of(row.Size ?? 0)}",
        };

        return new DetailRow(
            [
                new StyledSegment($"{indent}  {row.Label}", SegmentRole.Plain),
                new StyledSegment(suffix, SegmentRole.Faint),
            ],
            Tree: new FileTreeLine(row, ' ', $" {suffix.TrimStart()}"));
    }

    internal static string FileCountText(int count) =>
        CountText.Plural(count, "file");

    private static DetailRow Faint(string text) => new([new StyledSegment(text, SegmentRole.Faint)]);

    private static DetailRow Status(GraphEntry entry, CommitDetailsState state, string? stashName)
    {
        var what = stashName is null ? "commit" : "stash";
        if (state.Commit == entry.Id && state.Status == CommitDetailsStatus.Failed)
        {
            return Faint($"Could not load the {what} (r retries): {state.Error}");
        }

        return new DetailRow([new StyledSegment(UiTexts.Loading, SegmentRole.Loading)]);
    }

    private static string HashOf(ObjectId id) => ShortHash.Of(id.ToString());

    private static void AddPeople(List<DetailRow> rows, CommitDetails details)
    {
        rows.Add(Labelled("author", Person(details.AuthorName, details.AuthorEmail, details.AuthorTime)));
        if (details.HasDistinctCommitter)
        {
            rows.Add(Labelled("committer", Person(details.CommitterName, details.CommitterEmail, details.CommitterTime)));
        }
    }

    private static StyledSegment Person(string name, string email, DateTimeOffset time) =>
        new($"{name} <{email}>  {ValueFormat.DateTimeZone(time)}", SegmentRole.Plain);

    private static void AddParents(List<DetailRow> rows, CommitDetails details)
    {
        var parents = new StyledSegment(string.Join(' ', details.Parents.Select(HashOf)), SegmentRole.Hash);
        if (details.Parents.Count == 0)
        {
            parents = new StyledSegment("none (root commit)", SegmentRole.Faint);
        }

        rows.Add(Labelled("parents", parents));
    }

    private static void AddRefs(List<DetailRow> rows, IReadOnlyList<CommitDecoration> decorations)
    {
        if (decorations.Count == 0)
        {
            return;
        }

        var segments = new List<StyledSegment> { Label("refs") };
        for (var index = 0; index < decorations.Count; index++)
        {
            if (index > 0)
            {
                segments.Add(new StyledSegment(", ", SegmentRole.Punctuation));
            }

            var decoration = decorations[index];
            segments.Add(decoration.Kind switch
            {
                RefKind.LocalBranch when decoration.IsCurrent => new StyledSegment($"HEAD -> {decoration.Name}", SegmentRole.CurrentBranch),
                RefKind.LocalBranch => new StyledSegment(decoration.Name, SegmentRole.LocalBranch),
                RefKind.RemoteBranch => new StyledSegment(decoration.Name, SegmentRole.RemoteBranch),
                RefKind.Tag => new StyledSegment($"tag: {decoration.Name}", SegmentRole.Tag),
                RefKind.Head => new StyledSegment("HEAD", SegmentRole.CurrentBranch),
                _ => new StyledSegment(decoration.Name, SegmentRole.Faint),
            });
        }

        rows.Add(new DetailRow(segments));
    }

    private static void AddMessage(List<DetailRow> rows, string message, IssueTrackerLinks links)
    {
        foreach (var line in message.Split('\n'))
        {
            var text = line.TrimEnd('\r').Replace('\t', ' ');
            rows.Add(text.Length == 0 ? Blank() : MessageRow(text, links));
        }
    }

    private static DetailRow MessageRow(string text, IssueTrackerLinks links)
    {
        var references = links.Find(text);
        if (references.Count == 0)
        {
            return Plain(Indent + text);
        }

        var segments = new List<StyledSegment> { new(Indent, SegmentRole.Plain) };
        var position = 0;
        foreach (var reference in references)
        {
            if (reference.Start > position)
            {
                segments.Add(new StyledSegment(text[position..reference.Start], SegmentRole.Plain));
            }

            segments.Add(new StyledSegment(text.Substring(reference.Start, reference.Length), SegmentRole.Link));
            position = reference.Start + reference.Length;
        }

        if (position < text.Length)
        {
            segments.Add(new StyledSegment(text[position..], SegmentRole.Plain));
        }

        return new DetailRow(segments, References: references);
    }

    private static void AddFiles(List<DetailRow> rows, IReadOnlyList<CommitFileChange> files, int untrackedFrom)
    {
        for (var index = 0; index < files.Count; index++)
        {
            var file = files[index];
            var role = FileRole(file);
            var mark = Mark(file, index >= untrackedFrom);
            var text = DescribeFile(file);
            rows.Add(new DetailRow(
                [new StyledSegment(mark, role), new StyledSegment(text[Mark(file).Length..], SegmentRole.Plain)],
                new FileRowPath(file.Path, file.OldPath),
                index));
        }
    }

    /// <summary>A merge commit lists its changes against one parent, like the diff pane; name it.</summary>
    private static string MergeNote(CommitDetails details)
    {
        if (details.Parents.Count <= 1 || details.IsComparison)
        {
            return string.Empty;
        }

        var number = (details.ParentIndex + 1).ToString(CultureInfo.InvariantCulture);
        var which = details.ParentIndex == 0 ? "first parent" : $"parent {number}";

        return $" (merge: against {which} {HashOf(details.Parents[details.ParentIndex])})";
    }

    /// <summary>A comparison names its two ends, older first, like the <c>git diff</c> it shows.</summary>
    private static string CompareNote(CommitDetails details) =>
        details.IsComparison ? $" ({CompareText(details)})" : string.Empty;

    private static string CompareText(CommitDetails details) =>
        $"{HashOf(details.CompareOlder!.Value)}..{HashOf(details.CompareNewer!.Value)}";

    private static string StashHeading(string stashName, CommitDetails details)
    {
        var untracked = string.Empty;
        if (details.UntrackedFileCount > 0)
        {
            untracked = $", {details.UntrackedFileCount.ToString(CultureInfo.InvariantCulture)} untracked";
        }

        return $"Stash {stashName}: {FilesHeading(details.Files.Count)}{untracked}";
    }

    private static string FilesHeading(int count) => count switch
    {
        0 => "no files changed",
        1 => "1 file changed",
        _ => $"{count.ToString(CultureInfo.InvariantCulture)} files changed",
    };

    private static string Mark(CommitFileChange file, bool isUntracked) =>
        isUntracked ? UntrackedMark : Mark(file);

    private static string Mark(CommitFileChange file) => ValueFormat.StatusLetter(file.Kind);

    private static StyledSegment Label(string text) => new(text.PadRight(10), SegmentRole.Faint);

    private static DetailRow Labelled(string label, StyledSegment value) => new([Label(label), value]);

    private static DetailRow Plain(string text) => new([new StyledSegment(text, SegmentRole.Plain)]);

    private static DetailRow Blank() => new([]);
}
