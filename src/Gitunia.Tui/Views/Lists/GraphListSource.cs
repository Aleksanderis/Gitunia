using System.Collections;
using System.Collections.Specialized;
using Gitunia.Core.Graph;
using Gitunia.Core.Jump.Models;
using Gitunia.Core.Lists;
using Gitunia.Core.Search.Models;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Git;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Panes;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Views.Theme;
using Terminal.Gui.Views;

namespace Gitunia.Tui.Views.Lists;

/// <summary>
/// Append-only list source over a <see cref="CommitGraph"/>: rows are drawn on demand for the visible range only,
/// so the cost of a frame does not depend on how many commits are loaded. Appending raises one change event per batch.
/// </summary>
public sealed class GraphListSource(CommitGraph graph, GraphGlyphSet initialGlyphs) : IListDataSource, IRangeSource, IJumpSource
{
    private readonly JumpLabelCache _jump = new();
    private GraphRowOptions? _cachedOptions;
    private GraphGlyphSet _glyphs = initialGlyphs;
    private IReadOnlySet<string>? _upstreamGoneBranches;
    private IReadOnlySet<string>? _remoteNamedBranches;
    private ObjectId? _markedCommit;
    private UncommittedChanges? _uncommitted;

    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <summary>Items of the list: the <c>Uncommitted changes</c> row, the loaded commits and the cut marker.</summary>
    public int Count => LeadingRows + graph.Count + (ShowsCutMarker ? 1 : 0);

    /// <summary>Items before the first commit: one while the worktree has changes, else none.</summary>
    public int LeadingRows => Uncommitted is null ? 0 : 1;

    /// <summary>The counts of the <c>Uncommitted changes</c> row above the commits, null for no row (#1557).</summary>
    public UncommittedChanges? Uncommitted
    {
        get => _uncommitted;
        set
        {
            if (_uncommitted == value)
            {
                return;
            }

            var isShifted = (_uncommitted is null) != (value is null);
            _uncommitted = value;
            if (!isShifted)
            {
                return;
            }

            // Every item now stands for another row.
            _cachedOptions = null;
            RangeInvalidated?.Invoke();
            NotifyAppended();
        }
    }

    /// <summary>
    /// The log is cut at the soft row limit and idle: one extra item after the last commit shows the continues-below
    /// marker (#555). It holds no commit, so <see cref="CommitIndexOf"/> gives <c>graph.Count</c> for it and every
    /// consumer bounds-checks that against the graph.
    /// </summary>
    public bool ShowsCutMarker { get; set; }

    public int MaxItemLength => 0;

    /// <summary>The characters rows are drawn with; a change (the label caps setting) shows from the next paint.</summary>
    public GraphGlyphSet Glyphs
    {
        get => _glyphs;
        set
        {
            if (_glyphs == value)
            {
                return;
            }

            _glyphs = value;
            _cachedOptions = null;
            _jump.Invalidate();
        }
    }

    /// <summary>The active graph search whose matches are highlighted, null when none.</summary>
    public SearchQuery? Highlight { get; set; }

    /// <summary>Local branches whose labels name their remotes (#1495). Null for none.</summary>
    public IReadOnlySet<string>? RemoteNamedBranches
    {
        get => _remoteNamedBranches;
        set
        {
            _remoteNamedBranches = value;

            // The names change the width of the ref labels, so quick-jump labels worked out before are stale.
            _jump.Invalidate();
        }
    }

    /// <summary>Local branches whose upstream is gone; their graph labels get a marker. Null for none.</summary>
    public IReadOnlySet<string>? UpstreamGoneBranches
    {
        get => _upstreamGoneBranches;
        set
        {
            _upstreamGoneBranches = value;

            // The marker changes the width of the ref labels, so quick-jump labels worked out before are stale.
            _jump.Invalidate();
        }
    }

    /// <summary>The commit marked for a comparison, which is drawn with a mark; null for none.</summary>
    public ObjectId? MarkedCommit
    {
        get => _markedCommit;
        set
        {
            if (_markedCommit == value)
            {
                return;
            }

            _markedCommit = value;

            // The mark changes the width of the message, so quick-jump labels worked out before are stale.
            _jump.Invalidate();
        }
    }

    /// <summary>The text of an open quick jump, whose targets in view get labels; null when none is open.</summary>
    public string? JumpText
    {
        get => _jump.Text;
        set => _jump.Text = value;
    }

    public bool SuspendCollectionChangedEvent { get; set; }

    public RowRange? Range { get; set; }

    // The graph only grows at the end; only the row above it moves what a range covers.
    public event Action? RangeInvalidated;

