using Gitunia.App;
using Gitunia.Core.Editing;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Tui.Input.Editing;

/// <summary>
/// The one way into the text editor that has the keys: which host it is, its pastes, its claim on <c>Ctrl-c</c> and its
/// caret. Typed keys and mouse events reach the hosts through their own routes and go to the same
/// <see cref="TextEditorEvent"/>s.
/// </summary>
/// <param name="host">The key mode.</param>
/// <param name="focus">Which view has the keys.</param>
/// <param name="commit">The commit message box.</param>
/// <param name="conflict">The result pane of the conflict editor.</param>
public sealed class TextEditorInput(
    Dispatcher host,
    KeyFocus focus,
    ITextEditorHost commit,
    ITextEditorHost conflict,
    ITextEditorHost reword)
{
    /// <summary>The editor whose text pane has the keys, null when none has.</summary>
    public ITextEditorHost? Focused => focus.ViewName() switch
    {
        DefaultKeymap.WorkingMessageView => commit,
        DefaultKeymap.ConflictResultView => conflict,
        DefaultKeymap.RebaseEditorView when reword.IsTyping => reword,
        _ => null,
    };

    /// <summary>
    /// True while <c>Ctrl-c</c> is the editor's copy: while typing and while a selection is open. It never quits there.
    /// </summary>
    public bool TakesCtrlC => Focused is not null && host.State.Shell.Mode is KeyMode.Insert or KeyMode.Visual;

    /// <summary>Gives a paste to the focused editor as one change; false when no editor has the keys.</summary>
    /// <param name="text">The text.</param>
    public bool TryPaste(string text)
    {
        if (Focused is not { } editor)
        {
            return false;
        }

        editor.Send(new TextPasted(text));

        return true;
    }

    /// <summary>A paste that came back from the clipboard.</summary>
    /// <param name="text">The text.</param>
    /// <param name="before">Before the cursor instead of after it.</param>
    public void Paste(string text, bool before) => Focused?.Send(new TextPasted(text, before));

    /// <summary>Where the typing caret of the focused editor is, null for none.</summary>
    public CaretPlace? Caret() => Focused is { IsTyping: true } editor ? editor.Caret() : null;
}
