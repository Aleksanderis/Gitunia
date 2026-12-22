using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Text;

namespace Gitunia.Core.Editing;

/// <summary>
/// The key table of the text editors on top of the line keys (<see cref="LineEditKeys"/>): copy, cut, paste, undo, redo
/// and select all. <see cref="TextEditing"/> applies them.
/// </summary>
public static class EditorHostKeys
{
    /// <summary>The notice when undo has nothing to take back.</summary>
    public static readonly string NothingToUndoNotice = UiTexts.Nothing("undo");

    /// <summary>The notice when redo has nothing to bring back.</summary>
    public static readonly string NothingToRedoNotice = UiTexts.Nothing("redo");

    /// <summary>What the clipboard notice calls the copied text.</summary>
    public const string SelectionDescription = "selected text";

    private static readonly KeyEvent CopyKey = new("c", KeyModifiers.Ctrl);
    private static readonly KeyEvent CopyAliasKey = new("w", KeyModifiers.Alt);
    private static readonly KeyEvent CutKey = new("x", KeyModifiers.Ctrl);
    private static readonly KeyEvent PasteKey = new("v", KeyModifiers.Ctrl);
    private static readonly KeyEvent UndoKey = new("z", KeyModifiers.Ctrl);
    private static readonly KeyEvent RedoKey = new("y", KeyModifiers.Ctrl);
    private static readonly KeyEvent SelectAllKey = new("a", KeyModifiers.Ctrl);

    /// <summary>
    /// The editor command of a normalized key, null for a key that types or moves. The keymap binds the same keys in the
    /// views of the text editors, so hints and help show them.
    /// </summary>
    /// <param name="key">The key, after <see cref="KeyEvent.Normalize"/>.</param>
    public static TextCommand? CommandOf(KeyEvent key)
    {
        if (key == CopyKey || key == CopyAliasKey)
        {
            return TextCommand.Copy;
        }

        if (key == CutKey)
        {
            return TextCommand.Cut;
        }

        if (key == PasteKey)
        {
            return TextCommand.Paste;
        }

        if (key == UndoKey)
        {
            return TextCommand.Undo;
        }

        if (key == RedoKey)
        {
            return TextCommand.Redo;
        }

        return key == SelectAllKey ? TextCommand.SelectAll : null;
    }
}