    /// <summary>The commit shown by a list item: -1 for the <c>Uncommitted changes</c> row; past the loaded end it is the graph count.</summary>
    public int CommitIndexOf(int item) => item - LeadingRows;

    /// <summary>The list item that shows a commit.</summary>
    /// <param name="commitIndex">The index in the graph.</param>
    public int ItemOf(int commitIndex) => commitIndex + LeadingRows;

    /// <summary>The item is the <c>Uncommitted changes</c> row.</summary>
    /// <param name="item">The list item.</param>
    public bool IsUncommittedRow(int item) => item >= 0 && item < LeadingRows;

    /// <summary>Tells the list that commits were appended to the graph.</summary>
    public void NotifyAppended()
    {
        _jump.Invalidate();
        if (!SuspendCollectionChangedEvent)
        {
            CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }

    /// <summary>The quick-jump targets of <paramref name="text"/> among the commits in view of <paramref name="listView"/>, nearest the cursor first.</summary>
    /// <param name="listView">The list this source is shown in.</param>
    /// <param name="text">The typed text.</param>
    public IReadOnlyList<JumpLabel> JumpLabels(ListView listView, string text)
    {
        var top = CommitIndexOf(listView.Viewport.Y);
        var first = Math.Max(0, top);
        var cursor = CommitIndexOf(listView.SelectedItem ?? 0);
        var firstHash = first >= 0 && first < graph.Count ? graph[first].Id.GetHashCode() : 0;
        var columns = ScreenPadding.Columns(listView);
        var width = PanePadding.GraphTextWidth(listView.Viewport.Width, columns);
        var window = new JumpWindow(first, listView.Viewport.Height - (first - top), cursor);

        return _jump.Labels(text, window, HashCode.Combine(graph.Count, firstHash, width), () => new GraphJumpRows(graph, OptionsFor(width)));
    }

    public bool IsMarked(int item) => false;

    public void SetMark(int item, bool value)
    {
    }

    public IList ToList() => Array.Empty<object>();

    public void Render(ListView listView, bool selected, int item, int col, int row, int width, int viewportX = 0)
    {
        var columns = ScreenPadding.Columns(listView);
        var options = OptionsFor(PanePadding.GraphTextWidth(width, columns));
        var commitIndex = CommitIndexOf(item);
        var isRange = Range?.Contains(item) == true;
        var isRangeCursor = isRange && selected;
        selected |= isRange;
        var line = LineAt(listView, commitIndex, options, selected);
        LinePainter.Paint(
            listView,
            PanePadding.WrapGraph(line, columns),
            col,
            row,
            listView.HasFocus,
            isRange,
            isRangeCursor,
            edgeOnRight: true);
    }

    public void Dispose()
    {
    }

    private StyledLine LineAt(ListView listView, int commitIndex, GraphRowOptions options, bool selected)
    {
        if (commitIndex >= 0 && commitIndex < graph.Count)
        {
            return GraphRowRenderer.Render(graph, commitIndex, options, selected, JumpLabelOf(listView, commitIndex));
        }

        if (ShowsCutMarker && commitIndex == graph.Count)
        {
            return GraphRowRenderer.RenderCutMarker(options, selected);
        }

        if (commitIndex < 0 && Uncommitted is { } changes)
        {
            return GraphRowRenderer.RenderUncommitted(changes, options, selected);
        }

        return GraphRowRenderer.RenderEmpty(options, selected);
    }

    // The labels are worked out once per frame (the first row asks), not once per row.
    private JumpLabel? JumpLabelOf(ListView listView, int commitIndex)
    {
        if (string.IsNullOrEmpty(JumpText))
        {
            return null;
        }

        JumpLabels(listView, JumpText);

        return _jump.LabelOf(commitIndex);
    }

    private GraphRowOptions OptionsFor(int width)
    {
        var laneColumns = GraphRowOptions.ChooseLaneColumns(graph.MaximumLaneCount, width);
        if (_cachedOptions is null
            || _cachedOptions.Width != width
            || _cachedOptions.LaneColumns != laneColumns
            || _cachedOptions.Highlight != Highlight
            || !ReferenceEquals(_cachedOptions.UpstreamGoneBranches, UpstreamGoneBranches)
            || !ReferenceEquals(_cachedOptions.RemoteNamedBranches, RemoteNamedBranches)
            || _cachedOptions.MarkedCommit != MarkedCommit)
        {
            _cachedOptions = new GraphRowOptions(
                width,
                laneColumns,
                _glyphs,
                Highlight,
                UpstreamGoneBranches,
                MarkedCommit,
                RemoteNamedBranches);
        }

        return _cachedOptions;
    }
}
