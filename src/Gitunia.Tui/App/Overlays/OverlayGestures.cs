using Gitunia.Tui.App.Overlays.Clicks;
using Gitunia.Core.Keymap;
using Gitunia.Core.Mouse;
using Gitunia.Tui.App.Blame;
using Gitunia.Tui.Input;

namespace Gitunia.Tui.App.Overlays;

/// <summary>
/// The mouse on an open overlay: a click goes to the overlay under it (by the router), a double-click and a drag only
/// mean something in the conflict editor, whose version rows start a Visual selection.
/// </summary>
/// <param name="mouse">Runs the action a gesture is bound to.</param>
/// <param name="clicks">Finds the overlay under a click.</param>
/// <param name="guard">Ignores a double-click that follows a click on an overlay.</param>
/// <param name="editors">The two editors; the conflict editor takes the drag and the double-click.</param>
/// <param name="cover">Which overlays cover the conflict editor.</param>
/// <param name="blame">The blame view, whose code a drag, a double click and a triple click select.</param>
public sealed class OverlayGestures(
    MouseController mouse,
    OverlayClickRouter clicks,
    OverlayClickGuard guard,
    EditorOverlays editors,
    OverlayCover cover,
    BlameInput blame,
    ContextMenuClickTarget menu)
{
    /// <summary>
    /// A click on an overlay line goes to the first overlay under it; a click on a palette row highlights it and runs it
    /// (the palette is the menu of every action).
    /// </summary>
    /// <param name="line">The frame line.</param>
    /// <param name="column">The frame column.</param>
    public void OnLineClicked(int line, int column)
    {
        if (clicks.ClickAt(line, column) is { } click)
        {
            Apply(click);
        }
    }

    /// <summary>A Shift-click extends the selection of the conflict result; elsewhere it is a click.</summary>
    /// <param name="line">The frame line.</param>
    /// <param name="column">The frame column.</param>
    public void OnLineShiftClicked(int line, int column)
    {
        if (IsRewording())
        {
            editors.Rebase.OnMessageShiftClicked(line, column);

            return;
        }

        if (editors.Conflict.IsOpen && !cover.IsOtherThanConflictEditorOpen())
        {
            editors.Conflict.OnShiftClicked(false, line, column);

            return;
        }

        OnLineClicked(line, column);
    }

    /// <summary>A click on a line of the menu drawn over a full screen overlay.</summary>
    /// <param name="line">The menu's frame line.</param>
    public void OnMenuClicked(int line)
    {
        if (menu.ClickAt(line, 0) is { } click)
        {
            Apply(click);
        }
    }

    private void Apply(OverlayClick click)
    {
        if (click.GuardsDoubleClick)
        {
            guard.Mark();
        }

        if (click.Action is { } action)
        {
            mouse.Run(action);
        }
        else if (click.View is not null)
        {
            mouse.Handle(click.View, MouseGesture.Click, click.Target);
        }
    }

    /// <summary>
    /// Only the conflict editor uses the double-click of an overlay (a version row takes its version; a chip already ran on
    /// the first click and does nothing again); the other overlays keep ignoring it.
    /// </summary>
    /// <param name="line">The frame line.</param>
    /// <param name="column">The frame column.</param>
    public void OnLineDoubleClicked(int line, int column)
    {
        if (IsRewording())
        {
            editors.Rebase.OnMessageClicked(line, column, isWord: true);

            return;
        }

        if (IsBlameOnTop())
        {
            blame.OnTextClicked(line, column, true);

            return;
        }

        if (!editors.Conflict.IsOpen)
        {
            return;
        }

        if (editors.Conflict.OnLineClicked(cover.IsOtherThanConflictEditorOpen(), line, column, isDoubleClick: true))
        {
            guard.Mark();
        }
    }

    /// <summary>A drag began on an overlay: only the conflict editor uses it, from a version row it starts a Visual selection.</summary>
    /// <param name="line">The frame line.</param>
    /// <param name="column">The frame column.</param>
    public void OnDragStarted(int line, int column)
    {
        if (IsRewording())
        {
            editors.Rebase.OnMessageDragStarted(line, column);

            return;
        }

        if (IsBlameOnTop())
        {
            blame.OnDragStarted(line, column);

            return;
        }

        if (editors.Conflict.OnDragStarted(cover.IsOtherThanConflictEditorOpen(), line, column) is { } view)
        {
            mouse.Handle(view, MouseGesture.DragStart);
        }
    }

    /// <summary>The pointer of a drag over an overlay moved to a frame line.</summary>
    /// <param name="line">The frame line.</param>
    /// <param name="column">The frame column.</param>
    public void OnDragged(int line, int column)
    {
        if (IsRewording())
        {
            editors.Rebase.OnMessageDragged(line, column);

            return;
        }

        if (IsBlameOnTop())
        {
            blame.OnDragged(line, column);

            return;
        }

        editors.Conflict.OnDragged(cover.IsOtherThanConflictEditorOpen(), line, column);
    }

    /// <summary>The button was released after a drag over an overlay: the blame view's selection is final.</summary>
    public void OnDragReleased()
    {
        if (IsBlameOnTop())
        {
            blame.OnDragReleased();
        }
    }

    /// <summary>A triple click selects the line text under the pointer: in the blame view and the conflict result.</summary>
    /// <param name="line">The frame line.</param>
    /// <param name="column">The frame column.</param>
    public void OnLineTripleClicked(int line, int column)
    {
        if (IsBlameOnTop())
        {
            blame.OnTextClicked(line, column, false);

            return;
        }

        if (IsRewording())
        {
            editors.Rebase.OnMessageTripleClicked(line, column);

            return;
        }

        editors.Conflict.OnTripleClicked(cover.IsOtherThanConflictEditorOpen(), line, column);
    }

    private bool IsRewording() => editors.Rebase.IsEditingMessage && cover.ViewName() == DefaultKeymap.RebaseEditorView;

    // A drag or a second click must not select lines behind the view's open dropdown.
    private bool IsBlameOnTop() => blame.IsOpen && cover.ViewName() == DefaultKeymap.BlameView;
}
