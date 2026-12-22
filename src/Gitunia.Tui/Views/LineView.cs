using System.Drawing;
using Gitunia.Tui.Input;
using Gitunia.Tui.Input.Drag;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Views.Lines;
using Gitunia.Tui.Views.Theme;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;

namespace Gitunia.Tui.Views;

/// <summary>
/// A one-row view (header, tab row, status bar, pane titles) whose content is built for the current width on every draw.
/// A title row can report clicks (with the column) and drags (with the pointer's screen position).
/// </summary>
public sealed class LineView(ILineSource source) : View, IFieldCaretView
{
    private readonly EdgeDragHandler _pointer = new();
    private FieldOnScreen? _drawnField;
    private FieldMouse? _fieldMouse;

    /// <inheritdoc />
    public FieldMouse FieldMouse =>
        _fieldMouse ??= new FieldMouse(row => row == 0 ? source.Line(Viewport.Width).Field : null);

    /// <summary>Raised with the view-relative column of a click.</summary>
    public event Action<int>? Clicked
    {
        add => _pointer.Clicked += value;
        remove => _pointer.Clicked -= value;
    }

    /// <summary>Raised with the screen column and row of the pointer while it drags the row.</summary>
    public event Action<int, int>? Dragged
    {
        add => _pointer.Dragged += value;
        remove => _pointer.Dragged -= value;
    }

    /// <inheritdoc />
    public FieldOnScreen? Field() => FieldOf(source.Line(Viewport.Width));

    /// <inheritdoc />
    public FieldOnScreen? DrawnField() => _drawnField;

    private static FieldOnScreen? FieldOf(StyledLine line) =>
        line.BarCaret is { } caret ? new FieldOnScreen(new Point(caret.Column, 0), caret.Selection) : null;

    protected override bool OnDrawingContent(DrawContext? context)
    {
        var line = source.Line(Viewport.Width);
        _drawnField = FieldOf(line);
        LinePainter.Paint(this, line, 0, 0, isFocused: false);
        return true;
    }

    protected override bool OnMouseEvent(Mouse mouse) =>
        _fieldMouse?.Handle(this, mouse) == true
        || _pointer.IsListening && _pointer.Handle(this, mouse) || base.OnMouseEvent(mouse);
}
