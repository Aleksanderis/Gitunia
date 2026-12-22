using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Text;
using Gitunia.Tui.Input;
using Gitunia.Tui.Views;
using Terminal.Gui.Input;

namespace Gitunia.Tui.App.Clipboard;

/// <summary>
/// The clipboard keys of the one-line fields, the same as in the multi-line editors: Ctrl-c copies a selection, Ctrl-x
/// cuts it, Ctrl-v pastes. Without a selection Ctrl-c and Ctrl-x keep their other meaning.
/// </summary>
/// <param name="view">Knows the field being typed.</param>
/// <param name="copier">Writes the clipboard.</param>
/// <param name="paster">Reads it.</param>
/// <param name="keys">Types the change into the field.</param>
/// <param name="focus">Which view has the keys.</param>
public sealed class FieldClipboard(
    MainView view,
    ClipboardCopier copier,
    ClipboardPaster paster,
    KeyController keys,
    KeyFocus focus)
{
    /// <summary>Takes a clipboard key of a field; false leaves the key to the keymap.</summary>
    public bool TryHandle(Key key)
    {
        if (view.FieldOnScreen() is not { } field)
        {
            return false;
        }

        if (key == Key.V.WithCtrl)
        {
            paster.Paste(before: false);

            return true;
        }

        var isCut = key == Key.X.WithCtrl;
        if ((!isCut && key != Key.C.WithCtrl) || field.Selection.Length == 0)
        {
            return false;
        }

        copier.Copy(field.Selection, CountText.Plural(field.Selection.Length, "character"));
        if (isCut)
        {
            keys.Handle(new KeyEvent(KeyNames.Delete), focus.ViewName());
        }

        return true;
    }

    /// <summary>Types clipboard text into the field; false when no field is being typed.</summary>
    public bool TryPaste(string text) => view.FieldOnScreen() is not null && keys.Paste(text, focus.ViewName);
}
