using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Editing;

/// <summary>
/// The text of a one-line field (a prompt, a filter, a setting) with its caret and selection. Its keys are those of the
/// shared text editor (<see cref="MessageEditor"/>) on one line, so moving, selecting and deleting are the same as in
/// the multi-line editors. Enter is not a key of the field: its owner submits.
/// </summary>
/// <param name="Text">The text.</param>
/// <param name="Caret">Where the caret is, an index into the text.</param>
/// <param name="Anchor">The other end of the selection, an index into the text; null without one.</param>
/// <param name="First">
/// Where a text wider than its field is shown from, as the mouse found it; null (after any key) follows the caret.
/// </param>
public sealed record TextField(string Text = "", int Caret = PromptCaret.End, int? Anchor = null, int? First = null)
{
    public static TextField Of(string text) => new(text);

    public static implicit operator TextField(string text) => Of(text);

    /// <summary>The caret inside the text, on a character boundary.</summary>
    public int CaretColumn => PromptCaret.Clamp(Text, Caret);

    /// <summary>The selected characters; null when nothing is selected.</summary>
    public ColumnRange? Selection
    {
        get
        {
            if (Anchor is not { } anchor)
            {
                return null;
            }

            var other = PromptCaret.Clamp(Text, anchor);

            return other == CaretColumn
                ? null
                : new ColumnRange(Math.Min(other, CaretColumn), Math.Max(other, CaretColumn));
        }
    }

    /// <summary>The selected text, empty without a selection.</summary>
    public string SelectedText => Selection is { } range ? Text[range.Start..range.End] : string.Empty;

    /// <summary>The field after an editing key; null when the key changes nothing here.</summary>
    /// <param name="rawKey">The key.</param>
    public TextField? Apply(KeyEvent rawKey)
    {
        if (rawKey.FieldPointer is { } pointer)
        {
            return Point(pointer);
        }

        var key = rawKey.Normalize();
        if (key.Name is KeyNames.Enter or KeyNames.Tab or KeyNames.Up or KeyNames.Down or KeyNames.PageUp
            or KeyNames.PageDown)
        {
            return null;
        }

        var editor = Editor();
        var command = EditorHostKeys.CommandOf(key);
        if (command == TextCommand.SelectAll)
        {
            editor.SelectAll();
        }
        else if (command is not null || !editor.Apply(key))
        {
            return null;
        }

        return Changed(editor);
    }

    /// <summary>The field with text put in at the caret, over the selection; null when there is none to put.</summary>
    /// <param name="inserted">The text; its line breaks become blanks.</param>
    public TextField? Insert(string inserted)
    {
        var line = inserted.ReplaceLineEndings(" ");
        if (line.Length == 0)
        {
            return null;
        }

        var editor = Editor();
        editor.Insert(line);

        return Changed(editor);
    }

    // The mouse: place the caret, extend the selection to the pointer, or select the word there.
    private TextField? Point(FieldPointer pointer)
    {
        var at = PromptCaret.Clamp(Text, pointer.Index);
        var editor = Editor();
        if (pointer.Kind == FieldPointerKind.Extend)
        {
            var anchor = Selection is null ? CaretColumn : PromptCaret.Clamp(Text, Anchor!.Value);
            editor.SetCursor(0, at);
            editor.SelectFrom(anchor);
        }
        else
        {
            editor.SetCursor(0, at);
            if (pointer.Kind == FieldPointerKind.Word)
            {
                editor.SelectWordAtCursor();
            }
        }

        var first = Math.Min(pointer.First, at);
        var next = Changed(editor);
        if (next is null && (First == first || (First is null && first == 0)))
        {
            return null;
        }

        return (next ?? this) with { First = first };
    }

    private MessageEditor Editor()
    {
        var editor = new MessageEditor();
        editor.SetText(Text);
        editor.SetCursor(0, CaretColumn);
        if (Selection is not null)
        {
            editor.SelectFrom(PromptCaret.Clamp(Text, Anchor!.Value));
        }

        return editor;
    }

    private TextField? Changed(MessageEditor editor)
    {
        var next = new TextField(editor.Text, editor.CursorColumn, editor.AnchorColumn);
        if (next.Selection is null)
        {
            next = next with { Anchor = null };
        }

        var isSame = next.Text == Text && next.CaretColumn == CaretColumn && next.Selection == Selection;

        return isSame ? null : next;
    }
}
