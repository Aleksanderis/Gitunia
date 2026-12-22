using System.Collections.Immutable;
using Gitunia.App;
using Gitunia.App.Tabs;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Tui.Views;
using Gitunia.Core.Graph;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git;
using Gitunia.Git.Refs.Models;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Views.Lists;
using Terminal.Gui.Views;

namespace Gitunia.Tui.App.Tabs;

/// <summary>
/// Keeps the graph list showing the active tab: swaps the list source when the active tab changes and restores the tab's
/// own selection and scroll position, waiting for the streamed rows when the selected commit is not loaded yet.
/// </summary>
public sealed class GraphTabBinder(
    Dispatcher host,
    TabSessionRegistry<TerminalTabSession> registry,
    IPaneLists lists,
    GraphListSource emptySource,
    IPaneChrome chrome)
{
    private readonly ListView _graph = lists.ListOf(PaneKind.Graph);
    private TerminalTabSession? _goneSession;
    private ImmutableArray<GitRef> _goneRefs;
    private bool _hasShown;
    private TabId? _shownTabId;
    private TerminalTabSession? _shownSession;
    private bool _restorePending;
    private int _itemBeforeReplace;
    private int _rowBeforeReplace;
    private bool _followsHeadBeforeReplace;
    private LeadingRowKind? _leadingRowBeforeReplace;
    private bool _showsUncommittedRow = true;

    // Tabs that were put on HEAD once; a reloaded session (worktree switch, evicted tab) keeps the tab's own selection.
    private readonly HashSet<TabId> _openedTabs = [];

    /// <summary>Raised when the shown tab changed, with the session that was shown and the one that is shown now (either may be null).</summary>
    public event Action<TerminalTabSession?, TerminalTabSession?>? Switched;

    /// <summary>Raised after rows were appended or the shown tab changed, so searches can look at the new rows.</summary>
    public event Action? GraphChanged;

    /// <summary>
    /// Raised after a reloaded graph was put back under the selection, also when the cursor row did not change (so the
    /// list raised no event) although another commit is on it now (#1206). Raised while <see cref="IsReplacing"/> is true.
    /// </summary>
    public event Action? SelectionReplaced;

    /// <summary>True while the list is changed on purpose; selection changes then must not be written back to the workspace.</summary>
    public bool IsSuspended { get; private set; }

    /// <summary>True while a reloaded graph is put back under the selection; the row moves without the user.</summary>
    public bool IsReplacing { get; private set; }

    /// <summary>Where the rows above the commits take their key text from.</summary>
    public ChipKeys Keys { get; init; } = ChipKeys.Default;

    /// <summary>
    /// Whether a dirty worktree gets the <c>Uncommitted changes</c> row (#1574); a change shows on the list at once.
    /// </summary>
    public bool ShowsUncommittedRow
    {
        get => _showsUncommittedRow;
        set
        {
            if (_showsUncommittedRow == value)
            {
                return;
            }

            _showsUncommittedRow = value;
            ShowLeadingRows(_shownSession);
        }
    }

    /// <summary>Call after every workspace change: does nothing unless the active tab changed.</summary>
    public void Sync()
    {
        var activeId = host.Workspace.ActiveTabId;
        var session = activeId is { } shownId ? registry.GetValueOrDefault(shownId) : null;
        ShowUpstreamGone(session);
        ShowCompareMark(session);
        ShowLeadingRows(session);

        // A tab pointed at another worktree gets a new session under the same id: its graph is shown from here on.
        if (_hasShown && activeId == _shownTabId && session == _shownSession)
        {
            return;
        }

        _hasShown = true;
        _shownTabId = activeId;
        var previousSession = _shownSession;
        if (previousSession is not null)
        {
            previousSession.Changed -= OnSessionChanged;
            previousSession.GraphReplacing -= OnGraphReplacing;
            previousSession.GraphReplaced -= OnGraphReplaced;
        }

        _shownSession = activeId is { } id ? registry.GetValueOrDefault(id) : null;

        IsSuspended = true;
        try
        {
            _graph.Source = _shownSession?.Source ?? emptySource;
            _graph.SelectedItem = null;
            _restorePending = _shownSession is not null;
            Switched?.Invoke(previousSession, _shownSession);
            if (_shownSession is not null)
            {
                _shownSession.Changed += OnSessionChanged;
                _shownSession.GraphReplacing += OnGraphReplacing;
                _shownSession.GraphReplaced += OnGraphReplaced;
                TryRestore();
            }
        }
        finally
        {
            IsSuspended = false;
        }

        GraphChanged?.Invoke();
        chrome.RefreshChrome();
    }

    // The branches whose upstream is gone or whose remotes are named come from the tab's refs; rebuilt only when
    // the refs were replaced.
    private void ShowUpstreamGone(TerminalTabSession? session)
    {
        if (session is null
            || host.Workspace.ActiveTab is not { } tab
            || (ReferenceEquals(session, _goneSession) && tab.Refs == _goneRefs))
        {
            return;
        }

        _goneSession = session;
        _goneRefs = tab.Refs;
        session.Source.UpstreamGoneBranches = UpstreamGoneBranches.Of(tab.Refs);
        session.Source.RemoteNamedBranches = RemoteNamedBranches.Of(tab.Refs);
        _graph.SetNeedsDraw();
    }

    // The mark is part of the tab's state; the list source only draws it.
    private void ShowCompareMark(TerminalTabSession? session)
    {
        if (session is null
            || host.Workspace.ActiveTab is not { } tab
            || session.Source.MarkedCommit == tab.View.CompareMark)
        {
            return;
        }

        session.Source.MarkedCommit = tab.View.CompareMark;
        _graph.SetNeedsDraw();
    }

    // The rows above the commits come from the tab's status (#1557, #1592); the setting hides only the Uncommitted
    // changes one (#1574).
    private void ShowLeadingRows(TerminalTabSession? session)
    {
        if (session is null || host.Workspace.ActiveTab is not { } tab)
        {
            return;
        }

        var source = session.Source;
        source.Keys = Keys;
        var rows = GraphLeadingRows.Of(tab, _showsUncommittedRow);
        if (source.Leading == rows)
        {
            return;
        }

        // A list not on screen yet is restored after this, and new counts move no row.
        if (source.Leading.HasRowsOf(rows) || !ReferenceEquals(_graph.Source, source))
        {
            source.Leading = rows;
            _graph.SetNeedsDraw();

            return;
        }

        ShiftRows(session, rows);
    }

    // Rows appear or leave: the cursor stays on its commit or row and the commits on their screen rows, except that a
    // list at the top shows the new rows. A cursor on a row that leaves goes to HEAD.
    private void ShiftRows(TerminalTabSession session, GraphLeadingRows rows)
    {
        var source = session.Source;
        var item = _graph.SelectedItem;
        var top = _graph.Viewport.Y;
        var onRow = item is { } selected ? source.LeadingRowAt(selected) : null;
        var leavesCursor = onRow is { } left && rows.ItemOf(left) < 0;
        var shift = rows.Count - source.Leading.Count;
        var headIndex = Math.Max(0, session.Graph.HeadIndex());

        IsSuspended = true;
        IsReplacing = true;
        try
        {
            source.Leading = rows;
            var wanted = item + shift;
            if (leavesCursor)
            {
                wanted = source.ItemOf(headIndex);
            }
            else if (onRow is { } stays)
            {
                wanted = rows.ItemOf(stays);
            }
            else if (shift > 0 && session.Graph.Count == 0)
            {
                wanted = 0;
            }

            var count = source.Count;
            _graph.SelectedItem = wanted is { } row && count > 0 ? Math.Clamp(row, 0, count - 1) : null;
            var shiftedTop = top > 0 ? top + shift : 0;
            var lastTop = Math.Max(0, count - _graph.Viewport.Height);
            _graph.Viewport = _graph.Viewport with { Y = Math.Clamp(shiftedTop, 0, lastTop) };
            if (_graph.SelectedItem is not null)
            {
                _graph.EnsureSelectedItemVisible();
            }

            SelectionReplaced?.Invoke();
        }
        finally
        {
            IsSuspended = false;
            IsReplacing = false;
        }

        if (leavesCursor && headIndex < session.Graph.Count)
        {
            SelectAndRemember(session.Graph[headIndex].Id, _graph.Viewport.Y);
        }

        chrome.RefreshChrome();
    }

    private void OnGraphReplacing()
    {
        _itemBeforeReplace = _graph.SelectedItem ?? 0;
        _rowBeforeReplace = Math.Max(0, _itemBeforeReplace - _graph.Viewport.Y);
        _followsHeadBeforeReplace = IsOnHead(_itemBeforeReplace);
        _leadingRowBeforeReplace = _shownSession?.Source.LeadingRowAt(_itemBeforeReplace);
    }

    // A cursor on HEAD (on the newest commit when there is no HEAD yet) follows HEAD to its new place; a cursor in the history stays where it is.
    private bool IsOnHead(int item)
    {
        if (_shownSession is not { } session)
        {
            return false;
        }

        var commitIndex = session.Source.CommitIndexOf(item);

        if (commitIndex < 0 || commitIndex >= session.Graph.Count)
        {
            return false;
        }

        var headIndex = session.Graph.HeadIndex();

        return commitIndex == (headIndex >= 0 ? headIndex : 0);
    }

    // A refreshed log keeps the selected commit selected and on the same screen row; when the commit is gone the old position stays.
    private void OnGraphReplaced()
    {
        IsReplacing = true;
        try
        {
            RestoreAfterReplace();
            SelectionReplaced?.Invoke();
        }
        finally
        {
            IsReplacing = false;
        }
    }

    private void RestoreAfterReplace()
    {
        if (_shownSession is not { } session)
        {
            return;
        }

        var rowItem = _leadingRowBeforeReplace is { } row ? session.Source.Leading.ItemOf(row) : -1;
        if (rowItem >= 0)
        {
            SelectLeadingRow(rowItem);

            return;
        }

        var count = session.Source.Count;
        var wanted = host.Workspace.ActiveTab?.View.SelectedCommit;
        var headIndex = _followsHeadBeforeReplace ? session.Graph.HeadIndex() : -1;
        var index = headIndex >= 0 ? headIndex : IndexOfSelected(session, wanted);
        var kept = Math.Max(_itemBeforeReplace, session.Source.LeadingRows);
        var item = index >= 0 ? session.Source.ItemOf(index) : Math.Min(kept, Math.Max(0, count - 1));
        var top = Math.Clamp(item - _rowBeforeReplace, 0, Math.Max(0, count - _graph.Viewport.Height));
        if ((headIndex >= 0 && item < _graph.Viewport.Height) || session.ReplaceShowsNewest)
        {
            top = 0;
        }

        IsSuspended = index >= 0 || wanted is null;
        try
        {
            _graph.SelectedItem = item;
            _graph.Viewport = _graph.Viewport with { Y = top };
        }
        finally
        {
            IsSuspended = false;
        }

        // The cursor followed HEAD to another commit: the saved selection and scroll follow it.
        if (headIndex >= 0 && session.Graph[headIndex].Id != wanted)
        {
            SelectAndRemember(session.Graph[headIndex].Id, top);

            return;
        }

        // The selected commit is gone: the row now shows another one, so the saved selection must follow even when the list raised no event.
        if (index < 0 && wanted is not null && host.Workspace.ActiveTabId is { } tabId)
        {
            var commitIndex = session.Source.CommitIndexOf(item);
            if (commitIndex >= 0 && commitIndex < session.Graph.Count)
            {
                host.Dispatch(new TabCommand(tabId, new SelectCommitCommand(session.Graph[commitIndex].Id)));
            }
        }
    }

    private void SelectLeadingRow(int item)
    {
        IsSuspended = true;
        try
        {
            _graph.SelectedItem = item;
            _graph.Viewport = _graph.Viewport with { Y = 0 };
        }
        finally
        {
            IsSuspended = false;
        }
    }

    private static int IndexOfSelected(TerminalTabSession session, ObjectId? wanted) =>
        wanted is { } commit ? session.Graph.IndexOf(commit) : -1;

    private void SelectAndRemember(ObjectId commit, int top)
    {
        if (host.Workspace.ActiveTabId is not { } tabId)
        {
            return;
        }

        host.Dispatch(new TabCommand(tabId, new SelectCommitCommand(commit)));
        host.Dispatch(new TabCommand(tabId, new ScrollToCommand(top)));
    }

    private void OnSessionChanged()
    {
        if (_restorePending)
        {
            IsSuspended = true;
            try
            {
                TryRestore();
            }
            finally
            {
                IsSuspended = false;
            }
        }

        _graph.SetNeedsDraw();
        GraphChanged?.Invoke();
        chrome.RefreshChrome();
    }

    private void TryRestore()
    {
        var tab = host.Workspace.ActiveTab;
        if (_shownSession is not { } session || tab is null)
        {
            _restorePending = false;
            return;
        }

        var count = session.Source.Count;
        if (session.Graph.Count == 0)
        {
            // The row above the commits of a repository without any is all there is.
            _restorePending = session.IsLoading;
            if (!session.IsLoading && count > 0)
            {
                _graph.SelectedItem = 0;
            }

            return;
        }

        if (!_openedTabs.Contains(tab.Id))
        {
            OpenAtHead(session, tab);

            return;
        }

        if (tab.View.SelectedLeadingRow is { } leadingRow)
        {
            RestoreLeadingRow(session, tab, leadingRow);

            return;
        }

        var index = tab.View.SelectedCommit is { } wanted ? session.Graph.IndexOf(wanted) : -1;
        if (index < 0 && tab.View.SelectedCommit is not null && !session.IsGraphComplete && !session.ExpansionFailed)
        {
            // The remembered commit may lie below the soft row limit: load the rest and wait for it.
            session.RequestExpand();

            return;
        }

        var item = index >= 0 ? session.Source.ItemOf(index) : 0;
        _graph.SelectedItem = item;
        _graph.EnsureSelectedItemVisible();
        var offset = tab.View.ScrollOffset;
        var height = _graph.Viewport.Height;
        if (index >= 0 && offset <= item && item < offset + height && offset != _graph.Viewport.Y)
        {
            _graph.Viewport = _graph.Viewport with { Y = Math.Min(offset, Math.Max(0, count - height)) };
        }

        _restorePending = false;
    }

    // A row that left while the tab was not shown sends the cursor to HEAD, as on screen.
    private void RestoreLeadingRow(TerminalTabSession session, RepositoryState tab, LeadingRowKind row)
    {
        var item = session.Source.Leading.ItemOf(row);
        if (item < 0)
        {
            OpenAtHead(session, tab);

            return;
        }

        SelectLeadingRow(item);
        _restorePending = false;
    }

    // The first time a tab is shown it opens on HEAD, not on the selection saved by the last session.
    private void OpenAtHead(TerminalTabSession session, RepositoryState tab)
    {
        var headIndex = session.Graph.HeadIndex();
        if (headIndex < 0 && session.IsLoading)
        {
            // HEAD may still be streaming in: show the newest commit meanwhile and decide when it arrives or the load ends.
            _graph.SelectedItem ??= session.Source.LeadingRows;

            return;
        }

        var index = Math.Max(0, headIndex);
        _graph.SelectedItem = session.Source.ItemOf(index);
        _graph.Viewport = _graph.Viewport with { Y = 0 };
        _graph.EnsureSelectedItemVisible();
        _openedTabs.Add(tab.Id);
        _restorePending = false;
        var isStale = tab.View.SelectedLeadingRow is not null
            || tab.View.ScrollOffset != _graph.Viewport.Y;
        if (index < session.Graph.Count && (isStale || tab.View.SelectedCommit != session.Graph[index].Id))
        {
            SelectAndRemember(session.Graph[index].Id, _graph.Viewport.Y);
        }
    }
}
