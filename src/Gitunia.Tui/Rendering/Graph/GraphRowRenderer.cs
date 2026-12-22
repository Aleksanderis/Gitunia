using System.Globalization;
using Gitunia.Core.Graph;
using Gitunia.Core.Jump.Models;
using Gitunia.Core.Search;
using Gitunia.Core.Search.Models;
using Gitunia.Core.Text;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Git.Refs.Models;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Graph;

/// <summary>Draws one graph row: as a table: lanes, message (refs and subject), author, date and short hash, cut to the width.</summary>
public static class GraphRowRenderer
{
    // Blank columns between a row's own lines and its message.
    private const int MinimumLaneGap = 2;

    // Between two labels and after the last one.
    private const string LabelSeparator = " ";

    /// <summary>Before the labels of the commit marked for a comparison.</summary>
    private const string MarkText = "[mark] ";

    private static readonly string CompactGapText = new(' ', GraphColumnLayout.CompactColumnGap);
    private static readonly string SpaciousGapText = new(' ', GraphColumnLayout.SpaciousColumnGap);

    /// <summary>One row of the graph with the diagonal lines its neighbouring rows ask for (see <see cref="GraphDiagonals"/>).</summary>
    /// <param name="graph">The loaded rows.</param>
    /// <param name="index">The row to draw.</param>
    /// <param name="options">The layout of the graph rows.</param>
    /// <param name="isSelected">The cursor is on the row.</param>
    /// <param name="jump">The quick jump label shown on the row, if any.</param>
    public static StyledLine Render(CommitGraph graph, int index, GraphRowOptions options, bool isSelected, JumpLabel? jump = null) =>
        Render(graph[index], options, isSelected, jump, GraphDiagonals.PlanFor(graph, index, options.LaneColumns));

    /// <param name="entry">The commit.</param>
    /// <param name="options">The layout of the graph rows.</param>
    /// <param name="isSelected">The cursor is on the row.</param>
    /// <param name="jump">The quick jump label shown on the row, if any.</param>
    /// <param name="diagonals">The diagonal lines of the row; null draws every lane with bends.</param>
    public static StyledLine Render(
        GraphEntry entry,
        GraphRowOptions options,
        bool isSelected,
        JumpLabel? jump = null,
        RowDiagonals? diagonals = null)
    {
        var columns = options.Columns;
        var ellipsis = options.Glyphs.Ellipsis;
        var isMatch = options.Highlight is { } query && GraphSearchMatcher.IsMatch(query, entry);
        var builder = new LineBuilder(options.Width, ellipsis);
        var layout = MessageLayoutOf(entry, options, diagonals);
        AppendLanes(builder, layout.Cells[..layout.UsedLaneWidth]);
        builder.Append(new string(' ', layout.Gap), SegmentRole.Plain);

        // The message starts right after this row's own lines (#217); the columns after it stay where they are, so the message takes the room the lanes left free.
        var message = new LineBuilder(layout.MessageWidth, ellipsis);
        var decorations = DecorationSegments(entry, options);
        if (jump is { } target)
        {
            JumpOverlay.Append(message, [.. decorations, new StyledSegment(entry.Subject, SegmentRole.Plain)], target);
        }
        else
        {
            AppendAll(message, decorations);
            AppendSubject(message, entry.Subject, isMatch ? options.Highlight : null);
        }

        builder.Append(message.Build());

        if (columns.AuthorWidth > 0)
        {
            var isAuthorMatch = isMatch && options.Highlight!.Field == SearchField.Author;
            AppendColumn(builder, entry.AuthorName, columns.AuthorWidth, isAuthorMatch ? SegmentRole.SearchMatch : SegmentRole.Plain, columns.ColumnGap, ellipsis);
        }

        if (columns.DateWidth > 0)
        {
            var date = columns.DateWidth == GraphColumnLayout.DateOnlyWidth
                ? ValueFormat.Date(entry.AuthorTime)
                : ValueFormat.DateTime(entry.AuthorTime);
            AppendColumn(builder, date, columns.DateWidth, SegmentRole.Faint, columns.ColumnGap, ellipsis);
        }

        if (columns.HashWidth > 0)
        {
            var isHashMatch = isMatch && options.Highlight!.Field == SearchField.Hash;
            AppendColumn(builder, ShortHash.Of(entry.Id.ToString()), columns.HashWidth, isHashMatch ? SegmentRole.SearchMatch : SegmentRole.Hash, columns.ColumnGap, ellipsis);
        }

        return builder.Build(SegmentRole.Plain, isSelected);
    }

