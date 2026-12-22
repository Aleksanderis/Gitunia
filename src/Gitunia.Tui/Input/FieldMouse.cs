using Gitunia.Core.Editing;
using Gitunia.Core.Mouse;
using Gitunia.Tui.Input.Drag;
using Gitunia.Tui.Rendering.Styling;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;

namespace Gitunia.Tui.Input;

/// <summary>A pointer action on a one-line field a view draws.</summary>
/// <param name="Action">What the mouse did, at an index of the field's text.</param>
/// <param name="Idle">Set when the field is not being typed yet.</param>
public readonly record struct FieldPointed(FieldPointer Action, IdleField? Idle);

/// <summary>
/// The mouse on the one-line field of one view: a click places the caret, a drag or a Shift-click selects, a
/// double-click selects a word. Events off the field are left to the view.
/// </summary>
/// <param name="fieldOn">The field the view draws on a row of its own, its column in the view's cells.</param>
public sealed class FieldMouse(Func<int, FieldPlace?> fieldOn)
{
    private readonly DragTracker _drag = new();
    private int? _pressedRow;

    /// <summary>Raised for each pointer action on the field.</summary>
    public event Action<FieldPointed>? Pointed;

    /// <summary>Handles a mouse event of <paramref name="view"/>; true when it was on the field.</summary>
    public bool Handle(View view, Mouse mouse)
    {
        if (Pointed is null || mouse.Position is not { } position)
        {
            return false;
        }

        var phase = _drag.Feed(mouse.Flags, position.X, position.Y);
        var isOnField = At(position.X, position.Y) is not null;
        if (phase == DragPhase.Press)
        {
            _pressedRow = isOnField ? position.Y : null;
        }

        if (_pressedRow is not null)
        {
            DragGrab.Update(view, mouse.Flags, phase);
        }

        switch (phase)
        {
            case DragPhase.Press:
                return isOnField;
            case DragPhase.Start or DragPhase.Move when _pressedRow is { } row:
                if (fieldOn(row) is { } dragged)
                {
                    if (phase == DragPhase.Start)
                    {
                        Raise(dragged, FieldPointerKind.Place, _drag.Origin.X, isDrag: false);
                        dragged = fieldOn(row) ?? dragged;
                    }

                    Raise(dragged, FieldPointerKind.Extend, position.X, isDrag: true);
                }

                return true;
            case DragPhase.End or DragPhase.SwallowClick when _pressedRow is not null:
                return true;
        }

        if (At(position.X, position.Y) is not { } place)
        {
            return false;
        }

        if (!MouseFlagTranslator.TryTranslate(mouse.Flags, out var gesture))
        {
            return mouse.Flags.HasFlag(MouseFlags.LeftButtonReleased);
        }

        if (gesture is not (MouseGesture.Click or MouseGesture.DoubleClick or MouseGesture.TripleClick))
        {
            return false;
        }

        if (gesture != MouseGesture.TripleClick)
        {
            var kind = gesture == MouseGesture.DoubleClick ? FieldPointerKind.Word : FieldPointerKind.Place;
            if (kind == FieldPointerKind.Place && mouse.Flags.HasFlag(MouseFlags.Shift))
            {
                kind = FieldPointerKind.Extend;
            }

            Raise(place, kind, position.X, isDrag: false);
        }

        return true;
    }

    private FieldPlace? At(int column, int row) =>
        fieldOn(row) is { } place && place.Slice.Holds(column - place.Column) ? place : null;

    private void Raise(FieldPlace place, FieldPointerKind kind, int column, bool isDrag)
    {
        var index = place.Slice.IndexAt(column - place.Column, isDrag);
        Pointed?.Invoke(new FieldPointed(new FieldPointer(kind, index), place.Slice.Idle));
    }
}
