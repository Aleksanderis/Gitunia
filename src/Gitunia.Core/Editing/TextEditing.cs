using Gitunia.Core.Text;
using Gitunia.Core.Clipboard;
using Gitunia.Core.Effects;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Status;

namespace Gitunia.Core.Editing;

/// <summary>
/// The one behaviour of every multi-line text editor: typed keys, commands, paste and the mouse. A host passes its text,
/// whether it is being typed in and the rows it shows, and keeps only what is its own (save, submit, taking a side).
/// </summary>
public static class TextEditing
{
    /// <summary>The notice when there is nothing to copy or cut.</summary>
    public const string NothingSelectedNotice = $"{UiTexts.NothingIsSelected}: Shift with the arrows or a drag selects";

    private const string LineBreak = "\n";

    /// <summary>Applies an event to the editor.</summary>
    /// <param name="editor">The editor, changed in place.</param>
    /// <param name="input">What happened.</param>
    /// <param name="isTyping">The host is in Insert mode.</param>
    /// <param name="pageRows">The rows the host shows, for <c>PageUp</c> and <c>PageDown</c>.</param>
    public static TextEditResult Apply(MessageEditor editor, TextEditorEvent input, bool isTyping, int pageRows)
    {
        var first = editor.ChangeStartRow;

        return input switch
        {
            TextKeyTyped typed => Key(editor, typed.Key.Normalize(), pageRows, first),
            TextCommandRun run => Run(editor, run.Command, isTyping, first),
            TextPasted pasted => Paste(editor, pasted, isTyping, first),
            TextClicked clicked => Click(editor, clicked, isTyping, first),
            TextDragged dragged => Drag(editor, dragged, isTyping, first),
            TextWordSelected word => Word(editor, word, isTyping, first),
            _ => throw new UnhandledCommandException(input),
        };
    }

    private static TextEditResult Done(int first, params AppEffect[] effects) => new([.. effects], first);

    private static TextEditResult Key(MessageEditor editor, KeyEvent key, int pageRows, int first)
    {
        if (EditorHostKeys.CommandOf(key) is { } command)
        {
            return Run(editor, command, isTyping: true, first);
        }

        var isShift = key.Modifiers.HasFlag(KeyModifiers.Shift);
        if (key.Name is KeyNames.PageUp or KeyNames.PageDown)
        {
            Page(editor, (key.Name == KeyNames.PageDown ? 1 : -1) * Math.Max(1, pageRows - 1), isShift);

            return Done(first);
        }

        if (ChangeKindOf(editor, key) is not { } kind)
        {
            editor.Apply(key);

            return Done(first);
        }

        editor.BeginChange(kind);
        editor.Apply(key);
        editor.EndChange();

        return Done(first);
    }

    // Null for a key that only moves.
    private static TextChangeKind? ChangeKindOf(MessageEditor editor, KeyEvent key)
    {
        var isText = key.IsPrintable || (key.Modifiers == KeyModifiers.None && key.Name is KeyNames.Enter or KeyNames.Tab);
        var isDelete = LineEditKeys.Resolve(key) is { } action && LineEditKeys.Deletes(action);
        if (!isText && !isDelete)
        {
            return null;
        }

        if (editor.HasSelection)
        {
            return TextChangeKind.Replace;
        }

        if (isDelete)
        {
            return TextChangeKind.Delete;
        }

        return key.Name is " " or KeyNames.Enter or KeyNames.Tab ? TextChangeKind.Gap : TextChangeKind.Word;
    }

    private static void Page(MessageEditor editor, int lines, bool extends)
    {
        var direction = Math.Sign(lines);
        if (!extends && editor.Visual == TextVisual.None)
        {
            editor.ClearSelection();
        }

        var vertical = new KeyEvent(direction > 0 ? KeyNames.Down : KeyNames.Up, extends ? KeyModifiers.Shift : KeyModifiers.None);
        for (var step = 0; step < Math.Abs(lines); step++)
        {
            editor.Apply(vertical);
        }
    }

    private static TextEditResult Run(MessageEditor editor, TextCommand command, bool isTyping, int first)
    {
        switch (command)
        {
            case TextCommand.Copy:
                return Copy(editor, isCut: false, first);
            case TextCommand.Cut:
                return Copy(editor, isCut: true, first);
            case TextCommand.Paste:
                return Done(first, new ReadClipboardEffect());
            case TextCommand.PasteBefore:
                return Done(first, new ReadClipboardEffect(Before: true));
            case TextCommand.CopyLine:
                return CopyLine(editor, first);
            case TextCommand.Undo:
                return editor.Undo() ? Done(0) : Done(first, Notice(EditorHostKeys.NothingToUndoNotice));
            case TextCommand.Redo:
                return editor.Redo() ? Done(0) : Done(first, Notice(EditorHostKeys.NothingToRedoNotice));
            case TextCommand.SelectAll:
                editor.SelectAll();
                break;
            case TextCommand.ToggleSelect:
                Toggle(editor, TextVisual.Characters);
                break;
            case TextCommand.ToggleSelectLines:
                Toggle(editor, TextVisual.Lines);
                break;
            case TextCommand.SelectLine:
                editor.SelectLineAtCursor();
                break;
            default:
                editor.EndVisual();
                editor.SelectWordAtCursor();
                KeepWordInNormalMode(editor, isTyping);
                break;
        }

        return Done(first);
    }