    /// <summary>Columns the message of a row (ref labels and subject) can use: what a quick jump label must fit in.</summary>
    /// <param name="entry">The commit.</param>
    /// <param name="options">The layout of the graph rows.</param>
    public static int MessageColumns(GraphEntry entry, GraphRowOptions options) => MessageLayoutOf(entry, options, null).MessageWidth;

    /// <summary>Columns the message of a row can use, with the diagonal lines of the row.</summary>
    /// <param name="graph">The loaded rows.</param>
    /// <param name="index">The row.</param>
    /// <param name="options">The layout of the graph rows.</param>
    public static int MessageColumns(CommitGraph graph, int index, GraphRowOptions options) =>
        MessageLayoutOf(graph[index], options, GraphDiagonals.PlanFor(graph, index, options.LaneColumns)).MessageWidth;

    /// <summary>The message of a row as plain text, ref labels then subject: the text a quick jump matches against.</summary>
    /// <param name="entry">The commit.</param>
    /// <param name="options">The layout of the graph rows.</param>
    public static string MessageText(GraphEntry entry, GraphRowOptions options) =>
        string.Concat(DecorationSegments(entry, options).Select(segment => segment.Text)) + entry.Subject;

    /// <summary>
    /// The row above the newest commit while the worktree has changes (#1557): a hollow node, the title and the counts
    /// that are not zero. It holds no commit.
    /// </summary>
    /// <param name="changes">The counts.</param>
    /// <param name="options">The layout of the graph rows.</param>
    /// <param name="isSelected">The cursor is on the row.</param>
    public static StyledLine RenderUncommitted(UncommittedChanges changes, GraphRowOptions options, bool isSelected)
    {
        var builder = new LineBuilder(options.Width, options.Glyphs.Ellipsis);
        builder.Append(options.Glyphs.MergeNode.ToString(), SegmentRole.Faint);
        builder.Append(new string(' ', MinimumLaneGap), SegmentRole.Plain);
        builder.Append(LeadingRow.UncommittedTitle, SegmentRole.Heading);
        AppendCount(builder, changes.Staged, "staged", SegmentRole.Faint);
        AppendCount(builder, changes.Unstaged, "unstaged", SegmentRole.Faint);

        return builder.Build(SegmentRole.Plain, isSelected);
    }

    /// <summary>
    /// The row at the top of the graph while files are conflicted (#1592): a mark, how many files, and at the right
    /// <c>resolve</c>, with the key while <c>Enter</c> acts on the row. It holds no commit.
    /// </summary>
    /// <param name="rows">The rows above the commits; its count of conflicted files is shown.</param>
    /// <param name="enterKey">The key that opens the row, empty while it does not act there (the cursor is
    /// elsewhere) or when unbound.</param>
    /// <param name="options">The layout of the graph rows.</param>
    /// <param name="isSelected">The cursor is on the row.</param>
    public static StyledLine RenderConflicts(
        GraphLeadingRows rows,
        string enterKey,
        GraphRowOptions options,
        bool isSelected)
    {
        var builder = new LineBuilder(options.Width, options.Glyphs.Ellipsis);
        builder.Append("!", SegmentRole.Warning);
        builder.Append(new string(' ', MinimumLaneGap), SegmentRole.Plain);
        builder.Append(LeadingRow.ConflictsTitle(rows.Conflicted), SegmentRole.Warning);

        var label = rows.EditorOpens ? HintVerb.Resolve : "mergetool";
        var hint = enterKey.Length > 0 ? $"{enterKey} {label}" : label;
        var room = builder.Remaining - TextWidth.Of(hint) - 1;
        if (room >= MinimumLaneGap)
        {
            builder.Append(new string(' ', room), SegmentRole.Plain);
            if (enterKey.Length > 0)
            {
                HintBar.AppendInRow(builder, enterKey, label);
            }
            else
            {
                builder.Append(label, SegmentRole.Plain);
            }
        }

        return builder.Build(SegmentRole.Plain, isSelected);
    }

    /// <summary>A row past the loaded end.</summary>
    public static StyledLine RenderEmpty(GraphRowOptions options, bool isSelected) =>
        new LineBuilder(options.Width, options.Glyphs.Ellipsis).Build(SegmentRole.Plain, isSelected);

