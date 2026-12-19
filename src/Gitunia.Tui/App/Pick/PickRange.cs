using Gitunia.Core.Graph;
using Gitunia.Core.Lists;

namespace Gitunia.Tui.App.Pick;

/// <summary>Turns a Visual range of graph list rows into the hashes of the commits it covers.</summary>
public static class PickRange
{
    /// <summary>
    /// The commits of the rows, newest first as the graph shows them. The rows above the commits and rows past the loaded
    /// end are left out, so a range that reaches beyond the graph never reads outside it.
    /// </summary>
    public static IReadOnlyList<string> Hashes(CommitGraph graph, RowRange range, int leadingRows = 0)
    {
        var first = Math.Max(0, range.First - leadingRows);
        var last = Math.Min(graph.Count - 1, range.Last - leadingRows);
        if (last < first)
        {
            return [];
        }

        return [.. Enumerable.Range(first, last - first + 1).Select(index => graph[index].Id.ToString())];
    }
}
