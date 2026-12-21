using Gitunia.Core.Workspaces.Repositories;
using Gitunia.App;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Tui.Input;
using Gitunia.Tui.App.Panes;
using Gitunia.Tui.App.Tabs;
using Gitunia.Tui.Rendering.Panes;
using Gitunia.Tui.Rendering.Screen;
using Gitunia.Tui.Views;

namespace Gitunia.Tui.App.Shell;

/// <summary>
/// The pane sizes are repository tab state: whoever changed them (the resize keys, a divider drag), the panes follow. A
/// drag of a divider or a pane title row becomes a command.
/// </summary>
public sealed class PaneSizeDragger
{
    private readonly Dispatcher _host;
    private readonly PaneArrangements _arrangements;
    private readonly IPaneChrome _chrome;
    private readonly IActiveSessions _sessions;
    private readonly KeyFocus _focus;
    private readonly IWorkingTreeFocus _working;
    private PaneSizes? _laidOutSizes;
    private int? _laidOutListWidth;
    private bool _laidOutBanner;

    /// <param name="host">Takes the size command.</param>
    /// <param name="arrangements">The saved sizes and the zoom.</param>
    /// <param name="chrome">The screen height; lays the panes out again.</param>
    /// <param name="sessions">A tab without a diff has nothing to resize.</param>
    /// <param name="focus">A drag is ignored while an overlay or the picker is open.</param>
    /// <param name="working">Tells whether the Changes view diff fills the view, which leaves no divider to drag.</param>
    public PaneSizeDragger(
        Dispatcher host,
        PaneArrangements arrangements,
        IPaneChrome chrome,
        IActiveSessions sessions,
        KeyFocus focus,
        IWorkingTreeFocus working)
    {
        _host = host;
        _arrangements = arrangements;
        _chrome = chrome;
        _sessions = sessions;
        _focus = focus;
        _working = working;
    }

    /// <summary>A divider or a pane title row is dragged to a screen cell.</summary>
    /// <param name="edge">The edge.</param>
    /// <param name="column">The pointer column.</param>
    /// <param name="row">The pointer row.</param>
    public void OnEdgeDragged(PaneEdge edge, int column, int row)
    {
        if (edge == PaneEdge.WorkingLists)
        {
            DragWorkingLists(column);

            return;
        }

        if (_focus.IsBlocked || _sessions.ActiveSession()?.Diff is null || _arrangements.Arrangement().Zoomed is not null)
        {
            return;
        }

        var frameHeight = ScreenLayout.FrameHeight(_chrome.ScreenSize.Width, _chrome.ScreenSize.Height, _arrangements.HasBanner());
        var sizes = PaneResizer.Drag(_arrangements.SizesOfActiveTab(), edge, column, row, frameHeight);
        if (_host.Workspace.ActiveTabId is { } tabId && _arrangements.SizesOfActiveTab() != sizes)
        {
            _host.Dispatch(new TabCommand(tabId, new SetPaneSizesCommand(sizes.SidebarWidth, sizes.BottomHeight, sizes.DetailWidth)));
        }
    }

    /// <summary>Lays the panes out again when the active tab's sizes changed.</summary>
    public void OnStateChanged()
    {
        var sizes = _arrangements.SizesOfActiveTab();
        var listWidth = _working.ListWidth();
        var hasBanner = _arrangements.HasBanner();
        if (sizes != _laidOutSizes || listWidth != _laidOutListWidth || hasBanner != _laidOutBanner)
        {
            _laidOutSizes = sizes;
            _laidOutListWidth = listWidth;
            _laidOutBanner = hasBanner;
            _chrome.Relayout();
        }
    }

    private void DragWorkingLists(int column)
    {
        if (_focus.IsBlocked || _working.IsDiffZoomed() || _host.Workspace.ActiveTab is not { } tab
            || tab.View.Mode != TabViewMode.WorkingTree)
        {
            return;
        }

        var width = PaneSizing.WorkingListWidth(_chrome.ScreenSize.Width, column - 1);
        if (width == 0 || PaneSizing.WorkingListWidth(_chrome.ScreenSize.Width, tab.View.WorkingListWidth) == width)
        {
            return;
        }

        _host.Dispatch(new TabCommand(tab.Id, new SetWorkingListWidthCommand(width)));
    }
}