    /// <summary>
    /// The row under the last loaded commit of a log cut at the soft row limit (#555): a faint lane stroke and a
    /// hint that <c>G</c> loads the rest. It holds no commit.
    /// </summary>
    /// <param name="options">The layout of the graph rows.</param>
    /// <param name="isSelected">The cursor is on the row.</param>
    public static StyledLine RenderCutMarker(GraphRowOptions options, bool isSelected)
    {
        var stroke = options.Glyphs.IsAscii ? ":" : "⋮";
        var builder = new LineBuilder(options.Width, options.Glyphs.Ellipsis);
        builder.Append(stroke, SegmentRole.Faint);
        builder.Append(" more commits below, G loads the rest", SegmentRole.Faint);

        return builder.Build(SegmentRole.Plain, isSelected);
    }

    private static void AppendCount(LineBuilder builder, int count, string label, SegmentRole role)
    {
        if (count == 0)
        {
            return;
        }

        builder.Append(new string(' ', MinimumLaneGap), SegmentRole.Plain);
        builder.Append($"{count.ToString(CultureInfo.InvariantCulture)} {label}", role);
    }

    private static GraphMessageLayout MessageLayoutOf(GraphEntry entry, GraphRowOptions options, RowDiagonals? diagonals)
    {
        var cells = LaneCellBuilder.Build(entry.Row, options.LaneColumns, options.Glyphs, entry.Decorations.Count > 0, diagonals);
        var usedLaneWidth = UsedLaneWidth(cells);
        var areaWidth = options.Columns.LaneWidth + 1;
        var gap = Math.Min(MinimumLaneGap, areaWidth - usedLaneWidth);

        return new GraphMessageLayout(cells, usedLaneWidth, gap, options.Columns.MessageWidth + areaWidth - usedLaneWidth - gap);
    }

    // Columns from the left up to the last one that has a line; at least one, for the node.
    private static int UsedLaneWidth(GraphCell[] cells)
    {
        var used = cells.Length;
        while (used > 1 && cells[used - 1].Glyph == " ")
        {
            used--;
        }

        return used;
    }

    private static string GapText(int gap) => gap == GraphColumnLayout.SpaciousColumnGap ? SpaciousGapText : CompactGapText;

    // One column after a gap: the text clipped to the column and padded so the next column lines up.
    private static void AppendColumn(LineBuilder builder, string text, int width, SegmentRole role, int gap, string ellipsis)
    {
        builder.Append(GapText(gap), SegmentRole.Plain);
        builder.Append(new LineBuilder(width, ellipsis).Append(text, role).Build());
    }

    private static void AppendSubject(LineBuilder builder, string subject, SearchQuery? highlight)
    {
        if (highlight is null || !GraphSearchMatcher.TryFindInSubject(highlight, subject, out var start, out var length))
        {
            // A message hit whose text sits in the body only has nothing to underline, so the whole subject is marked.
            var role = highlight?.Field == SearchField.Body ? SegmentRole.SearchMatch : SegmentRole.Plain;
            builder.Append(subject, role);
            return;
        }

        builder.Append(subject[..start], SegmentRole.Plain);
        builder.Append(subject.Substring(start, length), SegmentRole.SearchMatch);
        builder.Append(subject[(start + length)..], SegmentRole.Plain);
    }

    private static void AppendLanes(LineBuilder builder, GraphCell[] cells)
    {
        var start = 0;
        for (var index = 1; index <= cells.Length; index++)
        {
            if (index < cells.Length && cells[index].Color == cells[start].Color)
            {
                continue;
            }

            var run = string.Concat(cells[start..index].Select(cell => cell.Glyph));
            var color = cells[start].Color;
            builder.Append(run, color < 0 ? SegmentRole.Plain : SegmentRole.Lane, Math.Max(color, 0));
            start = index;
        }
    }

    private static void AppendAll(LineBuilder builder, List<StyledSegment> segments)
    {
        foreach (var segment in segments)
        {
            builder.Append(segment.Text, segment.Role, segment.ColorIndex);
        }
    }

    private static List<StyledSegment> DecorationSegments(GraphEntry entry, GraphRowOptions options)
    {
        var glyphs = options.Glyphs;
        var labels = RefLabelBuilder.Build(
            entry.Decorations,
            options.UpstreamGoneBranches,
            options.RemoteNamedBranches);
        var builder = new List<StyledSegment>();
        if (options.MarkedCommit == entry.Id)
        {
            // The text says it too, so the mark does not depend on colour (ux-workflows.md, "Comparing two commits").
            builder.Add(new StyledSegment(MarkText, SegmentRole.Tag));
        }

        if (labels.Count == 0)
        {
            return builder;
        }

        for (var index = 0; index < labels.Count; index++)
        {
            if (index > 0)
            {
                builder.Add(new StyledSegment(LabelSeparator, SegmentRole.Punctuation));
            }

            AppendLabel(builder, labels[index], ChipColorOf(entry.Row, labels[index]), glyphs);
        }

        builder.Add(new StyledSegment(LabelSeparator, SegmentRole.Punctuation));

        return builder;
    }

