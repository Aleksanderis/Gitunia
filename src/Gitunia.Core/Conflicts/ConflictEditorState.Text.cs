using Gitunia.Core.Editing;

namespace Gitunia.Core.Conflicts;

// The result pane as a host of the shared text editor: what is the conflict editor's own is following the change with
// the conflict regions, one undo step per change outside typing, and the register that p puts.
public sealed partial record ConflictEditorState
{
    /// <summary>True while the result has a Normal mode selection.</summary>
    public bool HasResultVisual => ActivePane == ConflictPane.Result && Result.Editor.Visual != TextVisual.None;

    /// <summary>The text editor event applied to the result; a no-op outside the result pane.</summary>
    /// <param name="input">What happened.</param>
    /// <param name="pageRows">The rows of the result pane.</param>
    public ConflictTextUpdate ApplyText(TextEditorEvent input, int pageRows = 10)
    {
        if (IsVersionPane)
        {
            return new ConflictTextUpdate(this, null);
        }

        var before = Snapshot();
        var result = TextEditing.Apply(Result.Editor, input, IsEditing, pageRows);
        Result.Reconcile(result.FirstChangedRow);
        var after = SyncedFromResult();
        if (result.CopiedText is { } copied)
        {
            after = after with { Yank = new ConflictYank(copied.TrimEnd('\n'), copied.EndsWith('\n')) };
        }

        // Typing is one step of the conflict's own undo already; outside it every change is one.
        if (!IsEditing && !Result.Matches(before.Buffer))
        {
            var undo = (UndoStack ?? []).Append(before).TakeLast(UndoLimit).ToList();
            after = after with { UndoStack = undo, RedoStack = [] };
        }

        return new ConflictTextUpdate(after, result);
    }
}