    private static void Toggle(MessageEditor editor, TextVisual visual)
    {
        if (editor.Visual == visual)
        {
            editor.EndVisual();
        }
        else
        {
            editor.StartVisual(visual);
        }
    }

    private static PostStatusEffect Notice(string text) => new(text, StatusSeverity.Warning);

    private static TextEditResult Copy(MessageEditor editor, bool isCut, int first)
    {
        if (!editor.HasSelection)
        {
            return Done(first, Notice(NothingSelectedNotice));
        }

        var text = editor.SelectedText;
        var copy = new CopyToClipboardEffect(text, EditorHostKeys.SelectionDescription);
        if (isCut)
        {
            editor.BeginChange(TextChangeKind.Replace);
            editor.DeleteSelection();
            editor.EndChange();
        }
        else if (editor.Visual != TextVisual.None)
        {
            // As in vim: a Normal mode copy ends the selection, at its start.
            var start = editor.Selection!.Value.Start;
            editor.EndVisual();
            editor.SetCursor(start.Row, start.Column);
        }

        return new TextEditResult([copy], first, text);
    }

    // Whole lines end with a line break, so a paste puts them as lines again.
    private static TextEditResult CopyLine(MessageEditor editor, int first)
    {
        var text = $"{editor.Lines[editor.CursorRow]}{LineBreak}";

        return new TextEditResult([new CopyToClipboardEffect(text, "1 line")], first, text);
    }

    // While typing the text goes in at the caret; in Normal mode it goes after the cursor (or before it), whole lines
    // below (or above) its line.
    private static TextEditResult Paste(MessageEditor editor, TextPasted pasted, bool isTyping, int first)
    {
        var text = pasted.Text;
        if (text.Length == 0)
        {
            return Done(first);
        }

        var normalized = text.Replace("\r\n", LineBreak).Replace("\r", LineBreak);
        editor.BeginChange(TextChangeKind.Replace);
        if (editor.Visual == TextVisual.Lines)
        {
            var whole = normalized.EndsWith(LineBreak, StringComparison.Ordinal) ? normalized[..^1] : normalized;
            editor.ReplaceSelectedLines(whole.Split(LineBreak));
        }
        else if (isTyping || editor.HasSelection)
        {
            editor.Insert(normalized);
        }
        else if (normalized.EndsWith(LineBreak, StringComparison.Ordinal) && pasted.Before)
        {
            var row = editor.CursorRow;
            editor.MoveToLineStart();
            editor.Insert(normalized);
            editor.SetCursor(row, 0);
        }
        else if (normalized.EndsWith(LineBreak, StringComparison.Ordinal))
        {
            var row = editor.CursorRow;
            editor.MoveToLineEnd();
            editor.Insert($"{LineBreak}{normalized[..^1]}");
            editor.SetCursor(row + 1, 0);
            first = row + 1;
        }
        else
        {
            if (!pasted.Before)
            {
                editor.MoveRightInLine();
            }

            editor.Insert(normalized);
        }

        editor.EndChange();

        return Done(first);
    }

    private static TextEditResult Click(MessageEditor editor, TextClicked clicked, bool isTyping, int first)
    {
        var row = Math.Clamp(clicked.Row, 0, editor.Lines.Count - 1);
        if (clicked.Extends)
        {
            if (!isTyping && editor.Visual == TextVisual.None)
            {
                editor.StartVisual(TextVisual.Characters);
            }

            editor.ExtendTo(row, Math.Max(0, clicked.Column));
        }
        else
        {
            editor.EndVisual();
            editor.PlaceCursor(row, Math.Max(0, clicked.Column));
        }

        return Done(first);
    }

    private static TextEditResult Drag(MessageEditor editor, TextDragged dragged, bool isTyping, int first)
    {
        if (!isTyping && editor.Visual == TextVisual.None)
        {
            editor.StartVisual(TextVisual.Characters);
        }

        var row = Math.Clamp(dragged.Row, 0, editor.Lines.Count - 1);
        editor.ExtendTo(row, Math.Max(0, dragged.Column));

        return Done(first);
    }

    private static TextEditResult Word(MessageEditor editor, TextWordSelected word, bool isTyping, int first)
    {
        editor.EndVisual();
        editor.PlaceCursor(Math.Clamp(word.Row, 0, editor.Lines.Count - 1), Math.Max(0, word.Column));
        editor.SelectWordAtCursor();
        KeepWordInNormalMode(editor, isTyping);

        return Done(first);
    }

    // The block cursor selects the character it is on, so it ends on the last one of the word.
    private static void KeepWordInNormalMode(MessageEditor editor, bool isTyping)
    {
        if (!isTyping && editor.HasSelection)
        {
            editor.StartVisual(TextVisual.Characters);
            editor.MoveLeftInLine();
        }
    }
}