    // A chip is coloured by its branch, not by its lane (#849). A branch the layout did not see on this commit (added
    // by an incremental reload since) takes the colour of its name, which is stable but may equal a neighbour's until
    // the next full read.
    private static int ChipColorOf(GraphRow row, RefLabel label)
    {
        if (label.Kind is not (RefKind.LocalBranch or RefKind.RemoteBranch))
        {
            return row.NodeColor;
        }

        var name = BranchColors.ShortName(label.Kind, label.Name);
        foreach (var slot in row.LabelSlots ?? [])
        {
            if (slot.Name == name)
            {
                return slot.Slot;
            }
        }

        return BranchColors.PreferredSlot(name);
    }

    // A branch is one box: the HEAD mark, the remote glyph and the upstream-gone mark sit inside it, next to the name
    // (#804, #1602), with a space of padding on each side so the text never touches the box edge (#827), unless caps
    // close the box (#854).
    private static void AppendLabel(List<StyledSegment> builder, RefLabel label, int colorIndex, GraphGlyphSet glyphs)
    {
        switch (label.Kind)
        {
            case RefKind.LocalBranch or RefKind.RemoteBranch:
                var prefix = BranchPrefix(label, glyphs);
                var suffix = RemoteSuffix(label, glyphs);
                // Part of the box text, so it takes the label's readable foreground on every row (#1602).
                var gone = label.IsUpstreamGone ? glyphs.UpstreamGone : "";
                // The caps are lane-coloured text on the row background (the LaneCap role), so they meet the box on a
                // selected row too.
                AppendCap(builder, glyphs.LabelCapLeft, colorIndex);
                // The caps already round the box off, so with them the text sits tight against them (#854).
                var padding = glyphs.HasLabelCaps ? "" : " ";
                var trailing = TrailingPadding(label, glyphs);
                var text = $"{padding}{prefix}{label.Name}{suffix}{gone}{trailing}";
                builder.Add(new StyledSegment(text, SegmentRole.LaneLabel, colorIndex));
                AppendCap(builder, glyphs.LabelCapRight, colorIndex);
                break;
            case RefKind.Tag:
                builder.Add(new StyledSegment($"tag: {label.Name}", SegmentRole.Tag));
                break;
            case RefKind.Head:
                builder.Add(new StyledSegment("HEAD", SegmentRole.CurrentBranch));
                break;
            default:
                builder.Add(new StyledSegment(label.Name, SegmentRole.Faint));
                break;
        }
    }

    // The remote glyph is a Nerd Font icon: terminals such as kitty, Ghostty and WezTerm draw it over the next cell
    // only when that cell is blank and clip it to one cell otherwise, so it keeps a space before the right cap.
    private static string TrailingPadding(RefLabel label, GraphGlyphSet glyphs)
    {
        // The remote names and the upstream-gone mark after the glyph end in text, so only a last glyph needs the
        // blank cell.
        var endsWithRemoteGlyph = label.HasRemote && label.RemoteNames.Length == 0 && !label.IsUpstreamGone;

        return !glyphs.HasLabelCaps || endsWithRemoteGlyph ? " " : "";
    }

    // The remote glyph, followed by the remote names when the branch has several remotes on different commits (#1495).
    private static string RemoteSuffix(RefLabel label, GraphGlyphSet glyphs)
    {
        if (!label.HasRemote)
        {
            return "";
        }

        return label.RemoteNames.Length == 0 ? glyphs.Remote : $"{glyphs.Remote} {label.RemoteNames}";
    }

    private static void AppendCap(List<StyledSegment> builder, string cap, int colorIndex)
    {
        if (cap.Length > 0)
        {
            builder.Add(new StyledSegment(cap, SegmentRole.LaneCap, colorIndex));
        }
    }

    private static string BranchPrefix(RefLabel label, GraphGlyphSet glyphs)
    {
        if (label.Kind != RefKind.LocalBranch)
        {
            return "";
        }

        return label.IsCurrent ? glyphs.CurrentBranch : glyphs.LocalBranch;
    }
}
