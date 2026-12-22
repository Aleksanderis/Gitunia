using Gitunia.Tui.Input.Drag;

namespace Gitunia.Tui.Input.Editing;

/// <summary>
/// Keeps the drag of a text editor going while the pointer rests past the text, when no mouse events arrive: the host
/// takes the selection one line further each time, which scrolls it, until the button is released or the text ends.
/// </summary>
/// <param name="ui">Waits between the steps.</param>
public sealed class TextDragScroll(IUiDelay ui)
{
    private ITextEditorHost? _editor;
    private bool _isWaiting;

    /// <summary>A drag of the editor moved.</summary>
    /// <param name="editor">The editor, null when the drag is over none.</param>
    public void Follow(ITextEditorHost? editor)
    {
        _editor = editor;
        Wait();
    }

    /// <summary>The button was released.</summary>
    public void Stop()
    {
        _editor?.EndDrag();
        _editor = null;
    }

    private void Wait()
    {
        if (_isWaiting)
        {
            return;
        }

        _isWaiting = true;
        ui.RunAfter(DragAutoScroll.Interval, Step);
    }

    private void Step()
    {
        _isWaiting = false;
        if (_editor?.ContinueDrag() == true)
        {
            Wait();
        }
    }
}
