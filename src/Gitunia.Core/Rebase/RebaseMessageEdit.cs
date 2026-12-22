using Gitunia.Core.Editing;

namespace Gitunia.Core.Rebase;

/// <summary>The open message editor of a reword: whose message it edits and the editor holding the text.</summary>
/// <param name="Hash">The full hash of the commit being reworded.</param>
/// <param name="Editor">The multi-line editor with the message so far; never changed once it is in a state.</param>
/// <param name="Seed">The message the editor opened with, to tell a typed draft from an untouched one.</param>
public sealed record RebaseMessageEdit(string Hash, MessageEditor Editor, string Seed = "", int Top = 0)
{
    // The reword box is a few lines in a popup; PageUp and PageDown jump about that far.
    private const int PageRows = 10;

    /// <summary>True when the text differs from what the editor opened with.</summary>
    public bool IsChanged => Editor.Text != Seed;

    /// <summary>A key, command, paste or click of the shared text editor.</summary>
    /// <param name="input">What happened.</param>
    /// <param name="effects">What the change asks of the outside.</param>
    public RebaseMessageEdit Apply(TextEditorEvent input, out AppEffect[] effects)
    {
        var copy = Editor.Clone();
        effects = [.. TextEditing.Apply(copy, input, isTyping: true, PageRows).Effects];

        return this with { Editor = copy };
    }
}
