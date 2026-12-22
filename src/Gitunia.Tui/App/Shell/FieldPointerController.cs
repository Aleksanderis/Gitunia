using Gitunia.App;
using Gitunia.Core.Editing;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Settings;
using Gitunia.Tui.App.Overlays;
using Gitunia.Tui.Input;
using Terminal.Gui.ViewBase;

namespace Gitunia.Tui.App.Shell;

/// <summary>
/// The mouse in the one-line fields: a filter that is not being typed is opened first, then the pointer action goes to
/// the field that has the keys.
/// </summary>
/// <param name="host">Takes the commands and holds the key mode.</param>
/// <param name="keys">Gives the pointer to the typed field.</param>
/// <param name="mouse">Runs the action that opens a filter.</param>
/// <param name="overlays">Opens the help filter again.</param>
/// <param name="sidebar">The pane whose filter is under the sidebar.</param>
/// <param name="detail">The pane whose filter the status bar shows.</param>
public sealed class FieldPointerController(
    Dispatcher host,
    KeyController keys,
    MouseController mouse,
    OverlayController overlays,
    View sidebar,
    View detail)
{
    /// <summary>Handles a pointer action on a field.</summary>
    public void OnPointed(FieldPointed pointed)
    {
        if (pointed.Idle is { } idle)
        {
            if (keys.Mode != KeyMode.Normal && idle != IdleField.Help && idle != IdleField.Settings)
            {
                return;
            }

            Open(idle);
        }

        keys.Point(pointed.Action);
    }

    private void Open(IdleField idle)
    {
        switch (idle)
        {
            case IdleField.Sidebar:
                sidebar.SetFocus();
                mouse.Run(ActionIds.SidebarFilter);
                break;
            case IdleField.FileTree:
                detail.SetFocus();
                mouse.Run(ActionIds.DetailFilter);
                break;
            case IdleField.Help:
                overlays.ResumeHelpFilter();
                break;
            case IdleField.Settings:
                host.Dispatch(new SettingsFilterResumed());
                break;
        }
    }
}
