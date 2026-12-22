using Gitunia.Tui.App.Overlays;
using Gitunia.Tui.Input.Editing;
using Terminal.Gui.Input;

namespace Gitunia.Tui.Input;

/// <summary>Takes the key presses and pastes of the terminal: Ctrl-c copies a selection or quits (in a text editor
/// it is the editor's copy), everything else goes through the keymap.</summary>
/// <param name="keys">The keymap engine and its mode.</param>
/// <param name="ctrlC">Copies the selection or quits on Ctrl-c.</param>
/// <param name="focus">Which view has the keys.</param>
/// <param name="editors">The editors, which keep line breaks of a paste.</param>
/// <param name="textEditors">The text editor that has the keys: it takes pastes and Ctrl-c.</param>
public sealed class KeyInput(
    KeyController keys,
    CtrlCHandler ctrlC,
    KeyFocus focus,
    EditorOverlays editors,
    TextEditorInput textEditors)
{
    /// <summary>Handles a key press; sets <see cref="Key.Handled"/> when the app took it.</summary>
    /// <param name="sender">The terminal.</param>
    /// <param name="key">The key press.</param>
    public void OnKeyDown(object? sender, Key key) => key.Handled = HandleKey(key);

    /// <summary>
    /// A bracketed paste types its text, key by key, into whatever text input has Insert or Command mode; elsewhere it
    /// is ignored.
    /// </summary>
    /// <param name="sender">The terminal.</param>
    /// <param name="paste">The paste.</param>
    public void OnPaste(object? sender, PasteEventArgs paste)
    {
        if (string.IsNullOrEmpty(paste.Text))
        {
            return;
        }

        if (textEditors.TryPaste(paste.Text))
        {
            paste.Handled = true;

            return;
        }

        var multiLine = editors.Rebase.IsEditingMessage;
        paste.Handled = keys.Paste(paste.Text, multiLine, focus.ViewName);
    }

    private bool HandleKey(Key key)
    {
        if (ForceQuitKey.IsMatch(key) && !textEditors.TakesCtrlC)
        {
            ctrlC.Press();

            return true;
        }

        var isPickerShowing = focus.IsPickerShowing;

        return keys.Handle(key, focus.ViewName()) || isPickerShowing;
    }
}
