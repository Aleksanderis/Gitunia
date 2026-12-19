using Gitunia.Core.Keymap;
using Gitunia.Core.Mouse;
using Gitunia.Tui.App.Blame;

namespace Gitunia.Tui.App.Overlays.Clicks;

/// <summary>A click on the blame view; with its dropdown open, a click beside the menu closes it.</summary>
public sealed class BlameClickTarget(BlameInput blame, OverlayCover cover) : IOverlayClickTarget
{
    /// <inheritdoc />
    public OverlayClick? ClickAt(int line, int column)
    {
        if (blame.IsOpen && cover.ViewName() == DefaultKeymap.ContextMenuView)
        {
            return new OverlayClick(DefaultMouseMap.BackdropView);
        }

        return OverlayClick.OfEditor(blame.OnLineClicked(line, column, out var handled), handled);
    }
}
