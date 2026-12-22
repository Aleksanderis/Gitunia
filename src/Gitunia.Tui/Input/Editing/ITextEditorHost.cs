using Gitunia.Core.Editing;

namespace Gitunia.Tui.Input.Editing;

/// <summary>A place that shows a text editor: it passes events on and says where the caret is.</summary>
public interface ITextEditorHost
{
    /// <summary>True while the editor is typed in and its caret shows.</summary>
    bool IsTyping { get; }

    /// <summary>Gives an event to the host's editor.</summary>
    /// <param name="input">What happened.</param>
    void Send(TextEditorEvent input);

    /// <summary>Where the typing caret is, null when it is not shown.</summary>
    CaretPlace? Caret();

    /// <summary>
    /// Takes the selection of the current drag one line further when its pointer is past the text; false when it is not,
    /// or the text ends there.
    /// </summary>
    bool ContinueDrag();

    /// <summary>The drag ended.</summary>
    void EndDrag();
}
