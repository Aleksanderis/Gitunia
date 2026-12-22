using Gitunia.Tui.App.Clipboard;
using Gitunia.Tui.App.Sidebar;
using Gitunia.Tui.App.WorkingTree;
using Terminal.Gui.Input;

namespace Gitunia.Tui.App.Shell;

/// <summary>
/// Subscribes the objects of the composition to each other's events: the state to the views, the widgets to the
/// controllers, the terminal's keys to the keymap. The order of the state subscriptions is the order they run in after
/// every command; <c>ShellWiringTests</c> pins it.
/// </summary>
/// <param name="shell">The composed shell.</param>
public sealed class ShellWiring(ShellComposition shell)
{
    private FieldClipboard? _fields;

    /// <summary>Connects everything.</summary>
    public void Connect()
    {
        ConnectState();
        ConnectKeys();
        ConnectMouse();
        ConnectCursors();
        ConnectTerminal();
    }

    private void ConnectState()
    {
        var host = shell.Foundation.Host;
        var panes = shell.Panes;
        var screen = shell.Screen;
        host.Changed += panes.StashView.Reconcile;
        host.Changed += screen.Frames.RefreshOnStateChange;

        // These subscribe themselves to the host and the lists in their constructors; nothing else needs the instances.
        _ = new SidebarPresenter(host, shell.Foundation.Panes.Sidebar, shell.Foundation.Panes.Content.SidebarSource);
        _ = new WorkingTreePresenter(host, shell.Foundation.Panes, screen.View, shell.Foundation.WorkingFocus);
        _ = new GraphSelectionPresenter(host, shell.Foundation.Panes, screen.Binder, panes.StashView, panes.Detail);
        _ = new TabSwitchCoordinator(
            screen.Binder,
            new TabSwitchTargets(panes.Compare, panes.Visual, panes.DiffView, panes.DiffPane, panes.WorkingDiff),
            panes.Detail,
            shell.Foundation.Panes,
            shell.Overlays.Prompts);
        _ = new ScreenResizeCoordinator(
            host,
            shell.Foundation.Chrome,
            shell.Foundation.Terminal,
            new ResizeTargets(panes.DiffPane, shell.Overlays.Settings, shell.Keys.Overlays, screen.PopupTracker));

        host.Changed += screen.View.RefreshChrome;
        host.Changed += screen.Binder.Sync;
        host.Changed += screen.Focus.ApplyFocus;
        host.Changed += panes.Detail.Follow;
        host.Changed += screen.SizeDragger.OnStateChanged;
        host.Changed += panes.QuickJump.CloseIfStale;
        host.Changed += screen.Picker.OnStateChanged;
    }

    private void ConnectKeys()
    {
        var keys = shell.Keys.Keys;
        keys.PendingChanged += shell.Screen.View.RefreshChrome;
        keys.TextKeyPressed += shell.Screen.Picker.OnTextKey;
        keys.TextKeyPressed += shell.Panes.Sidebar.OnKey;
        shell.Route.Overlays.Changed += shell.Screen.Frames.Refresh;
    }

    private void ConnectMouse()
    {
        var view = shell.Screen.View;
        view.Gestured += shell.Keys.GestureRouter.OnGestured;
        view.HintClicked += shell.Keys.GestureRouter.OnHintClicked;
        var fields = new FieldPointerController(
            shell.Foundation.Host,
            shell.Keys.Keys,
            shell.Keys.Mouse,
            shell.Keys.Overlays.ResumeHelpFilter,
            shell.Foundation.Panes.Sidebar,
            shell.Foundation.Panes.Detail);
        view.FieldPointed += pointed =>
        {
            fields.OnPointed(pointed);
            view.RefreshChrome();
        };
        view.MessageClicked += shell.Panes.Commits.OnPointer;
        view.MessageDragged += shell.Panes.Commits.OnPointerDragged;
        view.MessageDragged += _ => shell.Keys.DragScroll.Follow(shell.Panes.Commits);
        view.MessageDragReleased += shell.Keys.DragScroll.Stop;
        view.EdgeDragged += shell.Screen.SizeDragger.OnEdgeDragged;
        view.OverlayLineClicked += shell.Keys.OverlayGestures.OnLineClicked;
        view.OverlayLineShiftClicked += shell.Keys.OverlayGestures.OnLineShiftClicked;
        view.OverlayMenuClicked += shell.Keys.OverlayGestures.OnMenuClicked;
        view.OverlayLineDoubleClicked += shell.Keys.OverlayGestures.OnLineDoubleClicked;
        view.OverlayLineTripleClicked += shell.Keys.OverlayGestures.OnLineTripleClicked;
        view.OverlayDragStarted += shell.Keys.OverlayGestures.OnDragStarted;
        view.OverlayDragged += shell.Keys.OverlayGestures.OnDragged;
        view.OverlayDragReleased += shell.Keys.OverlayGestures.OnDragReleased;
        view.OverlayDragged += (_, _) => shell.Keys.DragScroll.Follow(shell.Keys.TextEditors.Focused);
        view.OverlayDragReleased += shell.Keys.DragScroll.Stop;
        view.PickerRowClicked += shell.Screen.Picker.OnRowClicked;
        view.ChromeRefreshed += shell.Screen.PopupTracker.Sync;
    }

