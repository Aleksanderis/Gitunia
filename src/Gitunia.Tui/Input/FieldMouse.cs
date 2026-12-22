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
    private bool _isPressedOff;

    /// <summary>Raised for each pointer action on the field.</summary>
    public event Action<FieldPointed>? Pointed;

    /// <summary>
    /// Whether the field would get the pointer (with the filter it is when not typed): a field behind another one or
    /// behind an overlay would not, and its view then handles the mouse as anywhere else.
    /// </summary>
    public Func<IdleField?, bool> Takes { get; set; } = static _ => true;

    /// <summary>Handles a mouse event of <paramref name="view"/>; true when it was on the field.</summary>
    public bool Handle(View view, Mouse mouse)
    {
        if (Pointed is null || mouse.Position is not { } position)
        {
            return false;
        }

        var phase = _drag.Feed(mouse.Flags, position.X, position.Y);
        if (phase == DragPhase.Press)
        {
            _pressedRow = At(position.X, position.Y) is null ? null : position.Y;
            _isPressedOff = _pressedRow is null;
        }

        // A press beside the field is the view's, up to its release and click.
        if (_isPressedOff)
        {
            return false;
        }

        if (_pressedRow is not null)
        {
            DragGrab.Update(view, mouse.Flags, phase);
        }

        switch (phase)
        {
            case DragPhase.Press:
                return true;
            case DragPhase.Start or DragPhase.Move when _pressedRow is { } row:
                Drag(row, phase, position.X);

                return true;
            case DragPhase.End or DragPhase.SwallowClick when _pressedRow is not null:
                return true;
        }

        if (!MouseFlagTranslator.TryTranslate(mouse.Flags, out var gesture))
        {
            return _pressedRow is not null && mouse.Flags.HasFlag(MouseFlags.LeftButtonReleased);
        }

        if (gesture is not (MouseGesture.Click or MouseGesture.DoubleClick or MouseGesture.TripleClick)
            || At(position.X, position.Y) is not { } place)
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

    private void Drag(int row, DragPhase phase, int column)
    {
        if (fieldOn(row) is not { } dragged || !Takes(dragged.Slice.Idle))
        {
            return;
        }

        if (phase == DragPhase.Start)
        {
            Raise(dragged, FieldPointerKind.Place, _drag.Origin.X, isDrag: false);
            dragged = fieldOn(row) ?? dragged;
        }

        Raise(dragged, FieldPointerKind.Extend, column, isDrag: true);
    }

    private FieldPlace? At(int column, int row) =>
        fieldOn(row) is { } place && place.Holds(column) && Takes(place.Slice.Idle) ? place : null;

    private void Raise(FieldPlace place, FieldPointerKind kind, int column, bool isDrag)
    {
        var index = place.Slice.IndexAt(column - place.Column, isDrag);
        var action = new FieldPointer(kind, index, place.Slice.Start);
        Pointed?.Invoke(new FieldPointed(action, place.Slice.Idle));
    }
}
