using Gitunia.Core.IssueTracker;
using Gitunia.Core.Text;
using Gitunia.Git.Commits.Models;
using Gitunia.Tui.Rendering.Details;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>
/// The commit above a history diff: the rows of the Details tab (<see cref="DetailContentBuilder.CommitRows"/>),
/// wrapped to a width so that a long subject or body can be read in full.
/// </summary>
public static class CommitDetailsBlock
{
    // The column between the divider of the frame and the text, as the diff below has for its marker.
    private const string Margin = " ";

    /// <summary>The wrapped lines, none when there is no commit.</summary>
    /// <param name="details">The commit.</param>
    /// <param name="width">Columns of the block.</param>
    /// <param name="glyphs">The characters to draw with.</param>
    public static List<StyledLine> Lines(CommitDetails? details, int width, GraphGlyphSet glyphs)
    {
        var lines = new List<StyledLine>();
        if (details is null)
        {
            return lines;
        }

        var rows = DetailContentBuilder.CommitRows(details.Id, details, [], IssueTrackerLinks.None);
        foreach (var row in rows)
        {
            foreach (var segments in Wrap(row.Segments, width - Margin.Length))
            {
                var builder = new LineBuilder(width, glyphs.Ellipsis).Append(Margin, SegmentRole.Plain);
                foreach (var segment in segments)
                {
                    builder.Append(segment.Text, segment.Role, segment.ColorIndex);
                }

                lines.Add(builder.Build());
            }
        }

        return lines;
    }

    /// <summary>The line between the block and the diff; it says how many lines of the block are still below.</summary>
    /// <param name="below">Lines of the block not shown below the last one.</param>
    /// <param name="width">Columns of the block.</param>
    /// <param name="glyphs">The characters to draw with.</param>
    public static StyledLine Rule(int below, int width, GraphGlyphSet glyphs)
    {
        var builder = new LineBuilder(width, glyphs.Ellipsis);
        if (below > 0)
        {
            builder.Append(new string(glyphs.Horizontal, 2), SegmentRole.Divider);
            builder.Append($" {CountText.Plural(below, "more line")} ", SegmentRole.Faint);
        }

        return builder.Append(new string(glyphs.Horizontal, builder.Remaining), SegmentRole.Divider).Build();
    }

    // A row that fits keeps its pieces. A longer one wraps beside its label (or its own indent), in the role of its
    // text.
    private static IEnumerable<IReadOnlyList<StyledSegment>> Wrap(IReadOnlyList<StyledSegment> row, int width)
    {
        var text = string.Concat(row.Select(segment => segment.Text));
        if (TextWidth.Of(text) <= width)
        {
            return [row];
        }

        var isLabelled = row.Count > 1 && row[0].Role == SegmentRole.Faint;
        var indent = isLabelled ? row[0].Text.Length : text.Length - text.TrimStart().Length;

        // An indent that leaves no room for text is dropped, and a label then gets a line of its own.
        var fits = indent < width / 2;
        indent = fits ? indent : 0;
        var first = isLabelled ? row[0] : new StyledSegment(new string(' ', indent), SegmentRole.Plain);
        var rest = new StyledSegment(new string(' ', indent), SegmentRole.Plain);
        var body = isLabelled ? text[row[0].Text.Length..] : text.TrimStart();
        var role = row[^1].Role;

        var ownLine = isLabelled && !fits;
        var lines = WordWrap.Lines(body, Math.Max(1, width - indent))
            .Select((line, index) =>
                (IReadOnlyList<StyledSegment>)[index == 0 && !ownLine ? first : rest, new(line, role)]);

        return ownLine ? lines.Prepend([row[0]]) : lines;
    }
}