    private void ConnectCursors()
    {
        var panes = shell.Foundation.Panes;
        var visual = shell.Panes.Visual;
        panes.Graph.ValueChanged += (_, _) => visual.OnCursorMoved();
        panes.Detail.ValueChanged += (_, _) => visual.OnCursorMoved();
        panes.Detail.ValueChanged += (_, _) => shell.Panes.DiffPane.OnDetailCursorMoved();
        panes.Diff.ValueChanged += (_, _) => visual.OnCursorMoved();
        panes.WorkingDiff.ValueChanged += (_, _) => visual.OnCursorMoved();
        panes.WorkingUnstaged.ValueChanged += (_, _) => visual.OnCursorMoved();
        panes.WorkingStaged.ValueChanged += (_, _) => visual.OnCursorMoved();
    }

    private void ConnectTerminal()
    {
        var terminal = shell.Foundation.Terminal;
        terminal.ShowCaretFrom(new CaretPresenter(shell.Keys.TextEditors, shell.Screen.View));
        shell.Foundation.Paster.Target = () => (
            shell.Foundation.Host.Workspace.ActiveTab?.Id,
            shell.Overlays.KeyFocus.ViewName(),
            shell.Foundation.Host.State.Shell.ModeChanges);
        _fields = new FieldClipboard(
            shell.Screen.View,
            shell.Foundation.Clipboard,
            shell.Foundation.Paster,
            shell.Keys.Keys,
            shell.Overlays.KeyFocus);
        shell.Foundation.Paster.Read += OnClipboardRead;
        terminal.KeyDown += OnKeyDown;
        terminal.Pasted += shell.Keys.Input.OnPaste;
        terminal.FocusGained += shell.Effects.Runner.CheckActiveTabNow;
        terminal.FocusGained += () => shell.Effects.AutoFetch.SetFocused(true);
        terminal.FocusLost += () => shell.Effects.AutoFetch.SetFocused(false);
        ConnectTerminalColors(terminal);
    }

    // A change of the terminal's theme: a report or a focus-in asks again, and a new answer repaints every view.
    private void ConnectTerminalColors(TerminalHost terminal)
    {
        var colors = shell.Effects.Colors;
        terminal.FocusGained += colors.FocusGained;
        terminal.SequenceReceived += colors.Receive;
        terminal.Resumed += colors.Restart;
        colors.Changed += terminal.ConfigurePalette;
        colors.Changed += shell.Screen.View.RefreshPalette;
    }

    // Esc while a tab chip is dragged only puts the tab back; the keymap does not see it.
    private void OnKeyDown(object? sender, Key key)
    {
        if (key == Key.Esc && shell.Screen.View.CancelTabDrag())
        {
            key.Handled = true;

            return;
        }

        if (_fields?.TryHandle(key) == true)
        {
            key.Handled = true;

            return;
        }

        shell.Keys.Input.OnKeyDown(sender, key);
    }

    private void OnClipboardRead(string text, bool before)
    {
        if (_fields?.TryPaste(text) != true)
        {
            shell.Keys.TextEditors.Paste(text, before);
        }
    }
}
