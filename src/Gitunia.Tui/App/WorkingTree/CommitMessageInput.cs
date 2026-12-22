using Gitunia.App;
using Gitunia.Core.Commits;
using Gitunia.Core.Editing;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Running;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Tui.Input;
using Gitunia.Tui.Input.Editing;
using Gitunia.Tui.Rendering.Panes;
using Gitunia.Tui.Views;

namespace Gitunia.Tui.App.WorkingTree;

/// <summary>
/// Turns the keys and clicks of the commit message box into commands (ux-workflows.md, workflow 2, "Message and
/// commit"). The
/// state decides what they do (<c>Core/Commits</c>); this class only asks whether the box takes an action, dispatches
/// it, and
/// gives the box the keys typed in Insert mode next to the other prompts.
/// </summary>
/// <param name="host">The state and where commands go.</param>
/// <param name="route">Runs an action as if its key had been pressed (for the Enter this class passes on).</param>
public sealed class CommitMessageInput(Dispatcher host, IActionRoute route) : ITextKeyHandler, ITextEditorHost
{
    private MessagePointer? _drag;

    /// <inheritdoc />
    public bool IsTyping => IsEditing;

    /// <inheritdoc />
    public void Send(TextEditorEvent input)
    {
        if (host.Workspace.ActiveTab is { Commit.Draft: not null } tab)
        {
            host.Dispatch(new CommitTextInput(tab.Id, input));
        }
    }

    /// <inheritdoc />
    public CaretPlace? Caret()
    {
        if (host.Workspace.ActiveTab is not { Commit.Draft: { } draft } tab
            || tab.Running.IsRunning(RunningOperationKind.Commit))
        {
            return null;
        }

        var row = draft.Editor.CursorRow - draft.Top;
        if (row < 0 || row >= draft.Rows)
        {
            return null;
        }

        var column = MessageEditorRenderer.CaretColumn(draft.Editor, draft.Columns);

        return new CaretPlace(TextSurface.MessageBox, column, row);
    }

    /// <summary>A click on the box's text.</summary>
    /// <param name="at">Where it was.</param>
    public void OnPointer(MessagePointer at)
    {
        if (PointerTarget(at.Column, at.Row, at.TextWidth) is { } target)
        {
            Send(new TextClicked(target.Line, target.Column, at.Extends, at.StartsDrag));
        }
    }

    /// <summary>
    /// A drag over the box's text with the button held: the drag's first cell was placed like a click, so the selection
    /// starts there.
    /// </summary>
    /// <param name="at">Where the pointer is.</param>
    public void OnPointerDragged(MessagePointer at)
    {
        _drag = at;
        if (host.Workspace.ActiveTab?.Commit.Draft is not { } draft)
        {
            return;
        }

        // One line past the box at most, so a step past an edge scrolls one line. A box not drawn yet has no edges.
        var row = draft.Rows > 0 ? Math.Clamp(at.Row, -1, draft.Rows) : at.Row;
        if (PointerTarget(at.Column, row, at.TextWidth) is { } target)
        {
            Send(new TextDragged(target.Line, target.Column));
        }
    }

    /// <inheritdoc />
    public bool ContinueDrag()
    {
        if (_drag is not { } at
            || host.Workspace.ActiveTab?.Commit.Draft is not { } draft
            || (at.Row >= 0 && at.Row < draft.Rows))
        {
            return false;
        }

        var row = draft.Editor.CursorRow;
        var column = draft.Editor.CursorColumn;
        OnPointerDragged(at);

        return host.Workspace.ActiveTab?.Commit.Draft?.Editor is { } moved
            && (moved.CursorRow != row || moved.CursorColumn != column);
    }

    /// <inheritdoc />
    public void EndDrag() => _drag = null;

    /// <summary>True while the message box of the active tab takes typed keys.</summary>
    public bool IsEditing => CommitRules.IsEditing(host.State);

    /// <summary>True while the focused message box shows its cursor: Insert mode, and the box's Normal mode.</summary>
    public bool ShowsCursor => CommitRules.ShowsCursor(host.State);

    /// <summary>Runs the action when it concerns the message box; false lets the other handlers have it.</summary>
    /// <param name="tab">The active tab, showing the Changes view.</param>
    /// <param name="action">The action.</param>
    public bool TryExecute(RepositoryState tab, ActionId action, int? count = null)
    {
        if (!CommitRules.Takes(host.State, tab, action))
        {
            return false;
        }

        if (action == ActionIds.WorkingTreeMessageNewLine && !CommitRules.IsEditing(host.State, tab))
        {
            // Enter in another prompt's Insert mode (such as the search) is that prompt's accept.
            route.Route(ActionIds.InputAccept, null);

            return true;
        }

        host.Dispatch(new CommitActionPressed(tab.Id, action, count));

        return true;
    }

    /// <summary>Gives a key typed in Insert mode to the editor when the box owns Insert mode; true when it took the
    /// key.</summary>
    /// <param name="key">The key.</param>
    public bool HandleTextKey(KeyEvent key)
    {
        if (host.Workspace.ActiveTab is not { } tab
            || !CommitRules.IsEditing(host.State, tab)
            || tab.Running.IsRunning(RunningOperationKind.Commit)
            || tab.Commit.Draft is null)
        {
            return false;
        }

        host.Dispatch(new CommitKeyTyped(tab.Id, key));

        return true;
    }

    // The line and display column of a pointer cell; only the cursor's own line is scrolled sideways, and only
    // while it is drawn with the cursor.
    private PointerTarget? PointerTarget(int textColumn, int row, int textWidth)
    {
        if (host.Workspace.ActiveTab is not { Commit.Draft: { } draft } tab)
        {
            return null;
        }

        var editor = draft.Editor;
        var line = Math.Clamp(draft.Top + row, 0, editor.Lines.Count - 1);
        var shows = CommitRules.ShowsCursor(host.State);
        var offset = shows && line == editor.CursorRow ? MessageEditorRenderer.ScrollOffset(editor, textWidth) : 0;

        return new PointerTarget(tab.Id, line, Math.Max(0, textColumn) + offset);
    }
}
